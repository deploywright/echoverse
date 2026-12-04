using System.Collections.Generic;
using Echoverse.World;
using UnityEngine;

namespace Echoverse.Exploration
{
    public enum GroundPrintKind
    {
        Footstep = 0,
        Hoofstep = 1
    }

    /// <summary>
    /// Pooled terrain surface imprint system generating crisp mud, wet soil, and snow
    /// footprints and horseshoe imprints behind the Player Explorer and Rideable Horse.
    /// Zero-allocation pooling ensures >= 60 FPS with automatic smooth lifetime fade.
    /// </summary>
    public sealed class GroundPrintTrailSystem : MonoBehaviour
    {
        public static GroundPrintTrailSystem Instance { get; private set; }

        [Header("Pool & Lifetime")]
        public int poolSize = 180;
        public float lifetimeSeconds = 32f;

        private sealed class PrintSlot
        {
            public GameObject Go;
            public MeshRenderer Renderer;
            public MaterialPropertyBlock Mpb;
            public float BornTime;
            public float MaxAlpha;
            public Color Tint;
            public bool Active;
        }

        private readonly List<PrintSlot> _slots = new List<PrintSlot>();
        private int _cursor;
        private Mesh _quadMesh;
        private Material _printMat;
        private Texture2D _bootTex;
        private Texture2D _hoofTex;

        public int ActivePrintCount
        {
            get
            {
                int c = 0;
                float now = Time.time;
                for (int i = 0; i < _slots.Count; i++)
                    if (_slots[i].Active && now - _slots[i].BornTime < lifetimeSeconds) c++;
                return c;
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            InitializeResourcesAndPool();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_bootTex != null) Destroy(_bootTex);
            if (_hoofTex != null) Destroy(_hoofTex);
            if (_printMat != null) Destroy(_printMat);
            if (_quadMesh != null) Destroy(_quadMesh);
        }

        private void InitializeResourcesAndPool()
        {
            _bootTex = GenerateBootTexture(64, 64);
            _hoofTex = GenerateHoofTexture(64, 64);

            Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Transparent");
            _printMat = new Material(sh);
            _printMat.SetFloat("_Surface", 1f);
            _printMat.SetFloat("_Blend", 0f);
            _printMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _printMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            _printMat.SetInt("_ZWrite", 0);
            _printMat.renderQueue = 2500;
            _printMat.enableInstancing = true;

            _quadMesh = new Mesh { name = "GroundPrintQuad" };
            _quadMesh.vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 0f,  0.5f),
                new Vector3(-0.5f, 0f,  0.5f),
            };
            _quadMesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f),
            };
            _quadMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            _quadMesh.RecalculateNormals();

            for (int i = 0; i < poolSize; i++)
            {
                var go = new GameObject($"GroundPrint_{i}");
                go.transform.SetParent(transform, false);
                go.SetActive(false);

                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = _quadMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _printMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;

                _slots.Add(new PrintSlot
                {
                    Go = go,
                    Renderer = mr,
                    Mpb = new MaterialPropertyBlock(),
                    Active = false
                });
            }
        }

        public static GroundPrintTrailSystem EnsureExists()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("GroundPrintTrailSystem");
            return go.AddComponent<GroundPrintTrailSystem>();
        }

        public void EmitPrint(Vector3 worldPos, Vector3 forwardDir, GroundPrintKind kind, bool rightSide)
        {
            var hub = WorldEngineHub.Instance;
            var core = hub != null ? hub.Core : null;
            float snow = core != null ? core.SnowAccumulation : 0f;
            float mud = core != null ? core.SurfaceMud : 0f;
            float wet = core != null ? core.SurfaceWetness : 0f;

            // Only emit visible prints on soft surfaces (mud, wet soil, snow, sandy dirt trail)
            bool onRoad = WorldTopology.GetRoadDistance(worldPos.x, worldPos.z) < 4.0f;
            float softness = Mathf.Max(snow, Mathf.Max(mud * 1.15f, wet * 0.85f));
            if (softness < 0.05f && !onRoad) return;

            if (WorldTopology.IsInRiverOrLakeWater(worldPos.x, worldPos.z, out float waterY) && worldPos.y < waterY + 0.08f)
                return;

            // Sample ground height & slope normal
            Vector3 groundPos = worldPos;
            Vector3 upNormal = Vector3.up;
            if (Physics.Raycast(new Vector3(worldPos.x, worldPos.y + 1.5f, worldPos.z), Vector3.down, out RaycastHit hit, 3.2f, ~0, QueryTriggerInteraction.Ignore))
            {
                string hitName = hit.collider != null ? hit.collider.name : string.Empty;
                if (hitName.Contains("Bridge") || hitName.Contains("Dock") || hitName.Contains("Deck"))
                    return;
                groundPos = hit.point;
                upNormal = hit.normal;
            }
            else
            {
                groundPos.y = WorldTopology.SampleHeight(worldPos.x, worldPos.z);
            }

            Vector3 fwdFlat = forwardDir;
            fwdFlat.y = 0f;
            if (fwdFlat.sqrMagnitude < 0.001f) fwdFlat = Vector3.forward;
            fwdFlat.Normalize();

            Vector3 rightVec = Vector3.Cross(Vector3.up, fwdFlat).normalized;
            float sideOffset = (kind == GroundPrintKind.Hoofstep ? 0.24f : 0.14f) * (rightSide ? 1f : -1f);
            Vector3 placePos = groundPos + rightVec * sideOffset + upNormal * 0.022f;

            var slot = _slots[_cursor];
            _cursor = (_cursor + 1) % _slots.Count;

            slot.Go.transform.position = placePos;
            slot.Go.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(fwdFlat, upNormal).normalized, upNormal);
            float sz = kind == GroundPrintKind.Hoofstep ? 0.23f : 0.26f;
            slot.Go.transform.localScale = new Vector3(sz, 1f, sz * 1.25f);

            bool snowy = snow > 0.28f;
            Color tint = snowy
                ? new Color(0.28f, 0.34f, 0.44f, 1f)
                : new Color(0.11f, 0.08f, 0.05f, 1f);

            slot.Tint = tint;
            slot.MaxAlpha = Mathf.Clamp(0.32f + softness * 0.48f, 0.30f, 0.78f);
            slot.BornTime = Time.time;
            slot.Active = true;

            slot.Mpb.SetTexture("_BaseMap", kind == GroundPrintKind.Hoofstep ? _hoofTex : _bootTex);
            slot.Mpb.SetTexture("_MainTex", kind == GroundPrintKind.Hoofstep ? _hoofTex : _bootTex);
            slot.Mpb.SetColor("_BaseColor", new Color(tint.r, tint.g, tint.b, slot.MaxAlpha));
            slot.Mpb.SetColor("_Color", new Color(tint.r, tint.g, tint.b, slot.MaxAlpha));
            slot.Renderer.SetPropertyBlock(slot.Mpb);
            slot.Go.SetActive(true);
        }

        private void Update()
        {
            float now = Time.time;
            for (int i = 0; i < _slots.Count; i++)
            {
                var s = _slots[i];
                if (!s.Active) continue;
                float age = now - s.BornTime;
                if (age >= lifetimeSeconds)
                {
                    s.Active = false;
                    s.Go.SetActive(false);
                    continue;
                }
                if (age > lifetimeSeconds * 0.6f)
                {
                    float fade = 1f - Mathf.InverseLerp(lifetimeSeconds * 0.6f, lifetimeSeconds, age);
                    float a = s.MaxAlpha * fade;
                    s.Mpb.SetColor("_BaseColor", new Color(s.Tint.r, s.Tint.g, s.Tint.b, a));
                    s.Mpb.SetColor("_Color", new Color(s.Tint.r, s.Tint.g, s.Tint.b, a));
                    s.Renderer.SetPropertyBlock(s.Mpb);
                }
            }
        }

        private static Texture2D GenerateBootTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = (y / (float)(h - 1)) * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float nx = (x / (float)(w - 1)) * 2f - 1f;
                    // Split heel + fore-sole boot silhouette
                    float fore = Mathf.Pow(nx / 0.44f, 2f) + Mathf.Pow((ny - 0.30f) / 0.48f, 2f);
                    float heel = Mathf.Pow(nx / 0.36f, 2f) + Mathf.Pow((ny + 0.52f) / 0.28f, 2f);
                    float d = Mathf.Min(fore, heel);
                    float alpha = Mathf.Clamp01((1.0f - d) * 2.4f);
                    px[y * w + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D GenerateHoofTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = (y / (float)(h - 1)) * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float nx = (x / (float)(w - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx * 1.15f + ny * ny * 0.95f);
                    bool rim = r < 0.72f && r > 0.32f && ny > -0.58f;
                    float edge = rim ? Mathf.Clamp01((0.72f - r) * 5.0f) * Mathf.Clamp01((r - 0.32f) * 5.0f) : 0f;
                    px[y * w + x] = new Color(1f, 1f, 1f, edge);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }
    }
}
