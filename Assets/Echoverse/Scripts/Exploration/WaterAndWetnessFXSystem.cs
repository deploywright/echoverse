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
            public bool IsWake;
        }

        private readonly List<RippleSlot> _rings = new List<RippleSlot>();
        private int _ringCursor;
        private Mesh _quadMesh;
        private Material _ringMat;
        private Material _splashMat;
        private Texture2D _ringTex;
        private Texture2D _wakeTex;
        private Texture2D _dropletTex;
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
            if (_wakeTex != null) Destroy(_wakeTex);
            if (_dropletTex != null) Destroy(_dropletTex);
            if (_ringMat != null) Destroy(_ringMat);
            if (_splashMat != null) Destroy(_splashMat);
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
            _wakeTex = GenerateWakeTexture();
            Shader sh = Resources.Load<Shader>("GroundPrint");
            if (sh == null)
            {
                Debug.LogError("Water effects require the transparent surface effects shader.");
                return;
            }
            _ringMat = new Material(sh);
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
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.20f, 0.38f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.055f);
            main.gravityModifier = 1.45f;
            main.maxParticles = 180;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new Color(0.86f, 0.94f, 0.98f, 0.72f);

            var sol = _splashPs.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            var em = _splashPs.emission;
            em.enabled = false;
            var shModule = _splashPs.shape;
            shModule.shapeType = ParticleSystemShapeType.Hemisphere;
            shModule.radius = 0.18f;
            var psRend = psGo.GetComponent<ParticleSystemRenderer>();
            if (psRend != null)
            {
                _splashMat = new Material(sh);
                _dropletTex = GenerateDropletTexture();
                _splashMat.SetTexture("_BaseMap", _dropletTex);
                _splashMat.SetColor("_BaseColor", new Color(0.88f, 0.95f, 1.0f, 0.28f));
                psRend.sharedMaterial = _splashMat;
            }
        }

        public void EmitWaterRipple(Vector3 waterSurfacePos, float startScale = 0.45f, float endScale = 2.6f, int splashDroplets = 8) =>
            EmitSurfaceEffect(waterSurfacePos, startScale, endScale, splashDroplets, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f), false);

        public void EmitBoatWake(Vector3 waterSurfacePos, Vector3 travelDirection) =>
            EmitSurfaceEffect(waterSurfacePos, 0.95f, 2.65f, 0, Quaternion.LookRotation(travelDirection), true);

        private void EmitSurfaceEffect(Vector3 waterSurfacePos, float startScale, float endScale, int splashDroplets,
            Quaternion rotation, bool wake)
        {
            if (_rings.Count == 0)
                return;
            var slot = _rings[_ringCursor];
            _ringCursor = (_ringCursor + 1) % _rings.Count;

            slot.Go.transform.position = waterSurfacePos + Vector3.up * 0.03f;
            slot.Go.transform.rotation = rotation;
            slot.IsWake = wake;
            slot.StartScale = startScale;
            slot.EndScale = endScale;
            slot.BornTime = Time.time;
            slot.Active = true;
            slot.Go.transform.localScale = new Vector3(startScale, 1f, startScale * (wake ? 1.45f : 1f));

            var texture = wake ? _wakeTex : _ringTex;
            slot.Mpb.SetTexture("_BaseMap", texture);
            slot.Mpb.SetTexture("_MainTex", texture);
            slot.Mpb.SetColor("_BaseColor", new Color(0.88f, 0.95f, 0.99f, wake ? 0.16f : 0.26f));
            slot.Mpb.SetColor("_Color", new Color(0.88f, 0.95f, 0.99f, wake ? 0.16f : 0.26f));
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
                r.Go.transform.localScale = new Vector3(sc, 1f, sc * (r.IsWake ? 1.45f : 1f));
                float alpha = (1f - t) * (1f - t) * (r.IsWake ? 0.16f : 0.26f);
                r.Mpb.SetColor("_BaseColor", new Color(0.88f, 0.95f, 0.99f, alpha));
                r.Mpb.SetColor("_Color", new Color(0.88f, 0.95f, 0.99f, alpha));
                r.Renderer.SetPropertyBlock(r.Mpb);
            }
        }

        private static Texture2D GenerateDropletTexture()
        {
            const int size = 32;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[size * size];
            for (int row = 0; row < size; row++)
            for (int column = 0; column < size; column++)
            {
                float x = 2f * column / (size - 1) - 1f;
                float y = 2f * row / (size - 1) - 1f;
                float radiusSquared = x * x + y * y * 0.8f;
                float alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.08f, 0.72f, radiusSquared));
                pixels[row * size + column] = new Color(1f, 1f, 1f, alpha);
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static Texture2D GenerateWakeTexture()
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[size * size];
            for (int row = 0; row < size; row++)
            for (int column = 0; column < size; column++)
            {
                float trail = 1f - row / (float)(size - 1);
                float lateral = Mathf.Abs(column / (float)(size - 1) - 0.5f);
                float crest = 0.035f + 0.40f * trail;
                float edge = Mathf.Abs(lateral - crest);
                float envelope = Mathf.SmoothStep(0f, 1f, trail * 5f)
                    * Mathf.SmoothStep(0f, 1f, (1f - trail) * 3.5f);
                float breakup = Mathf.Lerp(0.30f, 1f, Mathf.PerlinNoise(column * 0.18f, row * 0.21f));
                float alpha = Mathf.Exp(-Mathf.Pow(edge / 0.045f, 2f)) * envelope * breakup;
                pixels[row * size + column] = new Color(1f, 1f, 1f, alpha);
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return texture;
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
                    float outer = Mathf.Exp(-Mathf.Pow((dist - 0.74f) / 0.11f, 2f));
                    float inner = Mathf.Exp(-Mathf.Pow((dist - 0.44f) / 0.10f, 2f)) * 0.42f;
                    float breakup = Mathf.Lerp(0.35f, 1.0f, Mathf.PerlinNoise(x * 0.14f + 3.1f, y * 0.14f + 7.7f));
                    float a = Mathf.Clamp01((outer + inner) * breakup);
                    px[y * w + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }
    }
}
