using System.Collections.Generic;
using UnityEngine;

namespace Echoverse.Exploration
{
    /// <summary>
    /// Pooled water surface concentric ripple rings & splash droplets emitted by
    /// shallow-water footsteps, horse hooves, and rowing boat wakes / dipped oars.
    /// </summary>
    public sealed class WaterAndWetnessFXSystem : MonoBehaviour
    {
        public static WaterAndWetnessFXSystem Instance { get; private set; }

        [Header("Pool Settings")]
        public int ringPoolSize = 48;
        public float ringDuration = 1.65f;

        private sealed class RippleSlot
        {
            public GameObject Go;
            public MeshRenderer Renderer;
            public MaterialPropertyBlock Mpb;
            public float BornTime;
            public float StartScale;
            public float EndScale;
            public bool Active;
        }

        private readonly List<RippleSlot> _rings = new List<RippleSlot>();
        private int _ringCursor;
        private Mesh _quadMesh;
        private Material _ringMat;
        private Texture2D _ringTex;
        private ParticleSystem _splashPs;

        public int ActiveRippleCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _rings.Count; i++)
                    if (_rings[i].Active) c++;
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
            InitializeResources();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_ringTex != null) Destroy(_ringTex);
            if (_ringMat != null) Destroy(_ringMat);
            if (_quadMesh != null) Destroy(_quadMesh);
        }

        public static WaterAndWetnessFXSystem EnsureExists()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("WaterAndWetnessFXSystem");
            return go.AddComponent<WaterAndWetnessFXSystem>();
        }

        private void InitializeResources()
        {
            _ringTex = GenerateRippleRingTexture(128, 128);
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Transparent");
            _ringMat = new Material(sh);
            _ringMat.SetFloat("_Surface", 1f);
            _ringMat.SetFloat("_Blend", 0f);
            _ringMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _ringMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            _ringMat.SetInt("_ZWrite", 0);
            _ringMat.renderQueue = 3050;
            _ringMat.enableInstancing = true;

            _quadMesh = new Mesh { name = "WaterRippleQuad" };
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

            for (int i = 0; i < ringPoolSize; i++)
            {
                var go = new GameObject($"WaterRipple_{i}");
                go.transform.SetParent(transform, false);
                go.SetActive(false);
                go.AddComponent<MeshFilter>().sharedMesh = _quadMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _ringMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                _rings.Add(new RippleSlot
                {
                    Go = go,
                    Renderer = mr,
                    Mpb = new MaterialPropertyBlock(),
                    Active = false
                });
            }

            // Pooled splash droplet particle system
            var psGo = new GameObject("SplashDropletPS");
            psGo.transform.SetParent(transform, false);
            _splashPs = psGo.AddComponent<ParticleSystem>();
            var main = _splashPs.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.62f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
            main.gravityModifier = 1.45f;
            main.maxParticles = 180;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new Color(0.86f, 0.94f, 0.98f, 0.72f);

            var em = _splashPs.emission;
            em.enabled = false;
            var shModule = _splashPs.shape;
            shModule.shapeType = ParticleSystemShapeType.Hemisphere;
            shModule.radius = 0.18f;
            var psRend = psGo.GetComponent<ParticleSystemRenderer>();
            if (psRend != null)
            {
                var pMat = new Material(sh);
                pMat.SetFloat("_Surface", 1f);
                pMat.SetInt("_ZWrite", 0);
                pMat.SetColor("_BaseColor", new Color(0.88f, 0.95f, 1.0f, 0.78f));
                psRend.sharedMaterial = pMat;
            }
        }

        public void EmitWaterRipple(Vector3 waterSurfacePos, float startScale = 0.45f, float endScale = 2.6f, int splashDroplets = 8)
        {
            var slot = _rings[_ringCursor];
            _ringCursor = (_ringCursor + 1) % _rings.Count;

            slot.Go.transform.position = waterSurfacePos + Vector3.up * 0.03f;
            slot.Go.transform.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
            slot.StartScale = startScale;
            slot.EndScale = endScale;
            slot.BornTime = Time.time;
            slot.Active = true;
            slot.Go.transform.localScale = new Vector3(startScale, 1f, startScale);

            slot.Mpb.SetTexture("_BaseMap", _ringTex);
            slot.Mpb.SetTexture("_MainTex", _ringTex);
            slot.Mpb.SetColor("_BaseColor", new Color(0.88f, 0.95f, 0.99f, 0.65f));
            slot.Mpb.SetColor("_Color", new Color(0.88f, 0.95f, 0.99f, 0.65f));
            slot.Renderer.SetPropertyBlock(slot.Mpb);
            slot.Go.SetActive(true);

            if (splashDroplets > 0 && _splashPs != null)
            {
                var ep = new ParticleSystem.EmitParams
                {
                    position = waterSurfacePos + Vector3.up * 0.06f
                };
                _splashPs.Emit(ep, splashDroplets);
            }
        }

        private void Update()
        {
            float now = Time.time;
            for (int i = 0; i < _rings.Count; i++)
            {
                var r = _rings[i];
                if (!r.Active) continue;
                float t = (now - r.BornTime) / ringDuration;
                if (t >= 1f)
                {
                    r.Active = false;
                    r.Go.SetActive(false);
                    continue;
                }
                float ease = 1f - Mathf.Pow(1f - t, 2f);
                float sc = Mathf.Lerp(r.StartScale, r.EndScale, ease);
                r.Go.transform.localScale = new Vector3(sc, 1f, sc);
                float alpha = (1f - t) * 0.62f;
                r.Mpb.SetColor("_BaseColor", new Color(0.88f, 0.95f, 0.99f, alpha));
                r.Mpb.SetColor("_Color", new Color(0.88f, 0.95f, 0.99f, alpha));
                r.Renderer.SetPropertyBlock(r.Mpb);
            }
        }

        private static Texture2D GenerateRippleRingTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = (y / (float)(h - 1)) * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float nx = (x / (float)(w - 1)) * 2f - 1f;
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);
                    float outer = Mathf.Exp(-Mathf.Pow((dist - 0.78f) / 0.08f, 2f));
                    float inner = Mathf.Exp(-Mathf.Pow((dist - 0.50f) / 0.07f, 2f)) * 0.60f;
                    float a = Mathf.Clamp01(outer + inner);
                    px[y * w + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }
    }
}
