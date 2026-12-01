using System.IO;
using UnityEditor;
using UnityEngine;

namespace Echoverse.EditorTools
{
    /// <summary>
    /// Generates deterministic, seamless tileable PBR albedo & tangent-space normal maps
    /// for terrain soil, road gravel, rocks, weathered bridge wood, tree bark, and water ripples.
    /// </summary>
    public static class EchoverseTextureGenerator
    {
        public struct GeneratedTextureSet
        {
            public Texture2D SoilDetailAlbedo;
            public Texture2D SoilDetailNormal;
            public Texture2D RoadGravelAlbedo;
            public Texture2D RoadGravelNormal;
            public Texture2D RockDetailNormal;
            public Texture2D WoodPlankAlbedo;
            public Texture2D WoodPlankNormal;
            public Texture2D BarkDetailNormal;
            public Texture2D WaterRipplesNormal;
        }

        public static GeneratedTextureSet GenerateAll(string texturesFolder = "Assets/Echoverse/Textures", bool forceRegenerate = false)
        {
            if (!AssetDatabase.IsValidFolder(texturesFolder))
            {
                AssetDatabase.CreateFolder("Assets/Echoverse", "Textures");
            }

            if (!forceRegenerate)
            {
                var cached = new GeneratedTextureSet
                {
                    SoilDetailAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>(texturesFolder + "/SoilDetailAlbedo.png"),
                    SoilDetailNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(texturesFolder + "/SoilDetailNormal.png"),
                    RoadGravelAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>(texturesFolder + "/RoadGravelAlbedo.png"),
                    RoadGravelNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(texturesFolder + "/RoadGravelNormal.png"),
                    RockDetailNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(texturesFolder + "/RockDetailNormal.png"),
                    WoodPlankAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>(texturesFolder + "/WoodPlankAlbedo.png"),
                    WoodPlankNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(texturesFolder + "/WoodPlankNormal.png"),
                    BarkDetailNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(texturesFolder + "/BarkDetailNormal.png"),
                    WaterRipplesNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(texturesFolder + "/WaterRipplesNormal.png")
                };
                if (cached.SoilDetailAlbedo != null && cached.SoilDetailNormal != null &&
                    cached.RoadGravelAlbedo != null && cached.RoadGravelNormal != null &&
                    cached.RockDetailNormal != null && cached.WoodPlankAlbedo != null &&
                    cached.WoodPlankNormal != null && cached.BarkDetailNormal != null &&
                    cached.WaterRipplesNormal != null)
                {
                    return cached;
                }
            }

            const int size = 512;
            var set = new GeneratedTextureSet();

            // 1. Soil & grass organic micro-detail
            float[] soilH = BuildTileableFbm(size, baseFreq: 10, octaves: 5, seed: 101, ridged: false);
            set.SoilDetailAlbedo = SaveAlbedoMap(
                BuildGrayscaleTint(size, soilH, new Color(0.84f, 0.85f, 0.81f), new Color(1.16f, 1.15f, 1.10f)),
                texturesFolder + "/SoilDetailAlbedo.png");
            set.SoilDetailNormal = SaveNormalMap(HeightToNormal(size, soilH, strength: 2.6f), texturesFolder + "/SoilDetailNormal.png");

            // 2. Road dirt & embedded gravel pebbles
            float[] gravelBase = BuildTileableFbm(size, baseFreq: 14, octaves: 5, seed: 202, ridged: false);
            float[] pebbles = BuildTileablePebbles(size, cellCount: 28, seed: 303);
            float[] roadH = new float[size * size];
            var roadCols = new Color[size * size];
            for (int i = 0; i < roadH.Length; i++)
            {
                float h = Mathf.Clamp01(gravelBase[i] * 0.58f + pebbles[i] * 0.42f);
                roadH[i] = h;
                float pebTint = Mathf.SmoothStep(0.45f, 0.85f, pebbles[i]);
                Color dirt = Color.Lerp(new Color(0.82f, 0.78f, 0.72f), new Color(1.14f, 1.09f, 1.02f), gravelBase[i]);
                Color stone = new Color(0.92f, 0.90f, 0.86f);
                roadCols[i] = Color.Lerp(dirt, stone, pebTint * 0.42f);
            }
            set.RoadGravelAlbedo = SaveAlbedoMap(roadCols, texturesFolder + "/RoadGravelAlbedo.png");
            set.RoadGravelNormal = SaveNormalMap(HeightToNormal(size, roadH, strength: 3.4f), texturesFolder + "/RoadGravelNormal.png");

            // 3. Stratified geological rock normal map
            float[] rockH = BuildTileableFbm(size, baseFreq: 8, octaves: 5, seed: 404, ridged: true);
            set.RockDetailNormal = SaveNormalMap(HeightToNormal(size, rockH, strength: 4.0f), texturesFolder + "/RockDetailNormal.png");

            // 4. Weathered timber wood grain for culvert bridge
            BuildWoodPlankMaps(size, out Color[] woodAlbedo, out float[] woodH);
            set.WoodPlankAlbedo = SaveAlbedoMap(woodAlbedo, texturesFolder + "/WoodPlankAlbedo.png");
            set.WoodPlankNormal = SaveNormalMap(HeightToNormal(size, woodH, strength: 2.8f), texturesFolder + "/WoodPlankNormal.png");

            // 5. Vertical tree bark fissures
            float[] barkH = BuildAnisotropicFbm(size, freqX: 22, freqY: 5, octaves: 4, seed: 606);
            set.BarkDetailNormal = SaveNormalMap(HeightToNormal(size, barkH, strength: 3.6f), texturesFolder + "/BarkDetailNormal.png");

            // 6. Seamless multi-frequency water ripple normal map
            float[] waterA = BuildTileableFbm(size, baseFreq: 6, octaves: 5, seed: 707, ridged: false);
            float[] waterB = BuildTileableFbm(size, baseFreq: 12, octaves: 4, seed: 808, ridged: true);
            float[] waterH = new float[size * size];
            for (int i = 0; i < waterH.Length; i++)
            {
                waterH[i] = waterA[i] * 0.65f + (1f - waterB[i]) * 0.35f;
            }
            set.WaterRipplesNormal = SaveNormalMap(HeightToNormal(size, waterH, strength: 2.1f), texturesFolder + "/WaterRipplesNormal.png");

            return set;
        }

        private static float Hash(int x, int y, int seed)
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0x00FFFFFFu) / 16777215f;
        }

        private static float PeriodicValueNoise(float u, float v, int periodX, int periodY, int seed)
        {
            float fx = u * periodX;
            float fy = v * periodY;
            int x0 = Mathf.FloorToInt(fx);
            int y0 = Mathf.FloorToInt(fy);
            float tx = fx - x0;
            float ty = fy - y0;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);

            int ix0 = ((x0 % periodX) + periodX) % periodX;
            int ix1 = (ix0 + 1) % periodX;
            int iy0 = ((y0 % periodY) + periodY) % periodY;
            int iy1 = (iy0 + 1) % periodY;

            float a = Hash(ix0, iy0, seed);
            float b = Hash(ix1, iy0, seed);
            float c = Hash(ix0, iy1, seed);
            float d = Hash(ix1, iy1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
        }

        private static float[] BuildTileableFbm(int size, int baseFreq, int octaves, int seed, bool ridged)
        {
            var data = new float[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size;
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float sum = 0f;
                    float amp = 0.5f;
                    float norm = 0f;
                    int freq = baseFreq;
                    for (int o = 0; o < octaves; o++)
                    {
                        float n = PeriodicValueNoise(u, v, freq, freq, seed + o * 53);
                        if (ridged) n = 1f - Mathf.Abs(n * 2f - 1f);
                        sum += n * amp;
                        norm += amp;
                        freq *= 2;
                        amp *= 0.5f;
                    }
                    data[y * size + x] = sum / norm;
                }
            }
            return data;
        }

        private static float[] BuildAnisotropicFbm(int size, int freqX, int freqY, int octaves, int seed)
        {
            var data = new float[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size;
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float sum = 0f;
                    float amp = 0.5f;
                    float norm = 0f;
                    int fx = freqX;
                    int fy = freqY;
                    for (int o = 0; o < octaves; o++)
                    {
                        float n = PeriodicValueNoise(u, v, fx, fy, seed + o * 71);
                        n = 1f - Mathf.Abs(n * 2f - 1f);
                        sum += n * amp;
                        norm += amp;
                        fx *= 2;
                        fy *= 2;
                        amp *= 0.5f;
                    }
                    data[y * size + x] = sum / norm;
                }
            }
            return data;
        }

        private static float[] BuildTileablePebbles(int size, int cellCount, int seed)
        {
            var data = new float[size * size];
            for (int y = 0; y < size; y++)
            {
                float fy = (y / (float)size) * cellCount;
                int cy = Mathf.FloorToInt(fy);
                for (int x = 0; x < size; x++)
                {
                    float fx = (x / (float)size) * cellCount;
                    int cx = Mathf.FloorToInt(fx);
                    float minD = 99f;
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        int ny = ((cy + dy) % cellCount + cellCount) % cellCount;
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = ((cx + dx) % cellCount + cellCount) % cellCount;
                            float px = (cx + dx) + 0.15f + 0.70f * Hash(nx, ny, seed);
                            float py = (cy + dy) + 0.15f + 0.70f * Hash(nx, ny, seed + 19);
                            float d = (fx - px) * (fx - px) + (fy - py) * (fy - py);
                            if (d < minD) minD = d;
                        }
                    }
                    float dist = Mathf.Sqrt(minD);
                    data[y * size + x] = Mathf.Clamp01(1f - dist * 1.45f);
                }
            }
            return data;
        }

        private static void BuildWoodPlankMaps(int size, out Color[] albedo, out float[] height)
        {
            albedo = new Color[size * size];
            height = new float[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size;
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float warp = PeriodicValueNoise(u, v, 4, 8, 511) * 0.35f;
                    float grain = Mathf.Sin((u * 38f + warp * 12f) * Mathf.PI * 2f) * 0.5f + 0.5f;
                    float fine = PeriodicValueNoise(u, v, 32, 6, 523);
                    float knots = PeriodicValueNoise(u, v, 6, 3, 541);
                    float h = grain * 0.45f + fine * 0.38f + knots * 0.17f;
                    height[y * size + x] = h;

                    Color lightWood = new Color(0.54f, 0.42f, 0.30f, 1f);
                    Color darkWood = new Color(0.32f, 0.23f, 0.16f, 1f);
                    albedo[y * size + x] = Color.Lerp(darkWood, lightWood, Mathf.Clamp01(h));
                }
            }
        }

        private static Color[] BuildGrayscaleTint(int size, float[] heights, Color lowCol, Color highCol)
        {
            var cols = new Color[size * size];
            for (int i = 0; i < cols.Length; i++)
            {
                Color c = Color.Lerp(lowCol, highCol, heights[i]);
                c.a = 1f;
                cols[i] = c;
            }
            return cols;
        }

        private static Color[] HeightToNormal(int size, float[] h, float strength)
        {
            var cols = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                int ym = (y - 1 + size) % size;
                int yp = (y + 1) % size;
                for (int x = 0; x < size; x++)
                {
                    int xm = (x - 1 + size) % size;
                    int xp = (x + 1) % size;

                    float hL = h[y * size + xm];
                    float hR = h[y * size + xp];
                    float hD = h[ym * size + x];
                    float hU = h[yp * size + x];

                    Vector3 n = new Vector3((hL - hR) * strength, (hD - hU) * strength, 1f).normalized;
                    cols[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }
            return cols;
        }

        private static Texture2D SaveAlbedoMap(Color[] pixels, string assetPath)
        {
            WritePng(512, pixels, assetPath);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = true;
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.filterMode = FilterMode.Trilinear;
                imp.anisoLevel = 6;
                imp.mipmapEnabled = true;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static Texture2D SaveNormalMap(Color[] pixels, string assetPath)
        {
            WritePng(512, pixels, assetPath);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.NormalMap;
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.filterMode = FilterMode.Trilinear;
                imp.anisoLevel = 6;
                imp.mipmapEnabled = true;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static void WritePng(int size, Color[] pixels, string assetPath)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, linear: false);
            tex.SetPixels(pixels);
            tex.Apply(false, false);
            File.WriteAllBytes(Path.GetFullPath(assetPath), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }
    }
}
