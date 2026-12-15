using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Echoverse.Exploration;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace Echoverse.EditorTools
{
    public static class EchoverseAssetPrefabBuilder
    {
        private const string PrefabRoot = "Assets/Echoverse/Prefabs";
        private const string AnimRoot = "Assets/Echoverse/Animations";
        private const string MeshTreeRoot = "Assets/Echoverse/Meshes/Trees";
        private const string FixedTexRoot = "Assets/Echoverse/Textures/ThirdPartyFixed";
        private const string FixedMatRoot = "Assets/Echoverse/Materials/ThirdPartyFixed";

        [MenuItem("Echoverse/Build Asset Prefabs & Animations")]
        public static string BuildAll()
        {
            EnsureFolders();
            ConfigureDownloadedTextureImporters();

            int matFixes = BuildSharedPbrMaterials();
            var controllers = BuildWildlifeAnimators();
            var built = new List<string>();

            BuildNaturePrefabs(built);
            BuildRockPrefabs(built);
            BuildStructurePrefabs(built);
            BuildMechanicalPrefabs(built);
            BuildWildlifePrefabs(built, controllers);
            BuildPropPrefabs(built);
            BuildExplorationActorPrefabs(built);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return $"Immersive Prefabs Built: {built.Count} prefabs, {controllers.Count} animators, {matFixes} PBR materials.";
        }

        private static void EnsureFolders()
        {
            string[] dirs =
            {
                PrefabRoot,
                $"{PrefabRoot}/Nature",
                $"{PrefabRoot}/Rocks",
                $"{PrefabRoot}/Structures",
                $"{PrefabRoot}/Mechanical",
                $"{PrefabRoot}/Wildlife",
                $"{PrefabRoot}/Props",
                $"{PrefabRoot}/Characters",
                AnimRoot,
                MeshTreeRoot,
                FixedTexRoot,
                FixedMatRoot
            };
            foreach (var d in dirs)
            {
                if (!Directory.Exists(d)) Directory.CreateDirectory(d);
            }
            AssetDatabase.Refresh();
        }

        private static void ConfigureDownloadedTextureImporters()
        {
            bool anyReimported = false;

            // Configure newly acquired CC0 External & Professional hero textures
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/ThirdParty/AmbientCG", "Assets/ThirdParty/PolyHaven", "Assets/Echoverse/Art/External", "Assets/Echoverse/Art/Professional" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                if (ti == null) continue;

                string lower = Path.GetFileName(p).ToLowerInvariant();
                bool changed = false;

                if (lower.EndsWith(".exr"))
                {
                    if (ti.sRGBTexture || ti.wrapModeU != TextureWrapMode.Repeat || ti.wrapModeV != TextureWrapMode.Clamp || ti.mipmapEnabled)
                    {
                        ti.sRGBTexture = false;
                        ti.wrapModeU = TextureWrapMode.Repeat;
                        ti.wrapModeV = TextureWrapMode.Clamp;
                        ti.mipmapEnabled = false;
                        ti.textureCompression = TextureImporterCompression.Uncompressed;
                        changed = true;
                    }
                }
                else if (lower.Contains("normalgl") || lower.Contains("_nor_gl") || lower.EndsWith("_norm.png") || lower.EndsWith("_normal.png"))
                {
                    if (ti.textureType != TextureImporterType.NormalMap)
                    {
                        ti.textureType = TextureImporterType.NormalMap;
                        ti.sRGBTexture = false;
                        changed = true;
                    }
                }
                else if (lower.EndsWith("_diff.png") || lower.Contains("fir_tree_01_twig_diff"))
                {
                    if (!ti.alphaIsTransparency || !ti.mipMapsPreserveCoverage || ti.wrapMode != TextureWrapMode.Clamp)
                    {
                        ti.alphaIsTransparency = true;
                        ti.sRGBTexture = true;
                        ti.wrapMode = TextureWrapMode.Clamp;
                        ti.mipmapEnabled = true;
                        ti.mipMapsPreserveCoverage = true;
                        ti.alphaTestReferenceValue = 0.30f;
                        changed = true;
                    }
                }
                else if (lower.Contains("roughness") || lower.Contains("ambientocclusion") || lower.EndsWith("_ao.png") || lower.Contains("_rough") || lower.Contains("_arm") || lower.Contains("_alpha"))
                {
                    if (ti.sRGBTexture)
                    {
                        ti.sRGBTexture = false;
                        changed = true;
                    }
                }

                if (changed)
                {
                    ti.SaveAndReimport();
                    anyReimported = true;
                }
            }

            // Configure dedicated VFX sprite PNGs
            if (Directory.Exists("Assets/Echoverse/Textures/VFX"))
            {
                foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Echoverse/Textures/VFX" }))
                {
                    string p = AssetDatabase.GUIDToAssetPath(guid);
                    var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                    if (ti == null) continue;
                    if (!ti.alphaIsTransparency || ti.wrapMode != TextureWrapMode.Clamp)
                    {
                        ti.alphaIsTransparency = true;
                        ti.sRGBTexture = true;
                        ti.wrapMode = TextureWrapMode.Clamp;
                        ti.SaveAndReimport();
                        anyReimported = true;
                    }
                }
            }

            // Configure Riverfjs botanical leaf PNGs & Poly Haven RGBA TreesLOD textures with mipmaps & crisp alpha
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/ThirdParty/RiverfjsTrees", "Assets/Echoverse/Art/Immersive/TreesLOD/Textures" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                if (ti == null) continue;
                if (!ti.alphaIsTransparency || ti.wrapMode != TextureWrapMode.Clamp || ti.mipmapEnabled == false || !ti.mipMapsPreserveCoverage)
                {
                    ti.alphaIsTransparency = true;
                    ti.sRGBTexture = true;
                    ti.wrapMode = TextureWrapMode.Clamp;
                    ti.mipmapEnabled = true;
                    ti.mipMapsPreserveCoverage = true;
                    ti.alphaTestReferenceValue = 0.25f;
                    ti.SaveAndReimport();
                    anyReimported = true;
                }
            }

            if (anyReimported) AssetDatabase.Refresh();
        }

        private static int BuildSharedPbrMaterials()
        {
            int count = 0;

            // Poly Haven alpha cutout foliage
            if (CreateRgbaAlphaCutoutMaterial(
                "fern_02_Cutout",
                "Assets/ThirdParty/PolyHaven/Models/fern_02/textures/fern_02_diff_1k.jpg",
                "Assets/ThirdParty/PolyHaven/Models/fern_02/textures/fern_02_alpha_1k.png",
                "Assets/ThirdParty/PolyHaven/Models/fern_02/textures/fern_02_nor_gl_1k.jpg",
                $"{FixedTexRoot}/fern_02_rgba.png",
                new Color(0.92f, 0.98f, 0.88f), 0.38f, 0.18f) != null) count++;

            if (CreateRgbaAlphaCutoutMaterial(
                "shrub_01_Cutout",
                "Assets/ThirdParty/PolyHaven/Models/shrub_01/textures/shrub_01_diff_1k.jpg",
                "Assets/ThirdParty/PolyHaven/Models/shrub_01/textures/shrub_01_alpha_1k.png",
                "Assets/ThirdParty/PolyHaven/Models/shrub_01/textures/shrub_01_nor_gl_1k.jpg",
                $"{FixedTexRoot}/shrub_01_rgba.png",
                new Color(0.90f, 0.96f, 0.88f), 0.36f, 0.18f) != null) count++;

            // Full 2K PBR Realistic Surface Materials (dynamic rain wetness + winter snow accumulation!)
            string acg2k = "Assets/Echoverse/Art/External/Textures/AmbientCG2K";
            if (CreateFullPbrMaterial("Bark012_Mat", $"{acg2k}/Bark014/Bark014_2K-JPG", new Color(0.84f, 0.78f, 0.72f), 0.14f, 1.0f, new Vector2(2f, 3f)) != null) count++;
            if (CreateFullPbrMaterial("Rock058_Crag_Mat", $"{acg2k}/Rock063/Rock063_2K-JPG", new Color(0.84f, 0.84f, 0.86f), 0.22f, 1.15f, new Vector2(2f, 2f)) != null) count++;
            if (CreateFullPbrMaterial("Wood049_Sluice_Mat", "Assets/ThirdParty/AmbientCG/Wood049/Wood049_1K-JPG", new Color(0.76f, 0.66f, 0.56f), 0.22f, 0.95f, new Vector2(2f, 2f)) != null) count++;
            if (CreateFullPbrMaterial("Arch_Planks040_Mat", "Assets/ThirdParty/AmbientCG/Planks040/Planks040_1K-JPG", new Color(0.84f, 0.76f, 0.68f), 0.22f, 1.0f, new Vector2(2.2f, 2.2f)) != null) count++;
            if (CreateFullPbrMaterial("Arch_Bricks105_Mat", "Assets/ThirdParty/AmbientCG/Bricks105/Bricks105_1K-JPG", new Color(0.60f, 0.58f, 0.54f), 0.16f, 1.35f, new Vector2(0.85f, 1.25f)) != null) count++;
            if (CreateFullPbrMaterial("Arch_RoofingTiles_Mat", $"{acg2k}/RoofingTiles014A/RoofingTiles014A_2K-JPG", new Color(0.74f, 0.64f, 0.58f), 0.24f, 1.30f, new Vector2(2.4f, 2.4f)) != null) count++;
            if (CreateFullPbrMaterial("Arch_Plaster001_Mat", "Assets/ThirdParty/AmbientCG/Plaster001/Plaster001_1K-JPG", new Color(0.88f, 0.85f, 0.79f), 0.10f, 0.75f, new Vector2(1.8f, 1.8f)) != null) count++;
            if (CreateFullPbrMaterial("Arch_PavingStones_Mat", $"{acg2k}/PavingStones147/PavingStones147_2K-JPG", new Color(0.70f, 0.68f, 0.64f), 0.22f, 1.25f, new Vector2(1.6f, 1.6f)) != null) count++;
            if (CreateFullPbrMaterial("Arch_Rock064_Mat", $"{acg2k}/Rock064/Rock064_2K-JPG", new Color(0.78f, 0.82f, 0.77f), 0.18f, 1.25f, new Vector2(1.4f, 1.4f)) != null) count++;

            // 3D Meadow Grass Instanced Mesh + Material
            BuildInstancedGrassAssets();
            count++;

            // Dark Wrought Iron PBR material
            var iron = CreateSimpleLitMaterial("Arch_Iron_Mat", new Color(0.18f, 0.19f, 0.21f), 0.82f, 0.45f);
            if (iron != null) count++;

            // Warm Window Emissive PBR material
            var winMat = CreateSimpleLitMaterial("Arch_WindowEmissive_Mat", new Color(0.22f, 0.24f, 0.28f), 0.15f, 0.75f);
            if (winMat != null)
            {
                winMat.EnableKeyword("_EMISSION");
                winMat.SetColor("_EmissionColor", new Color(0.08f, 0.06f, 0.03f));
                EditorUtility.SetDirty(winMat);
                count++;
            }

            // Glowing Campfire Ember Bed material
            var emberMat = CreateSimpleLitMaterial("Campfire_Embers_Mat", new Color(0.16f, 0.08f, 0.05f), 0.0f, 0.12f);
            if (emberMat != null)
            {
                emberMat.EnableKeyword("_EMISSION");
                emberMat.SetColor("_EmissionColor", new Color(2.4f, 0.62f, 0.08f));
                EditorUtility.SetDirty(emberMat);
                count++;
            }

            // Organic fur bump material for wildlife coats
            var furMat = CreateFullPbrMaterial("Wildlife_Coat_Mat", "Assets/ThirdParty/AmbientCG/Ground037/Ground037_1K-JPG", Color.white, 0.16f, 0.5f, new Vector2(4f, 4f));
            if (furMat != null) count++;

            AssetDatabase.SaveAssets();
            return count;
        }

        private static Material CreateFullPbrMaterial(string matName, string acgPrefix, Color tint, float smoothness, float bumpScale, Vector2 tiling)
        {
            string matPath = $"{FixedMatRoot}/{matName}.mat";
            var shader = Shader.Find("Echoverse/RealisticSurfacePBR") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            var colTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{acgPrefix}_Color.jpg");
            var normTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{acgPrefix}_NormalGL.jpg");
            var roughTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{acgPrefix}_Roughness.jpg");
            var aoTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{acgPrefix}_AmbientOcclusion.jpg");

            if (colTex != null) mat.SetTexture("_BaseMap", colTex);
            if (normTex != null)
            {
                mat.SetTexture("_BumpMap", normTex);
                mat.SetFloat("_BumpScale", bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (roughTex != null) mat.SetTexture("_RoughnessMap", roughTex);
            if (aoTex != null)
            {
                mat.SetTexture("_OcclusionMap", aoTex);
                mat.SetFloat("_OcclusionStrength", 0.78f);
            }

            mat.SetTextureScale("_BaseMap", tiling);
            mat.SetTextureScale("_BumpMap", tiling);
            mat.SetVector("_Tiling", new Vector4(tiling.x, tiling.y, 0f, 0f));
            bool useTriplanar = matName.StartsWith("Arch_", StringComparison.OrdinalIgnoreCase)
                || matName.Contains("Sluice") || matName.Contains("Crag") || matName.Contains("Bark");
            mat.SetFloat("_UseTriplanar", useTriplanar ? 1f : 0f);
            mat.SetFloat("_TriplanarScale", matName.Contains("Roof") ? 0.55f : 0.42f);
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_SnowAccumulate", matName.Contains("Plaster") ? 0.15f : 0.88f);
            mat.SetFloat("_WetDarken", 0.72f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void BuildInstancedGrassAssets()
        {
            // 3 crossed slightly arched blades mesh for rich 3D volume from all viewing angles
            string meshPath = "Assets/Echoverse/Meshes/Valley/InstancedGrassClumpMesh.asset";
            var m = new Mesh { name = "InstancedGrassClumpMesh" };
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float[] yaws = { 0f, 60f, 120f };
            float w = 0.56f;
            float h = 0.64f;
            foreach (float yDeg in yaws)
            {
                Quaternion q = Quaternion.Euler(0f, yDeg, 0f);
                Vector3 r = q * Vector3.right;
                Vector3 f = q * Vector3.forward;
                int v = verts.Count;
                verts.Add(-r * (w * 0.5f));
                verts.Add(r * (w * 0.5f));
                verts.Add(-r * (w * 0.45f) + Vector3.up * (h * 0.52f) + f * 0.08f);
                verts.Add(r * (w * 0.45f) + Vector3.up * (h * 0.52f) + f * 0.08f);
                verts.Add(-r * (w * 0.36f) + Vector3.up * h + f * 0.16f);
                verts.Add(r * (w * 0.36f) + Vector3.up * h + f * 0.16f);

                for (int k = 0; k < 6; k++) norms.Add(Vector3.up);
                uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f));
                uvs.Add(new Vector2(0f, 0.5f)); uvs.Add(new Vector2(1f, 0.5f));
                uvs.Add(new Vector2(0f, 1f)); uvs.Add(new Vector2(1f, 1f));

                tris.Add(v + 0); tris.Add(v + 2); tris.Add(v + 1);
                tris.Add(v + 1); tris.Add(v + 2); tris.Add(v + 3);
                tris.Add(v + 2); tris.Add(v + 4); tris.Add(v + 3);
                tris.Add(v + 3); tris.Add(v + 4); tris.Add(v + 5);
            }
            m.SetVertices(verts); m.SetNormals(norms); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateTangents(); m.RecalculateBounds();
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing != null) AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(m, meshPath);

            string matPath = $"{FixedMatRoot}/Mat_MeadowGrass3D.mat";
            var folShader = Shader.Find("Echoverse/RealisticFoliage") ?? Shader.Find("Universal Render Pipeline/Lit");
            var gm = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (gm == null) { gm = new Material(folShader); AssetDatabase.CreateAsset(gm, matPath); }
            else gm.shader = folShader;

            gm.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Echoverse/Art/External/Textures/Foliage/GrassClump_Diff.png"));
            gm.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Echoverse/Art/External/Textures/Foliage/GrassClump_Norm.png"));
            gm.SetColor("_BaseColor", new Color(0.96f, 0.92f, 0.68f));
            gm.SetColor("_SubsurfaceColor", new Color(0.68f, 0.66f, 0.36f));
            gm.SetFloat("_SubsurfaceStrength", 0.32f);
            gm.SetFloat("_Cutoff", 0.32f);
            gm.SetFloat("_Smoothness", 0.14f);
            gm.SetFloat("_WindAmplitude", 0.14f);
            gm.SetFloat("_WindFlutter", 0.03f);
            gm.SetFloat("_IsDeciduous", 1.0f);
            gm.SetFloat("_GrassRootHeight", h);
            gm.enableInstancing = true;
            EditorUtility.SetDirty(gm);
        }

        private static Material CreateSimpleLitMaterial(string matName, Color tint, float metallic, float smoothness)
        {
            string matPath = $"{FixedMatRoot}/{matName}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateRgbaAlphaCutoutMaterial(
            string matName, string diffPath, string alphaPath, string normPath, string outPngPath,
            Color tint, float cutoff, float smoothness)
        {
            Texture2D combined = AssetDatabase.LoadAssetAtPath<Texture2D>(outPngPath);
            if (combined == null)
            {
                EnsureReadableTexture(diffPath, true);
                EnsureReadableTexture(alphaPath, false);
                var diffTex = AssetDatabase.LoadAssetAtPath<Texture2D>(diffPath);
                var alphaTex = AssetDatabase.LoadAssetAtPath<Texture2D>(alphaPath);
                if (diffTex != null && alphaTex != null)
                {
                    int w = diffTex.width;
                    int h = diffTex.height;
                    var diffPixels = diffTex.GetPixels32();
                    var texOut = new Texture2D(w, h, TextureFormat.RGBA32, true, false);
                    var outPixels = new Color32[w * h];
                    for (int y = 0; y < h; y++)
                    {
                        float v = (y + 0.5f) / h;
                        for (int x = 0; x < w; x++)
                        {
                            float u = (x + 0.5f) / w;
                            Color c = diffPixels[y * w + x];
                            Color aCol = alphaTex.GetPixelBilinear(u, v);
                            byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(aCol.r * 255f), 0, 255);
                            outPixels[y * w + x] = new Color32((byte)(c.r * 255f), (byte)(c.g * 255f), (byte)(c.b * 255f), a);
                        }
                    }
                    texOut.SetPixels32(outPixels);
                    texOut.Apply();
                    File.WriteAllBytes(outPngPath, texOut.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(texOut);
                    AssetDatabase.ImportAsset(outPngPath, ImportAssetOptions.ForceUpdate);
                    var ti = AssetImporter.GetAtPath(outPngPath) as TextureImporter;
                    if (ti != null)
                    {
                        ti.alphaIsTransparency = true;
                        ti.sRGBTexture = true;
                        ti.mipmapEnabled = true;
                        ti.mipMapsPreserveCoverage = true;
                        ti.alphaTestReferenceValue = cutoff;
                        ti.SaveAndReimport();
                    }
                    combined = AssetDatabase.LoadAssetAtPath<Texture2D>(outPngPath);
                }
            }

            string matPath = $"{FixedMatRoot}/{matName}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            if (combined != null) mat.SetTexture("_BaseMap", combined);
            var nTex = AssetDatabase.LoadAssetAtPath<Texture2D>(normPath);
            if (nTex != null)
            {
                mat.SetTexture("_BumpMap", nTex);
                mat.EnableKeyword("_NORMALMAP");
            }
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_AlphaClip", 1f);
            mat.SetFloat("_Cutoff", cutoff);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Cull", 0f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.renderQueue = (int)RenderQueue.AlphaTest;
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureReadableTexture(string path, bool srgb)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) return;
            if (!ti.isReadable || ti.sRGBTexture != srgb)
            {
                ti.isReadable = true;
                ti.sRGBTexture = srgb;
                ti.SaveAndReimport();
            }
        }

        // ==================== SEMI-REALISTIC TREES (RIVERFJS + LEAF CARDS) ====================

        private sealed class RiverTreeSpec
        {
            public string PrefabName;
            public string SpeciesDir;
            public float TargetHeight;
            public float LeafSize;
            public float CardDensity;
            public int MaxCards;
            public Color LeafTint;
            public Color BarkTint;
            public bool IsConifer;
        }

        private static GameObject BuildSemiRealisticTreeObject(RiverTreeSpec spec)
        {
            string baseDir = $"Assets/ThirdParty/RiverfjsTrees/{spec.SpeciesDir}";
            var trunkSrc = AssetDatabase.LoadAssetAtPath<GameObject>($"{baseDir}/trunk.glb");
            var simpleSrc = AssetDatabase.LoadAssetAtPath<GameObject>($"{baseDir}/trunk_simple.glb");
            var spawnSrc = AssetDatabase.LoadAssetAtPath<GameObject>($"{baseDir}/spawn.glb");
            // IMPORTANT: Strictly use output leaf.png (clean transparent cutout alpha), never leaf_hi.png (unmasked studio photo background)!
            var leafTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{baseDir}/leaf.png");

            // Bark PBR Material using Bark012 Color+NormalGL+AO tinted for species
            var barkMat = CreateFullPbrMaterial(
                $"TreeBark_{spec.SpeciesDir}_Mat",
                "Assets/ThirdParty/AmbientCG/Bark012/Bark012_1K-JPG",
                spec.BarkTint, 0.14f, 1.0f, new Vector2(2f, 4f));

            // Leaf Alpha-Clipped Double-Sided Material
            string leafMatPath = $"{FixedMatRoot}/TreeLeaf_{spec.SpeciesDir}_Mat.mat";
            var leafMat = AssetDatabase.LoadAssetAtPath<Material>(leafMatPath);
            if (leafMat == null)
            {
                leafMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(leafMat, leafMatPath);
            }
            // Force recreate leaf mesh if needed with updated density/size & clean leaf alpha cutout
            if (leafTex != null) leafMat.SetTexture("_BaseMap", leafTex);
            leafMat.SetColor("_BaseColor", spec.LeafTint);
            leafMat.SetFloat("_AlphaClip", 1f);
            leafMat.SetFloat("_Cutoff", 0.38f);
            leafMat.SetFloat("_Smoothness", 0.16f);
            leafMat.SetFloat("_Metallic", 0f);
            leafMat.SetFloat("_Cull", 0f);
            leafMat.EnableKeyword("_ALPHATEST_ON");
            leafMat.renderQueue = (int)RenderQueue.AlphaTest;
            leafMat.enableInstancing = true;
            EditorUtility.SetDirty(leafMat);

            // Generate / reuse crossed-quad Leaf Cards Mesh scattered on spawn.glb
            string leafMeshPath = $"{MeshTreeRoot}/{spec.SpeciesDir}_LeafCards.asset";
            var leafMesh = AssetDatabase.LoadAssetAtPath<Mesh>(leafMeshPath);
            if (leafMesh == null && spawnSrc != null)
            {
                leafMesh = GenerateLeafCardsMesh(spawnSrc, spec.LeafSize, spec.CardDensity, spec.MaxCards, spec.SpeciesDir.GetHashCode());
                AssetDatabase.CreateAsset(leafMesh, leafMeshPath);
            }

            var root = new GameObject(spec.PrefabName);
            float scaleFactor = 1f;

            // LOD0: Detailed trunk + leaf cards
            var lod0Trunk = (GameObject)PrefabUtility.InstantiatePrefab(trunkSrc);
            lod0Trunk.name = "Trunk_LOD0";
            lod0Trunk.transform.SetParent(root.transform, false);
            AssignMatToRenderers(lod0Trunk, barkMat);

            var lod0Leaves = new GameObject("Canopy_LOD0");
            lod0Leaves.transform.SetParent(root.transform, false);
            lod0Leaves.AddComponent<MeshFilter>().sharedMesh = leafMesh;
            var mr0 = lod0Leaves.AddComponent<MeshRenderer>();
            mr0.sharedMaterial = leafMat;
            mr0.shadowCastingMode = ShadowCastingMode.TwoSided;

            // Compute scale to match TargetHeight cleanly
            Bounds combinedBounds = ComputeWorldBounds(root);
            if (combinedBounds.size.y > 0.2f)
            {
                scaleFactor = spec.TargetHeight / combinedBounds.size.y;
                lod0Trunk.transform.localScale = Vector3.one * scaleFactor;
                lod0Leaves.transform.localScale = Vector3.one * scaleFactor;
                var scaledB = ComputeWorldBounds(root);
                float yDrop = -scaledB.min.y - 0.12f; // slight root embed
                lod0Trunk.transform.localPosition = new Vector3(0f, yDrop, 0f);
                lod0Leaves.transform.localPosition = new Vector3(0f, yDrop, 0f);
            }

            // LOD1: Simplified trunk + same leaf cards
            var lod1Trunk = (GameObject)PrefabUtility.InstantiatePrefab(simpleSrc != null ? simpleSrc : trunkSrc);
            lod1Trunk.name = "Trunk_LOD1";
            lod1Trunk.transform.SetParent(root.transform, false);
            lod1Trunk.transform.localScale = lod0Trunk.transform.localScale;
            lod1Trunk.transform.localPosition = lod0Trunk.transform.localPosition;
            AssignMatToRenderers(lod1Trunk, barkMat);

            var lodGroup = root.AddComponent<LODGroup>();
            var lods = new LOD[2];
            lods[0] = new LOD(0.28f, lod0Trunk.GetComponentsInChildren<Renderer>(true).Concat(new Renderer[] { mr0 }).ToArray());
            lods[1] = new LOD(0.015f, lod1Trunk.GetComponentsInChildren<Renderer>(true).Concat(new Renderer[] { mr0 }).ToArray());
            lodGroup.SetLODs(lods);
            lodGroup.RecalculateBounds();

            return root;
        }

        private static Mesh GenerateLeafCardsMesh(GameObject spawnRoot, float leafSize, float density, int maxCards, int seed)
        {
            var mfs = spawnRoot.GetComponentsInChildren<MeshFilter>(true);
            var triList = new List<(Vector3 a, Vector3 b, Vector3 c, Vector3 n, float area)>();
            double totalArea = 0;

            foreach (var mf in mfs)
            {
                var m = mf.sharedMesh;
                if (m == null) continue;
                var verts = m.vertices;
                var norms = m.normals;
                var tris = m.triangles;
                Matrix4x4 l2w = spawnRoot.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;

                for (int i = 0; i < tris.Length; i += 3)
                {
                    Vector3 a = l2w.MultiplyPoint3x4(verts[tris[i]]);
                    Vector3 b = l2w.MultiplyPoint3x4(verts[tris[i + 1]]);
                    Vector3 c = l2w.MultiplyPoint3x4(verts[tris[i + 2]]);
                    Vector3 cr = Vector3.Cross(b - a, c - a);
                    float area = cr.magnitude * 0.5f;
                    if (area < 1e-6f) continue;
                    Vector3 n = (norms != null && norms.Length > tris[i])
                        ? l2w.MultiplyVector(norms[tris[i]]).normalized
                        : cr.normalized;
                    totalArea += area;
                    triList.Add((a, b, c, n, area));
                }
            }

            int cardCount = Mathf.Clamp(Mathf.CeilToInt((float)totalArea * density * 0.45f), 280, maxCards);
            var rng = new System.Random(seed ^ 47119);
            int vertsCount = cardCount * 8; // 2 crossed quads = 8 vertices, 4 triangles = 12 indices per card
            var outVerts = new Vector3[vertsCount];
            var outNorms = new Vector3[vertsCount];
            var outUvs = new Vector2[vertsCount];
            var outTris = new int[cardCount * 12];

            // Build cumulative CDF for area-weighted sampling
            var cdf = new double[triList.Count];
            double acc = 0;
            for (int i = 0; i < triList.Count; i++)
            {
                acc += triList[i].area;
                cdf[i] = acc;
            }

            for (int cIdx = 0; cIdx < cardCount; cIdx++)
            {
                double pick = rng.NextDouble() * acc;
                int lo = 0, hi = cdf.Length - 1;
                while (lo < hi)
                {
                    int mid = (lo + hi) >> 1;
                    if (cdf[mid] < pick) lo = mid + 1; else hi = mid;
                }
                var tri = triList[lo];

                float r1 = Mathf.Sqrt((float)rng.NextDouble());
                float r2 = (float)rng.NextDouble();
                Vector3 pos = tri.a * (1f - r1) + tri.b * (r1 * (1f - r2)) + tri.c * (r1 * r2) + tri.n * 0.04f;

                float s = leafSize * Mathf.Lerp(1.05f, 1.55f, (float)rng.NextDouble());
                float yaw = (float)rng.NextDouble() * 360f;
                float pitch = Mathf.Lerp(-38f, 38f, (float)rng.NextDouble());
                float roll = Mathf.Lerp(-38f, 38f, (float)rng.NextDouble());
                Quaternion rotA = Quaternion.LookRotation(tri.n.sqrMagnitude > 0.01f ? tri.n : Vector3.up) * Quaternion.Euler(pitch, yaw, roll);
                Quaternion rotB = rotA * Quaternion.Euler(65f, 45f, 20f);

                int vBase = cIdx * 8;
                int tBase = cIdx * 12;

                // Quad 1
                WriteQuad(outVerts, outNorms, outUvs, outTris, vBase, tBase, pos, rotA, s, Vector3.Normalize(pos + Vector3.up * 0.5f));
                // Crossed Quad 2
                WriteQuad(outVerts, outNorms, outUvs, outTris, vBase + 4, tBase + 6, pos, rotB, s * 0.92f, Vector3.Normalize(pos + Vector3.up * 0.5f));
            }

            var mesh = new Mesh { name = "LeafCardsMesh", indexFormat = vertsCount > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.vertices = outVerts;
            mesh.normals = outNorms;
            mesh.uv = outUvs;
            mesh.triangles = outTris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void WriteQuad(Vector3[] verts, Vector3[] norms, Vector2[] uvs, int[] tris, int vb, int tb, Vector3 center, Quaternion rot, float size, Vector3 radialNormal)
        {
            float hs = size * 0.5f;
            Vector3 right = rot * Vector3.right * hs;
            Vector3 up = rot * Vector3.up * hs;
            Vector3 n = Vector3.Slerp(rot * Vector3.forward, radialNormal, 0.45f).normalized;

            verts[vb + 0] = center - right - up;
            verts[vb + 1] = center + right - up;
            verts[vb + 2] = center + right + up;
            verts[vb + 3] = center - right + up;

            for (int k = 0; k < 4; k++) norms[vb + k] = n;

            uvs[vb + 0] = new Vector2(0, 0);
            uvs[vb + 1] = new Vector2(1, 0);
            uvs[vb + 2] = new Vector2(1, 1);
            uvs[vb + 3] = new Vector2(0, 1);

            tris[tb + 0] = vb + 0; tris[tb + 1] = vb + 2; tris[tb + 2] = vb + 1;
            tris[tb + 3] = vb + 0; tris[tb + 4] = vb + 3; tris[tb + 5] = vb + 2;
        }

        // ==================== ANIMATORS ====================

        private static Dictionary<string, RuntimeAnimatorController> BuildWildlifeAnimators()
        {
            var result = new Dictionary<string, RuntimeAnimatorController>();
            string[] quads = { "Deer", "Stag", "Fox", "Wolf" };
            foreach (var q in quads)
            {
                string glbPath = $"Assets/ThirdParty/Quaternius/Animals/{q}.glb";
                var clips = AssetDatabase.LoadAllAssetsAtPath(glbPath).OfType<AnimationClip>().ToList();
                var idleClip = CloneLoopingClip(FindClip(clips, "Idle"), $"{AnimRoot}/{q}_Idle.anim");
                var eatClip = CloneLoopingClip(FindClip(clips, "Eating") ?? idleClip, $"{AnimRoot}/{q}_Eating.anim");
                var walkClip = CloneLoopingClip(FindClip(clips, "Walk") ?? idleClip, $"{AnimRoot}/{q}_Walk.anim");
                var gallopClip = CloneLoopingClip(FindClip(clips, "Gallop") ?? walkClip, $"{AnimRoot}/{q}_Gallop.anim");

                string ctrlPath = $"{AnimRoot}/{q}.controller";
                var ctrl = CreateOrResetController(ctrlPath);
                ctrl.AddParameter("State", AnimatorControllerParameterType.Int);
                var sm = ctrl.layers[0].stateMachine;

                var stIdle = sm.AddState("Idle"); stIdle.motion = idleClip;
                var stEat = sm.AddState("Eat"); stEat.motion = eatClip;
                var stWalk = sm.AddState("Walk"); stWalk.motion = walkClip;
                var stGallop = sm.AddState("Gallop"); stGallop.motion = gallopClip;
                sm.defaultState = stIdle;

                AddIntTransition(sm, stIdle, 0);
                AddIntTransition(sm, stEat, 1);
                AddIntTransition(sm, stWalk, 2);
                AddIntTransition(sm, stGallop, 3);

                EditorUtility.SetDirty(ctrl);
                result[q] = ctrl;
            }

            var singleSpecies = new (string key, string glbPath, string clipMatch)[]
            {
                ("Fish1", "Assets/ThirdParty/Quaternius/Animals/Fish1.glb", "Swim"),
                ("Fish2", "Assets/ThirdParty/Quaternius/Animals/Fish2.glb", "Swim"),
                ("Bee",   "Assets/ThirdParty/Quaternius/Animals/Bee.glb",   "Flying"),
                ("Stork", "Assets/ThirdParty/ThreeJS/Stork.glb",            "stork"),
                ("Parrot","Assets/ThirdParty/ThreeJS/Parrot.glb",           "parrot")
            };
            foreach (var s in singleSpecies)
            {
                var clips = AssetDatabase.LoadAllAssetsAtPath(s.glbPath).OfType<AnimationClip>().ToList();
                var raw = FindClip(clips, s.clipMatch) ?? clips.FirstOrDefault();
                var loop = CloneLoopingClip(raw, $"{AnimRoot}/{s.key}_Loop.anim");
                var ctrl = CreateOrResetController($"{AnimRoot}/{s.key}.controller");
                var sm = ctrl.layers[0].stateMachine;
                var st = sm.AddState("Loop");
                st.motion = loop;
                sm.defaultState = st;
                EditorUtility.SetDirty(ctrl);
                result[s.key] = ctrl;
            }
            return result;
        }

        private static AnimationClip FindClip(List<AnimationClip> clips, string keyword)
        {
            var exact = clips.FirstOrDefault(c => c.name.EndsWith("|" + keyword, StringComparison.OrdinalIgnoreCase) || c.name.Equals(keyword, StringComparison.OrdinalIgnoreCase));
            return exact ?? clips.FirstOrDefault(c => c.name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static AnimationClip CloneLoopingClip(AnimationClip source, string outPath)
        {
            if (source == null) return null;
            if (AssetDatabase.LoadAssetAtPath<AnimationClip>(outPath) != null) AssetDatabase.DeleteAsset(outPath);
            var copy = UnityEngine.Object.Instantiate(source);
            copy.wrapMode = WrapMode.Loop;
            AssetDatabase.CreateAsset(copy, outPath);
            var settings = AnimationUtility.GetAnimationClipSettings(copy);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(copy, settings);
            EditorUtility.SetDirty(copy);
            return AssetDatabase.LoadAssetAtPath<AnimationClip>(outPath);
        }

        private static void RelaxIdleArmPose(AnimationClip clip, string modelPath)
        {
            if (clip == null || string.IsNullOrEmpty(modelPath)) return;
            var modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (modelPrefab == null) return;

            var inst = UnityEngine.Object.Instantiate(modelPrefab);
            inst.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.identity;

                Transform FindBone(string name) => inst.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
                var lArm = FindBone("LeftArm");
                var lFore = FindBone("LeftForeArm");
                var rArm = FindBone("RightArm");
                var rFore = FindBone("RightForeArm");
                if (lArm == null || rArm == null) return;

                var bindings = AnimationUtility.GetCurveBindings(clip);

                // Apply clip curves manually from Armature downward so EditMode Sampling quirks never skip bone poses
                void ApplyClipFrame0(Transform t)
                {
                    string rel = GetRelativePath(inst.transform, t);
                    if (!string.IsNullOrEmpty(rel))
                    {
                        var bx = bindings.FirstOrDefault(b => b.path == rel && b.propertyName == "m_LocalRotation.x");
                        var by = bindings.FirstOrDefault(b => b.path == rel && b.propertyName == "m_LocalRotation.y");
                        var bz = bindings.FirstOrDefault(b => b.path == rel && b.propertyName == "m_LocalRotation.z");
                        var bw = bindings.FirstOrDefault(b => b.path == rel && b.propertyName == "m_LocalRotation.w");
                        if (!string.IsNullOrEmpty(bx.path) && !string.IsNullOrEmpty(bw.path))
                        {
                            var cx = AnimationUtility.GetEditorCurve(clip, bx);
                            var cy = AnimationUtility.GetEditorCurve(clip, by);
                            var cz = AnimationUtility.GetEditorCurve(clip, bz);
                            var cw = AnimationUtility.GetEditorCurve(clip, bw);
                            if (cx != null && cy != null && cz != null && cw != null)
                                t.localRotation = new Quaternion(cx.Evaluate(0f), cy.Evaluate(0f), cz.Evaluate(0f), cw.Evaluate(0f)).normalized;
                        }
                    }
                    for (int i = 0; i < t.childCount; i++) ApplyClipFrame0(t.GetChild(i));
                }
                ApplyClipFrame0(inst.transform);

                void AlignBoneWorldDir(Transform bone, string boneName, Vector3 targetWorldDir)
                {
                    if (bone == null || bone.parent == null || bone.childCount == 0) return;
                    var qx = bindings.FirstOrDefault(b => b.path.EndsWith("/" + boneName) && b.propertyName == "m_LocalRotation.x");
                    var qy = bindings.FirstOrDefault(b => b.path.EndsWith("/" + boneName) && b.propertyName == "m_LocalRotation.y");
                    var qz = bindings.FirstOrDefault(b => b.path.EndsWith("/" + boneName) && b.propertyName == "m_LocalRotation.z");
                    var qw = bindings.FirstOrDefault(b => b.path.EndsWith("/" + boneName) && b.propertyName == "m_LocalRotation.w");
                    if (string.IsNullOrEmpty(qx.path) || string.IsNullOrEmpty(qw.path)) return;

                    var cx = AnimationUtility.GetEditorCurve(clip, qx);
                    var cy = AnimationUtility.GetEditorCurve(clip, qy);
                    var cz = AnimationUtility.GetEditorCurve(clip, qz);
                    var cw = AnimationUtility.GetEditorCurve(clip, qw);
                    if (cx == null || cy == null || cz == null || cw == null) return;

                    Vector3 curDir = (bone.GetChild(0).position - bone.position).normalized;
                    if (curDir.sqrMagnitude < 0.01f) return;
                    Quaternion worldDelta = Quaternion.FromToRotation(curDir, targetWorldDir.normalized);
                    Quaternion parentRot = bone.parent.rotation;
                    Quaternion localDeltaLeft = Quaternion.Inverse(parentRot) * worldDelta * parentRot;
                    bone.localRotation = (localDeltaLeft * bone.localRotation).normalized;

                    var keys = cx.keys;
                    var kx = new Keyframe[keys.Length];
                    var ky = new Keyframe[keys.Length];
                    var kz = new Keyframe[keys.Length];
                    var kw = new Keyframe[keys.Length];
                    for (int i = 0; i < keys.Length; i++)
                    {
                        float t = keys[i].time;
                        Quaternion q = new Quaternion(cx.Evaluate(t), cy.Evaluate(t), cz.Evaluate(t), cw.Evaluate(t)).normalized;
                        Quaternion adj = (localDeltaLeft * q).normalized;
                        if (i > 0 && Quaternion.Dot(adj, new Quaternion(kx[i - 1].value, ky[i - 1].value, kz[i - 1].value, kw[i - 1].value)) < 0f)
                            adj = new Quaternion(-adj.x, -adj.y, -adj.z, -adj.w);
                        kx[i] = new Keyframe(t, adj.x);
                        ky[i] = new Keyframe(t, adj.y);
                        kz[i] = new Keyframe(t, adj.z);
                        kw[i] = new Keyframe(t, adj.w);
                    }
                    AnimationUtility.SetEditorCurve(clip, qx, new AnimationCurve(kx));
                    AnimationUtility.SetEditorCurve(clip, qy, new AnimationCurve(ky));
                    AnimationUtility.SetEditorCurve(clip, qz, new AnimationCurve(kz));
                    AnimationUtility.SetEditorCurve(clip, qw, new AnimationCurve(kw));
                }

                static string GetRelativePath(Transform root, Transform t)
                {
                    if (t == root) return string.Empty;
                    string p = t.name;
                    while (t.parent != null && t.parent != root) { t = t.parent; p = t.name + "/" + p; }
                    return p;
                }

                // Relax arms cleanly to natural human standing posture (~9deg out from torso, slight forward elbow bend)
                float sideSignL = lArm.position.x <= rArm.position.x ? -1f : 1f;
                AlignBoneWorldDir(lArm, "LeftArm", (Vector3.down * 0.97f + Vector3.right * (sideSignL * 0.13f) + inst.transform.forward * 0.04f));
                AlignBoneWorldDir(rArm, "RightArm", (Vector3.down * 0.97f + Vector3.right * (-sideSignL * 0.13f) + inst.transform.forward * 0.04f));
                AlignBoneWorldDir(lFore, "LeftForeArm", (Vector3.down * 0.93f + Vector3.right * (sideSignL * 0.08f) + inst.transform.forward * 0.22f));
                AlignBoneWorldDir(rFore, "RightForeArm", (Vector3.down * 0.93f + Vector3.right * (-sideSignL * 0.08f) + inst.transform.forward * 0.22f));
                EditorUtility.SetDirty(clip);
                AssetDatabase.SaveAssets();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(inst);
            }
        }

        public static void EnsureWalkableBridgeColliders(GameObject bridgeRoot, float lengthX, float widthZ, float deckTopY)
        {
            if (bridgeRoot == null) return;
            foreach (var col in bridgeRoot.GetComponents<BoxCollider>())
                UnityEngine.Object.DestroyImmediate(col);
            for (int i = bridgeRoot.transform.childCount - 1; i >= 0; i--)
            {
                var ch = bridgeRoot.transform.GetChild(i);
                if (ch.name.StartsWith("WalkRamp_"))
                    UnityEngine.Object.DestroyImmediate(ch.gameObject);
            }

            // Walkable thin deck slab (entries at +/-X completely open!)
            var deckCol = bridgeRoot.AddComponent<BoxCollider>();
            deckCol.center = new Vector3(0f, deckTopY - 0.14f, 0f);
            deckCol.size = new Vector3(lengthX, 0.28f, widthZ);

            // Smooth sloped approach ramp colliders at both ends so Player & Horse step up effortlessly
            float rampLen = 2.6f;
            float dropY = Mathf.Max(0.25f, deckTopY + 0.15f);
            float pitchDeg = Mathf.Atan2(dropY, rampLen) * Mathf.Rad2Deg;
            foreach (float sign in new[] { -1f, 1f })
            {
                var rampGo = new GameObject(sign < 0 ? "WalkRamp_West" : "WalkRamp_East");
                rampGo.transform.SetParent(bridgeRoot.transform, false);
                rampGo.transform.localPosition = new Vector3(sign * (lengthX * 0.5f + rampLen * 0.42f), deckTopY - dropY * 0.5f - 0.08f, 0f);
                rampGo.transform.localRotation = Quaternion.Euler(0f, 0f, sign * (-pitchDeg));
                var rc = rampGo.AddComponent<BoxCollider>();
                rc.size = new Vector3(rampLen, 0.28f, widthZ * 0.92f);
            }

            // Side safety rails outboard of walkable walkway
            float halfW = Mathf.Max(1.6f, widthZ * 0.5f - 0.22f);
            foreach (float sign in new[] { -1f, 1f })
            {
                var railCol = bridgeRoot.AddComponent<BoxCollider>();
                railCol.center = new Vector3(0f, deckTopY + 0.52f, sign * halfW);
                railCol.size = new Vector3(lengthX, 1.05f, 0.36f);
            }
        }

        public static void UpgradeAllFoliageAndPlasterMaterials()
        {
            var foliageShader = Shader.Find("Echoverse/RealisticFoliage");
            if (foliageShader != null)
            {
                string[] guids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/Echoverse/Materials/ThirdPartyFixed/Foliage" });
                foreach (string g in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(g);
                    var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (m == null) continue;
                    string n = m.name.ToLowerInvariant();
                    if (!n.Contains("twig") && !n.Contains("leaves") && !n.Contains("fern") && !n.Contains("shrub")) continue;

                    Texture baseTex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : (m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null);
                    Texture normTex = m.HasProperty("_BumpMap") ? m.GetTexture("_BumpMap") : null;
                    Color baseCol = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;

                    m.shader = foliageShader;
                    if (baseTex != null) m.SetTexture("_MainTex", baseTex);
                    if (normTex != null) m.SetTexture("_BumpMap", normTex);

                    bool isDeciduous = n.Contains("island_tree") || n.Contains("jacaranda") || n.Contains("tree_small");
                    if (n.Contains("fir_sapling_medium_twigs"))
                    {
                        // Brighten near-black fir_sapling_medium_twigs_rgba texture into sunlit alpine pine green
                        m.SetColor("_BaseColor", new Color(1.85f, 2.10f, 1.48f, 1f));
                        m.SetFloat("_Cutoff", 0.18f);
                    }
                    else if (n.Contains("fir_tree_01_twig") || n.Contains("pine_sapling") || n.Contains("fir_sapling_twigs"))
                    {
                        m.SetColor("_BaseColor", new Color(1.08f, 1.28f, 0.85f, 1f));
                        m.SetFloat("_Cutoff", 0.16f);
                    }
                    else if (n.Contains("island_tree_01_leaves") || n.Contains("island_tree_02_leaves"))
                    {
                        m.SetColor("_BaseColor", new Color(1.95f, 2.28f, 1.38f, 1f));
                        m.SetFloat("_Cutoff", 0.22f);
                    }
                    else
                    {
                        m.SetColor("_BaseColor", new Color(Mathf.Clamp(baseCol.r * 1.15f, 0.65f, 1.35f), Mathf.Clamp(baseCol.g * 1.18f, 0.72f, 1.45f), Mathf.Clamp(baseCol.b * 1.10f, 0.55f, 1.25f), 1f));
                        m.SetFloat("_Cutoff", 0.24f);
                    }
                    m.SetFloat("_IsDeciduous", isDeciduous ? 1f : 0f);
                    m.SetFloat("_SubsurfaceStrength", 0.62f);
                    m.SetColor("_SubsurfaceColor", new Color(0.56f, 0.78f, 0.28f, 1f));
                    m.SetFloat("_WindAmplitude", 0.14f);
                    m.SetFloat("_WindFlutter", 0.045f);
                    m.SetFloat("_GrassRootHeight", 0f);
                    m.enableInstancing = true;
                    EditorUtility.SetDirty(m);
                }
            }

            // Warm cream limestone plaster tint for Village architecture (avoid cool shadow cast)
            var plaster = AssetDatabase.LoadAssetAtPath<Material>("Assets/Echoverse/Materials/ThirdPartyFixed/Arch_Plaster001_Mat.mat");
            if (plaster != null)
            {
                if (plaster.HasProperty("_BaseColor")) plaster.SetColor("_BaseColor", new Color(0.96f, 0.91f, 0.82f, 1f));
                if (plaster.HasProperty("_Color")) plaster.SetColor("_Color", new Color(0.96f, 0.91f, 0.82f, 1f));
                if (plaster.HasProperty("_BaseMap")) plaster.SetTextureScale("_BaseMap", new Vector2(3.2f, 3.2f));
                if (plaster.HasProperty("_BumpMap")) plaster.SetTextureScale("_BumpMap", new Vector2(3.2f, 3.2f));
                EditorUtility.SetDirty(plaster);
            }

            // Warm ochre-olive tint for Meadow Grass blending softly into valley floor
            var grassMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Echoverse/Materials/ThirdPartyFixed/Mat_MeadowGrass3D.mat");
            if (grassMat != null)
            {
                if (grassMat.HasProperty("_BaseColor")) grassMat.SetColor("_BaseColor", new Color(1.18f, 1.08f, 0.78f, 1f));
                if (grassMat.HasProperty("_SubsurfaceColor")) grassMat.SetColor("_SubsurfaceColor", new Color(0.78f, 0.72f, 0.42f, 1f));
                if (grassMat.HasProperty("_SubsurfaceStrength")) grassMat.SetFloat("_SubsurfaceStrength", 0.42f);
                if (grassMat.HasProperty("_Smoothness")) grassMat.SetFloat("_Smoothness", 0.14f);
                EditorUtility.SetDirty(grassMat);
            }
            AssetDatabase.SaveAssets();
        }

        private static AnimatorController CreateOrResetController(string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (existing != null)
            {
                existing.parameters = new AnimatorControllerParameter[0];
                if (existing.layers != null && existing.layers.Length > 0)
                {
                    var sm = existing.layers[0].stateMachine;
                    foreach (var st in sm.states.ToArray()) sm.RemoveState(st.state);
                    foreach (var tr in sm.anyStateTransitions.ToArray()) sm.RemoveAnyStateTransition(tr);
                    foreach (var sub in sm.stateMachines.ToArray()) sm.RemoveStateMachine(sub.stateMachine);
                    EditorUtility.SetDirty(sm);
                }
                EditorUtility.SetDirty(existing);
                return existing;
            }
            return AnimatorController.CreateAnimatorControllerAtPath(path);
        }

        private static void AddIntTransition(AnimatorStateMachine sm, AnimatorState target, int val)
        {
            var t = sm.AddAnyStateTransition(target);
            t.hasExitTime = false;
            t.duration = 0.18f;
            t.canTransitionToSelf = false;
            t.AddCondition(AnimatorConditionMode.Equals, val, "State");
        }

        // ==================== PREFAB BUILDERS ====================

        private static void BuildNaturePrefabs(List<string> built)
        {
            var fernMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/fern_02_Cutout.mat");
            var shrubMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/shrub_01_Cutout.mat");
            var barkMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/Bark012_Mat.mat");

            // REAL POLY HAVEN 3D PHOTOGRAMMETRY MULTI-LOD TREES, MATURE CANOPIES & SHRUBS (CC0 1.0)
            // Use foliage-preserving ProFir conifers (intact twig card islands, zero collapsed sticks!)
            built.Add(SaveSeparateLodGlbPrefab($"{PrefabRoot}/Nature/Tree_MatureFir_B.prefab",
                "Assets/Echoverse/Art/Professional/Trees/Tree_ProFir_A_LOD0.glb",
                "Assets/Echoverse/Art/Professional/Trees/Tree_ProFir_A_LOD1.glb",
                "Assets/Echoverse/Art/Professional/Trees/Tree_ProFir_A_LOD2.glb", 0.42f, true));
            built.Add(SaveSeparateLodGlbPrefab($"{PrefabRoot}/Nature/Tree_MatureFir_C.prefab",
                "Assets/Echoverse/Art/Professional/Trees/Tree_ProFir_B_LOD0.glb",
                "Assets/Echoverse/Art/Professional/Trees/Tree_ProFir_B_LOD1.glb",
                "Assets/Echoverse/Art/Professional/Trees/Tree_ProFir_B_LOD2.glb", 0.40f, true));
            built.Add(SaveSeparateLodGlbPrefab($"{PrefabRoot}/Nature/Tree_ProFir_A.prefab",
                "Assets/Echoverse/Art/Professional/Trees/Tree_ProFir_A_LOD0.glb",
                "Assets/Echoverse/Art/Professional/Trees/Tree_ProFir_A_LOD1.glb",
                "Assets/Echoverse/Art/Professional/Trees/Tree_ProFir_A_LOD2.glb", 0.42f, true));
            built.Add(SaveSeparateLodGlbPrefab($"{PrefabRoot}/Nature/Tree_ProFir_B.prefab",
                "Assets/Echoverse/Art/Professional/Trees/Tree_ProFir_B_LOD0.glb",
                "Assets/Echoverse/Art/Professional/Trees/Tree_ProFir_B_LOD1.glb",
                "Assets/Echoverse/Art/Professional/Trees/Tree_ProFir_B_LOD2.glb", 0.40f, true));

            var polyHavenTrees = new (string name, string glb, float trunkRadius, bool isTree)[]
            {
                ("Tree_MatureValley_A",    "Assets/Echoverse/Art/LivingWorld/LODs/Tree_MatureValley_A.glb",    0.34f, true),
                ("Tree_MatureBroadleaf_A", "Assets/Echoverse/Art/LivingWorld/LODs/Tree_MatureBroadleaf_A.glb", 0.38f, true),
                ("Tree_ConiferTall_A",     "Assets/Echoverse/Art/Immersive/TreesLOD/Tree_ConiferTall_A.glb",   0.38f, true),
                ("Tree_ConiferTall_B",     "Assets/Echoverse/Art/Immersive/TreesLOD/Tree_ConiferTall_B.glb",   0.40f, true),
                ("Tree_ConiferTall_C",     "Assets/Echoverse/Art/Immersive/TreesLOD/Tree_ConiferTall_C.glb",   0.35f, true),
                ("Tree_FirMid_A",          "Assets/Echoverse/Art/Immersive/TreesLOD/Tree_FirMid_A.glb",        0.26f, true),
                ("Tree_FirMid_B",          "Assets/Echoverse/Art/Immersive/TreesLOD/Tree_FirMid_B.glb",        0.28f, true),
                ("Tree_PineYoung_A",       "Assets/Echoverse/Art/Immersive/TreesLOD/Tree_PineYoung_A.glb",     0.22f, true),
                ("Tree_PineYoung_B",       "Assets/Echoverse/Art/Immersive/TreesLOD/Tree_PineYoung_B.glb",     0.22f, true),
                ("Tree_Broadleaf_A",       "Assets/Echoverse/Art/Immersive/TreesLOD/Tree_Broadleaf_A.glb",     0.36f, true),
                ("Tree_Broadleaf_B",       "Assets/Echoverse/Art/Immersive/TreesLOD/Tree_Broadleaf_B.glb",     0.34f, true),
                ("Shrub_Valley_A",         "Assets/Echoverse/Art/Immersive/TreesLOD/Shrub_Valley_A.glb",       0f,    false),
                ("Shrub_Valley_B",         "Assets/Echoverse/Art/Immersive/TreesLOD/Shrub_Valley_B.glb",       0f,    false),
            };
            foreach (var (prefName, glb, rad, isTree) in polyHavenTrees)
                built.Add(SaveMultiLodGlbPrefab($"{PrefabRoot}/Nature/{prefName}.prefab", glb, rad, isTree));

            // Dead weathered alpine pine (using 2K Bark014 PBR material)
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Nature/Tree_DeadPine.prefab", "Assets/ThirdParty/CC0Tree/SM_DeadPineTree.fbx", 1.85f, true, barkMat, addCapsuleCollider: true));

            // Composite Fallable Realistic Alpine Spruce (Decimated Poly Haven stump + Mature Fir crown)
            var fallRoot = new GameObject("Tree_Fallable");
            InstantiateMultiLodChild("Assets/Echoverse/Art/LivingWorld/LODs/TreeStump_A_LOD.glb", "Stump", fallRoot.transform);
            var topplePivot = new GameObject("TopplePivot");
            topplePivot.transform.SetParent(fallRoot.transform, false);
            topplePivot.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            var fallCrown = InstantiateMultiLodChild("Assets/Echoverse/Art/LivingWorld/LODs/Tree_MatureFir_C.glb", "FallCrown_RealConifer", topplePivot.transform);
            fallCrown.transform.localPosition = new Vector3(0f, -0.55f, 0f);
            var col = topplePivot.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 5.5f, 0f);
            col.radius = 0.42f;
            col.height = 11.0f;
            built.Add(SavePrefab(fallRoot, $"{PrefabRoot}/Nature/Tree_Fallable.prefab"));

            // Forest detritus & Blender-decimated LODs (eliminates raw 101k-377k mesh bottleneck!)
            built.Add(SaveMultiLodGlbPrefab($"{PrefabRoot}/Nature/DeadTrunk_A.prefab", "Assets/Echoverse/Art/LivingWorld/LODs/DeadTrunk_A_LOD.glb", 0f, false, addBoxCollider: true));
            built.Add(SaveMultiLodGlbPrefab($"{PrefabRoot}/Nature/DeadTrunk_B.prefab", "Assets/Echoverse/Art/LivingWorld/LODs/DeadTrunk_B_LOD.glb", 0f, false, addBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Nature/DryBranches.prefab", "Assets/ThirdParty/PolyHaven/Models/dry_branches_medium_01/dry_branches_medium_01.fbx", 1.25f, true, addBoxCollider: true));
            built.Add(SaveMultiLodGlbPrefab($"{PrefabRoot}/Nature/TreeStump.prefab", "Assets/Echoverse/Art/LivingWorld/LODs/TreeStump_A_LOD.glb", 0f, false, addBoxCollider: true));
            built.Add(SaveMultiLodGlbPrefab($"{PrefabRoot}/Nature/TreeStump_B.prefab", "Assets/Echoverse/Art/LivingWorld/LODs/TreeStump_B_LOD.glb", 0f, false, addBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Nature/RootCluster.prefab", "Assets/ThirdParty/PolyHaven/Models/root_cluster_01/root_cluster_01.gltf", 0.95f, true));
            built.Add(SaveGroundedChildVariantPrefab($"{PrefabRoot}/Nature/BarkDebris.prefab", "Assets/ThirdParty/PolyHaven/Models/bark_debris_01/bark_debris_01.gltf", "bark_debris_01_d", 1.4f));

            // Photo-realistic understory shrubs, ferns, grass, and wildflowers (all LOD-decimated!)
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Nature/Fern.prefab", "Assets/ThirdParty/PolyHaven/Models/fern_02/fern_02.fbx", 1.35f, true, fernMat));
            built.Add(SaveMultiLodGlbPrefab($"{PrefabRoot}/Nature/Shrub.prefab", "Assets/Echoverse/Art/LivingWorld/LODs/Shrub_ForestLOD.glb", 0f, false));
            built.Add(SaveMultiLodGlbPrefab($"{PrefabRoot}/Nature/Shrub_Searsia.prefab", "Assets/Echoverse/Art/LivingWorld/LODs/Shrub_SearsiaLOD.glb", 0f, false));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Nature/Grass_Bermuda.prefab", "Assets/Echoverse/Art/External/Nature/grass_bermuda_01/grass_bermuda_01.gltf", 1.65f, true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Nature/Flower_Celandine.prefab", "Assets/Echoverse/Art/External/Nature/celandine_01/celandine_01.gltf", 1.15f, true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Nature/Shrub_Sorrel.prefab", "Assets/Echoverse/Art/External/Nature/shrub_sorrel_01/shrub_sorrel_01.gltf", 1.20f, true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Nature/Weed_Plant.prefab", "Assets/Echoverse/Art/External/Nature/weed_plant_02/weed_plant_02.gltf", 1.15f, true));
            built.Add(SaveGroundedChildVariantPrefab($"{PrefabRoot}/Nature/Shrub_LargeA.prefab", "Assets/ThirdParty/PolyHaven/Models/shrub_02/shrub_02.gltf", "shrub_02_b", 0.95f));
            built.Add(SaveGroundedChildVariantPrefab($"{PrefabRoot}/Nature/Shrub_LargeB.prefab", "Assets/ThirdParty/PolyHaven/Models/shrub_02/shrub_02.gltf", "shrub_02_c", 0.85f));
            built.Add(SaveGroundedChildVariantPrefab($"{PrefabRoot}/Nature/Shrub_Bank.prefab", "Assets/ThirdParty/PolyHaven/Models/shrub_03/shrub_03.gltf", "shrub_03_a", 2.4f));
            built.Add(SaveMultiLodGlbPrefab($"{PrefabRoot}/Nature/Shrub_Low.prefab", "Assets/Echoverse/Art/LivingWorld/LODs/Shrub_LowLOD.glb", 0f, false));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Nature/GrassTuft.prefab", "Assets/ThirdParty/PolyHaven/Models/grass_medium_01/grass_medium_01.fbx", 1.05f, true));
            built.Add(SaveGroundedChildVariantPrefab($"{PrefabRoot}/Nature/Grass_Tall.prefab", "Assets/ThirdParty/PolyHaven/Models/grass_medium_02/grass_medium_02.gltf", "grass_medium_02_e", 1.55f));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Nature/MossPatch.prefab", "Assets/ThirdParty/PolyHaven/Models/moss_01/moss_01.gltf", 2.8f, true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Nature/NettleClump.prefab", "Assets/ThirdParty/PolyHaven/Models/nettle_plant/nettle_plant.gltf", 1.15f, true));
            // Real botanical wildflower scale (~0.35m-0.55m clumps, NEVER 3m monster plants!)
            built.Add(SaveGroundedChildVariantPrefab($"{PrefabRoot}/Nature/Flower_Gazania.prefab", "Assets/ThirdParty/PolyHaven/Models/flower_gazania/flower_gazania.gltf", "flower_gazania_g_LOD0", 0.38f));
            built.Add(SaveGroundedChildVariantPrefab($"{PrefabRoot}/Nature/Flower_Ursinia.prefab", "Assets/ThirdParty/PolyHaven/Models/flower_ursinia/flower_ursinia.gltf", "flower_ursinia_a_LOD0", 0.42f));
            built.Add(SaveGroundedChildVariantPrefab($"{PrefabRoot}/Nature/Flower_Dandelion.prefab", "Assets/ThirdParty/PolyHaven/Models/dandelion_01/dandelion_01.fbx", "dandelion_01_a_LOD1", 0.42f));
        }

        private static void BuildRockPrefabs(List<string> built)
        {
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Rocks/Boulder_01.prefab", "Assets/ThirdParty/PolyHaven/Models/boulder_01/boulder_01.fbx", 2.2f, true, addBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Rocks/Rock_07.prefab", "Assets/ThirdParty/PolyHaven/Models/rock_07/rock_07.fbx", 1.9f, true, addBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Rocks/Rock_Moss.prefab", "Assets/ThirdParty/PolyHaven/Models/rock_moss_set_01/rock_moss_set_01.fbx", 1.6f, true, addBoxCollider: true));
            built.Add(SaveGroundedChildVariantPrefab($"{PrefabRoot}/Rocks/Rock_MossB.prefab", "Assets/ThirdParty/PolyHaven/Models/rock_moss_set_02/rock_moss_set_02.gltf", "rock_moss_set_02_rock10", 1.35f, addBoxCollider: true));
            built.Add(SaveGroundedChildVariantPrefab($"{PrefabRoot}/Rocks/Rock_MossC.prefab", "Assets/ThirdParty/PolyHaven/Models/rock_moss_set_02/rock_moss_set_02.gltf", "rock_moss_set_02_rock13", 1.35f, addBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Rocks/Cliff_01.prefab", "Assets/ThirdParty/PolyHaven/Models/rock_face_01/rock_face_01.fbx", 3.6f, true, addBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Rocks/Cliff_02.prefab", "Assets/ThirdParty/PolyHaven/Models/rock_face_02/rock_face_02.fbx", 3.6f, true, addBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Rocks/Cliff_Mountain.prefab", "Assets/ThirdParty/PolyHaven/Models/namaqualand_cliff_01/namaqualand_cliff_01.fbx", 5.2f, true, addBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Rocks/Cliff_MountainSide.prefab", "Assets/ThirdParty/PolyHaven/Models/mountainside/mountainside.gltf", 2.4f, true, addBoxCollider: true));
            built.Add(SaveMultiLodGlbPrefab($"{PrefabRoot}/Rocks/Cliff_CoastalWall.prefab", "Assets/Echoverse/Art/LivingWorld/LODs/Rock_GorgeWall_A.glb", 0f, false, addBoxCollider: true));
            built.Add(SaveMultiLodGlbPrefab($"{PrefabRoot}/Rocks/Rock_GorgeWall_A.prefab", "Assets/Echoverse/Art/LivingWorld/LODs/Rock_GorgeWall_A.glb", 0f, false, addBoxCollider: true));
            built.Add(SaveMultiLodGlbPrefab($"{PrefabRoot}/Rocks/Rock_WaterfallCliff_A.prefab", "Assets/Echoverse/Art/LivingWorld/LODs/Rock_WaterfallCliff_A.glb", 0f, false, addBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Rocks/Cliff_Namaqua.prefab", "Assets/Echoverse/Art/External/Rocks/namaqualand_cliff_02/namaqualand_cliff_02.gltf", 1.85f, true, addBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Rocks/Rock_MossSet01.prefab", "Assets/Echoverse/Art/External/Rocks/rock_moss_set_01/rock_moss_set_01.gltf", 1.45f, true, addBoxCollider: true));
            built.Add(SaveMultiLodGlbPrefab($"{PrefabRoot}/Rocks/Rock_AlpineCliff_A.prefab", "Assets/Echoverse/Art/Immersive/RocksLOD/Rock_AlpineCliff_A.glb", 0f, false, addBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Rocks/Boulder_NamaquaA.prefab", "Assets/Echoverse/Art/External/Rocks/namaqualand_boulder_02/namaqualand_boulder_02.gltf", 1.35f, true, addBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Rocks/Boulder_NamaquaB.prefab", "Assets/Echoverse/Art/External/Rocks/namaqualand_boulder_03/namaqualand_boulder_03.gltf", 1.35f, true, addBoxCollider: true));

            // Dynamic Rockfall Boulder prefab with realistic PhysicsMaterial
            var rockPhys = new PhysicsMaterial("RockfallPhysics") { bounciness = 0.08f, dynamicFriction = 0.72f, staticFriction = 0.85f, bounceCombine = PhysicsMaterialCombine.Minimum };
            AssetDatabase.CreateAsset(rockPhys, $"{FixedMatRoot}/RockfallPhysics.physicMaterial");

            var rf = new GameObject("RockfallBoulder");
            InstantiateModelChild("Assets/ThirdParty/PolyHaven/Models/boulder_01/boulder_01.fbx", "Mesh", rf.transform, 1.45f, false);
            var sc = rf.AddComponent<SphereCollider>();
            sc.radius = 0.90f;
            sc.sharedMaterial = rockPhys;
            built.Add(SavePrefab(rf, $"{PrefabRoot}/Rocks/RockfallBoulder.prefab"));
        }

        private static void BuildStructurePrefabs(List<string> built)
        {
            var bricksMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/Arch_Bricks105_Mat.mat");
            var plasterMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/Arch_Plaster001_Mat.mat");
            var roofMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/Arch_RoofingTiles_Mat.mat");
            var planksMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/Arch_Planks040_Mat.mat");
            var pavingMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/Arch_PavingStones_Mat.mat");
            var rock064Mat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/Arch_Rock064_Mat.mat");
            var ironMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/Arch_Iron_Mat.mat");
            var winMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/Arch_WindowEmissive_Mat.mat");

            // Upgrade village buildings with full ambientCG PBR materials + deep Stone Foundation Plinth (never floating!)
            built.Add(SavePbrStructurePrefab($"{PrefabRoot}/Structures/House_CottageA.prefab", "Assets/ThirdParty/Quaternius/Village/House_1.glb", 2.35f, new Vector3(0.8f, 7.6f, 0.6f), new Vector3(0f, 2.2f, 2.5f), true, false));
            built.Add(SavePbrStructurePrefab($"{PrefabRoot}/Structures/House_CottageB.prefab", "Assets/ThirdParty/Quaternius/Village/House_2.glb", 2.35f, new Vector3(-0.7f, 7.4f, 0.4f), new Vector3(0f, 2.2f, 2.6f), true, true));
            // House_3.glb was a flat-topped unfinished box tower; replace House_CottageC with pitched-roof House_2/House_1 variant!
            built.Add(SavePbrStructurePrefab($"{PrefabRoot}/Structures/House_CottageC.prefab", "Assets/ThirdParty/Quaternius/Village/House_1.glb", 2.15f, new Vector3(0.7f, 7.0f, 0.5f), new Vector3(0f, 2.1f, 2.4f), false, true));
            built.Add(SavePbrStructurePrefab($"{PrefabRoot}/Structures/Building_Inn.prefab", "Assets/ThirdParty/Quaternius/Village/Inn.glb", 2.45f, new Vector3(1.1f, 8.2f, 0.8f), new Vector3(0f, 2.5f, 3.6f), true, true));
            built.Add(SavePbrStructurePrefab($"{PrefabRoot}/Structures/Building_Blacksmith.prefab", "Assets/ThirdParty/Quaternius/Village/Blacksmith.glb", 2.35f, new Vector3(-0.8f, 6.2f, 0.5f), new Vector3(0f, 2.0f, 2.8f), false, false));

            built.Add(SaveGroundedPbrVillageAsset($"{PrefabRoot}/Structures/Building_Gazebo.prefab", "Assets/ThirdParty/Quaternius/Village/Gazebo.glb", 3.65f, true));
            built.Add(SaveGroundedPbrVillageAsset($"{PrefabRoot}/Structures/Structure_Well.prefab", "Assets/ThirdParty/Quaternius/Village/Well.glb", 2.15f, true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Structures/Fence_Wood.prefab", "Assets/ThirdParty/Quaternius/Village/Fence.glb", 1.85f, true, planksMat, addBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Structures/Interactive_FenceGate.prefab", "Assets/ThirdParty/Kenney/FantasyTown/fence-gate.glb", 2.6f, true, planksMat, addBoxCollider: true));

            // Detailed Multi-Part Semi-Realistic STONE ARCH BRIDGE (replaces Kenney block bridge!)
            var stoneBridge = new GameObject("Bridge_Stone");
            // Cobble deck (14m span x 4.6m wide)
            CreateBoxPart("Deck", stoneBridge.transform, new Vector3(0f, 0.72f, 0f), new Vector3(15.2f, 0.42f, 4.8f), Vector3.zero, pavingMat);
            // Deep stone abutment piers extending -3.2m into riverbanks
            CreateBoxPart("WestPier", stoneBridge.transform, new Vector3(-6.2f, -0.95f, 0f), new Vector3(2.8f, 3.6f, 5.2f), Vector3.zero, bricksMat);
            CreateBoxPart("EastPier", stoneBridge.transform, new Vector3(6.2f, -0.95f, 0f), new Vector3(2.8f, 3.6f, 5.2f), Vector3.zero, bricksMat);
            CreateBoxPart("CenterPier", stoneBridge.transform, new Vector3(0f, -1.25f, 0f), new Vector3(1.8f, 3.8f, 5.0f), Vector3.zero, rock064Mat);
            // Beveled masonry parapets + corner pillars
            for (int side = -1; side <= 1; side += 2)
            {
                float z = side * 2.22f;
                CreateBoxPart($"Parapet_{side}", stoneBridge.transform, new Vector3(0f, 1.38f, z), new Vector3(15.2f, 0.95f, 0.45f), Vector3.zero, bricksMat);
                CreateBoxPart($"Coping_{side}", stoneBridge.transform, new Vector3(0f, 1.90f, z), new Vector3(15.4f, 0.16f, 0.56f), Vector3.zero, pavingMat);
                for (float px = -7.0f; px <= 7.1f; px += 7.0f)
                    CreateBoxPart($"Post_{side}_{px}", stoneBridge.transform, new Vector3(px, 1.55f, z), new Vector3(0.68f, 1.45f, 0.68f), Vector3.zero, bricksMat);
            }
            EnsureWalkableBridgeColliders(stoneBridge, 15.2f, 4.9f, 0.93f);
            built.Add(SavePrefab(stoneBridge, $"{PrefabRoot}/Structures/Bridge_Stone.prefab"));

            // Detailed Multi-Part Semi-Realistic TIMBER TRUSS BRIDGE (replaces Kenney block wood bridge!)
            var woodBridge = new GameObject("Bridge_Wood");
            CreateBoxPart("WestStoneAbutment", woodBridge.transform, new Vector3(-6.4f, -0.85f, 0f), new Vector3(2.4f, 3.2f, 4.6f), Vector3.zero, rock064Mat);
            CreateBoxPart("EastStoneAbutment", woodBridge.transform, new Vector3(6.4f, -0.85f, 0f), new Vector3(2.4f, 3.2f, 4.6f), Vector3.zero, rock064Mat);
            CreateBoxPart("BeamLeft", woodBridge.transform, new Vector3(0f, 0.48f, -1.7f), new Vector3(14.4f, 0.42f, 0.36f), Vector3.zero, planksMat);
            CreateBoxPart("BeamRight", woodBridge.transform, new Vector3(0f, 0.48f, 1.7f), new Vector3(14.4f, 0.42f, 0.36f), Vector3.zero, planksMat);
            // Individual rustic deck planks for close-up realism
            for (int pi = -14; pi <= 14; pi++)
                CreateBoxPart($"Plank_{pi}", woodBridge.transform, new Vector3(pi * 0.48f, 0.72f, 0f), new Vector3(0.42f, 0.14f, 4.2f), Vector3.zero, planksMat);
            // Timber posts + guard rails + diagonal knee braces
            for (int side = -1; side <= 1; side += 2)
            {
                float z = side * 1.96f;
                CreateBoxPart($"Handrail_{side}", woodBridge.transform, new Vector3(0f, 1.66f, z), new Vector3(14.4f, 0.16f, 0.22f), Vector3.zero, planksMat);
                CreateBoxPart($"MidRail_{side}", woodBridge.transform, new Vector3(0f, 1.22f, z), new Vector3(14.4f, 0.11f, 0.14f), Vector3.zero, planksMat);
                for (float px = -6.0f; px <= 6.1f; px += 3.0f)
                    CreateBoxPart($"Post_{side}_{px}", woodBridge.transform, new Vector3(px, 1.24f, z), new Vector3(0.24f, 1.25f, 0.24f), Vector3.zero, planksMat);
            }
            EnsureWalkableBridgeColliders(woodBridge, 14.4f, 4.2f, 0.79f);
            built.Add(SavePrefab(woodBridge, $"{PrefabRoot}/Structures/Bridge_Wood.prefab"));

            // Low-Profile Grounded PBR Timber Piers (deck at y=0, underwater pilings -3.4m, ZERO overhead trap)
            var pierBarkMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/Bark012_Mat.mat");
            built.Add(SaveLowProfileTimberPierPrefab($"{PrefabRoot}/Structures/Dock_Pier.prefab", "Dock_Pier", 9.6f, 3.2f, true, planksMat, pierBarkMat, ironMat));
            built.Add(SaveLowProfileTimberPierPrefab($"{PrefabRoot}/Structures/Dock_Small.prefab", "Dock_Small", 7.2f, 2.6f, false, planksMat, pierBarkMat, ironMat));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Structures/Structure_StoneRetainingWall.prefab", "Assets/Echoverse/Art/External/Architecture/modular_fort_01/modular_fort_01.gltf", 0.72f, true, addBoxCollider: true));
        }

        private static void BuildMechanicalPrefabs(List<string> built)
        {
            var planksMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/Arch_Planks040_Mat.mat");
            var bricksMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/Arch_Bricks105_Mat.mat");
            var rockMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/Arch_Rock064_Mat.mat");
            var ironMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/Arch_Iron_Mat.mat");

            // 1. Windmill (PBR materials + stone foundation)
            var wm = new GameObject("Mechanical_Windmill");
            var millModel = InstantiateModelChild("Assets/ThirdParty/Quaternius/Village/Mill.glb", "MillBody", wm.transform, 2.5f, true);
            UpgradeVillageModelMaterials(millModel);
            var rotor = millModel.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.Contains("Blades"));
            if (rotor != null) rotor.name = "MillRotor";
            CreateBoxPart("StoneFoundation", wm.transform, new Vector3(0f, -0.55f, 0f), new Vector3(6.4f, 1.4f, 6.4f), Vector3.zero, bricksMat);
            var wmCol = wm.AddComponent<BoxCollider>();
            wmCol.center = new Vector3(0f, 5.5f, 0f);
            wmCol.size = new Vector3(7.0f, 11.0f, 6.2f);
            built.Add(SavePrefab(wm, $"{PrefabRoot}/Mechanical/Mechanical_Windmill.prefab"));

            // 2. Watermill (PBR Sawmill + detailed timber waterwheel with radial paddles)
            var wat = new GameObject("Mechanical_Watermill");
            var sawBody = InstantiateModelChild("Assets/ThirdParty/Quaternius/Village/Sawmill.glb", "SawmillBody", wat.transform, 2.35f, true);
            UpgradeVillageModelMaterials(sawBody);
            CreateBoxPart("MillStonePlinth", wat.transform, new Vector3(0f, -0.6f, 0f), new Vector3(8.8f, 1.5f, 7.2f), Vector3.zero, bricksMat);
            var wheelPivot = new GameObject("WaterWheelRotor");
            wheelPivot.transform.SetParent(wat.transform, false);
            wheelPivot.transform.localPosition = new Vector3(5.15f, 1.85f, 0.2f);
            // Build detailed timber & iron spoked overshot waterwheel (replaces tiny low-poly toy wheel!)
            CreateCylinderPart("WheelAxle", wheelPivot.transform, Vector3.zero, new Vector3(0.42f, 1.5f, 0.42f), new Vector3(0, 0, 90), ironMat);
            for (int s = 0; s < 8; s++)
            {
                float ang = s * 45f;
                Vector3 rot = new Vector3(ang, 0f, 0f);
                var spokeHolder = new GameObject($"SpokeGroup_{s}");
                spokeHolder.transform.SetParent(wheelPivot.transform, false);
                spokeHolder.transform.localEulerAngles = rot;
                CreateBoxPart("SpokeL", spokeHolder.transform, new Vector3(-0.62f, 0f, 0f), new Vector3(0.14f, 3.8f, 0.18f), Vector3.zero, planksMat);
                CreateBoxPart("SpokeR", spokeHolder.transform, new Vector3(0.62f, 0f, 0f), new Vector3(0.14f, 3.8f, 0.18f), Vector3.zero, planksMat);
                CreateBoxPart("Paddle", spokeHolder.transform, new Vector3(0f, 1.92f, 0f), new Vector3(1.36f, 0.34f, 0.12f), new Vector3(24f, 0f, 0f), planksMat);
            }
            var watCol = wat.AddComponent<BoxCollider>();
            watCol.center = new Vector3(0f, 3.3f, 0f);
            watCol.size = new Vector3(9.8f, 6.6f, 7.6f);
            built.Add(SavePrefab(wat, $"{PrefabRoot}/Mechanical/Mechanical_Watermill.prefab"));

            // 3. Bell Tower (PBR materials + stone plinth)
            var bt = new GameObject("Mechanical_BellTower");
            var btBody = InstantiateModelChild("Assets/ThirdParty/Quaternius/Village/Bell_Tower.glb", "TowerBody", bt.transform, 2.25f, true);
            UpgradeVillageModelMaterials(btBody);
            CreateBoxPart("TowerFoundation", bt.transform, new Vector3(0f, -0.55f, 0f), new Vector3(4.1f, 1.4f, 4.1f), Vector3.zero, bricksMat);
            var bellPivot = new GameObject("BellPivot");
            bellPivot.transform.SetParent(bt.transform, false);
            bellPivot.transform.localPosition = new Vector3(0f, 8.15f, 0f);
            var bellModel = InstantiateModelChild("Assets/ThirdParty/Quaternius/Village/Bell.glb", "BellMesh", bellPivot.transform, 1.95f, false);
            bellModel.transform.localPosition = new Vector3(0f, -1.2f, 0f);
            var btCol = bt.AddComponent<BoxCollider>();
            btCol.center = new Vector3(0f, 5.2f, 0f);
            btCol.size = new Vector3(4.2f, 10.4f, 4.6f);
            built.Add(SavePrefab(bt, $"{PrefabRoot}/Mechanical/Mechanical_BellTower.prefab"));

            // 4. Detailed STONE MASONRY SLUICE DAM & WATER GATE (Replaces 4 primitive cubes!)
            var gate = new GameObject("Mechanical_WaterGate");
            CreateBoxPart("LeftMasonryPier", gate.transform, new Vector3(-3.0f, 0.6f, 0f), new Vector3(1.8f, 5.2f, 2.6f), Vector3.zero, bricksMat);
            CreateBoxPart("RightMasonryPier", gate.transform, new Vector3(3.0f, 0.6f, 0f), new Vector3(1.8f, 5.2f, 2.6f), Vector3.zero, bricksMat);
            CreateBoxPart("LeftWingWall", gate.transform, new Vector3(-5.2f, 0.2f, 0.4f), new Vector3(3.2f, 4.4f, 1.6f), new Vector3(0, -14f, 0), rockMat);
            CreateBoxPart("RightWingWall", gate.transform, new Vector3(5.2f, 0.2f, 0.4f), new Vector3(3.2f, 4.4f, 1.6f), new Vector3(0, 14f, 0), rockMat);
            CreateBoxPart("SillThreshold", gate.transform, new Vector3(0f, -0.7f, 0f), new Vector3(5.0f, 1.2f, 2.4f), Vector3.zero, bricksMat);
            CreateBoxPart("OverheadTimberBeam", gate.transform, new Vector3(0f, 3.65f, 0f), new Vector3(7.4f, 0.55f, 1.3f), Vector3.zero, planksMat);
            CreateBoxPart("WinchBox", gate.transform, new Vector3(0f, 4.05f, 0f), new Vector3(1.4f, 0.55f, 0.9f), Vector3.zero, ironMat);
            // Movable Sluice GateLeaf with horizontal beams & iron hoist rods
            var leaf = new GameObject("GateLeaf");
            leaf.transform.SetParent(gate.transform, false);
            leaf.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            CreateBoxPart("TimberPanel", leaf.transform, Vector3.zero, new Vector3(4.3f, 2.6f, 0.34f), Vector3.zero, planksMat);
            CreateBoxPart("IronStrapTop", leaf.transform, new Vector3(0f, 0.95f, 0f), new Vector3(4.38f, 0.16f, 0.42f), Vector3.zero, ironMat);
            CreateBoxPart("IronStrapMid", leaf.transform, new Vector3(0f, 0f, 0f), new Vector3(4.38f, 0.16f, 0.42f), Vector3.zero, ironMat);
            CreateBoxPart("IronStrapBot", leaf.transform, new Vector3(0f, -0.95f, 0f), new Vector3(4.38f, 0.16f, 0.42f), Vector3.zero, ironMat);
            CreateBoxPart("HoistRodL", leaf.transform, new Vector3(-1.35f, 2.0f, 0f), new Vector3(0.12f, 2.4f, 0.12f), Vector3.zero, ironMat);
            CreateBoxPart("HoistRodR", leaf.transform, new Vector3(1.35f, 2.0f, 0f), new Vector3(0.12f, 2.4f, 0.12f), Vector3.zero, ironMat);
            var gateCol = gate.AddComponent<BoxCollider>();
            gateCol.center = new Vector3(0f, 1.8f, 0f);
            gateCol.size = new Vector3(7.6f, 4.4f, 2.6f);
            built.Add(SavePrefab(gate, $"{PrefabRoot}/Mechanical/Mechanical_WaterGate.prefab"));
        }

        private static void BuildWildlifePrefabs(List<string> built, Dictionary<string, RuntimeAnimatorController> controllers)
        {
            var furBump = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/AmbientCG/Ground037/Ground037_1K-JPG_NormalGL.jpg");

            built.Add(SaveAnimatedWildlifePrefab($"{PrefabRoot}/Wildlife/Wildlife_Deer.prefab", "Assets/ThirdParty/Quaternius/Animals/Deer.glb", 0.46f, true, controllers["Deer"], furBump));
            built.Add(SaveAnimatedWildlifePrefab($"{PrefabRoot}/Wildlife/Wildlife_Stag.prefab", "Assets/ThirdParty/Quaternius/Animals/Stag.glb", 0.44f, true, controllers["Stag"], furBump));
            built.Add(SaveAnimatedWildlifePrefab($"{PrefabRoot}/Wildlife/Wildlife_Fox.prefab", "Assets/ThirdParty/Quaternius/Animals/Fox.glb", 0.30f, true, controllers["Fox"], furBump));
            built.Add(SaveAnimatedWildlifePrefab($"{PrefabRoot}/Wildlife/Wildlife_Wolf.prefab", "Assets/ThirdParty/Quaternius/Animals/Wolf.glb", 0.36f, true, controllers["Wolf"], furBump));
            built.Add(SaveAnimatedWildlifePrefab($"{PrefabRoot}/Wildlife/Wildlife_FishA.prefab", "Assets/ThirdParty/Quaternius/Animals/Fish1.glb", 0.11f, false, controllers["Fish1"], null));
            built.Add(SaveAnimatedWildlifePrefab($"{PrefabRoot}/Wildlife/Wildlife_FishB.prefab", "Assets/ThirdParty/Quaternius/Animals/Fish2.glb", 0.09f, false, controllers["Fish2"], null));
            built.Add(SaveAnimatedWildlifePrefab($"{PrefabRoot}/Wildlife/Wildlife_Stork.prefab", "Assets/ThirdParty/ThreeJS/Stork.glb", 0.0115f, false, controllers["Stork"], null));
            built.Add(SaveAnimatedWildlifePrefab($"{PrefabRoot}/Wildlife/Wildlife_Parrot.prefab", "Assets/ThirdParty/ThreeJS/Parrot.glb", 0.0095f, false, controllers["Parrot"], null));
            built.Add(SaveAnimatedWildlifePrefab($"{PrefabRoot}/Wildlife/Wildlife_Bee.prefab", "Assets/ThirdParty/Quaternius/Animals/Bee.glb", 0.065f, false, controllers["Bee"], null));
        }

        private static void BuildPropPrefabs(List<string> built)
        {
            var barkMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/Bark012_Mat.mat");
            var emberMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/Campfire_Embers_Mat.mat");
            var ironMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/Arch_Iron_Mat.mat");

            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Props/Prop_Tent.prefab", "Assets/ThirdParty/Quaternius/Survival/Tent.glb", 0.18f, true, addBoxCollider: true));

            // Upgraded Detailed Campfire Pit (Poly Haven stones + charred radial logs + glowing ash/ember bed + PointLight)
            var pit = new GameObject("Prop_CampfirePit");
            InstantiateModelChild("Assets/ThirdParty/PolyHaven/Models/stone_fire_pit/stone_fire_pit.fbx", "Stones", pit.transform, 1.45f, true);
            CreateCylinderPart("EmberAshBed", pit.transform, new Vector3(0f, 0.14f, 0f), new Vector3(1.05f, 0.08f, 1.05f), Vector3.zero, emberMat);
            for (int i = 0; i < 5; i++)
            {
                float ang = i * 72f;
                CreateCylinderPart($"FireLog_{i}", pit.transform,
                    new Vector3(Mathf.Cos(ang * Mathf.Deg2Rad) * 0.22f, 0.24f, Mathf.Sin(ang * Mathf.Deg2Rad) * 0.22f),
                    new Vector3(0.14f, 0.42f, 0.14f),
                    new Vector3(62f, ang, 0f), barkMat);
            }
            var fireLightObj = new GameObject("FireLight");
            fireLightObj.transform.SetParent(pit.transform, false);
            fireLightObj.transform.localPosition = new Vector3(0f, 1.05f, 0f);
            var fl = fireLightObj.AddComponent<Light>();
            fl.type = LightType.Point;
            fl.color = new Color(1.0f, 0.56f, 0.18f);
            fl.range = 18f;
            fl.intensity = 5.2f;
            fl.shadows = LightShadows.Soft;
            var pitCol = pit.AddComponent<SphereCollider>();
            pitCol.center = new Vector3(0f, 0.45f, 0f);
            pitCol.radius = 1.05f;
            built.Add(SavePrefab(pit, $"{PrefabRoot}/Props/Prop_CampfirePit.prefab"));

            // Poly Haven Street Lamp Post (Replaces thin plain Kenney poles!)
            var lantern = new GameObject("Prop_LanternPost");
            InstantiateModelChild("Assets/ThirdParty/PolyHaven/Models/street_lamp_01/street_lamp_01.gltf", "LampMesh", lantern.transform, 1.0f, true);
            var llObj = new GameObject("LanternLight");
            llObj.transform.SetParent(lantern.transform, false);
            llObj.transform.localPosition = new Vector3(0f, 3.35f, 0f);
            var ll = llObj.AddComponent<Light>();
            ll.type = LightType.Point;
            ll.color = new Color(1.0f, 0.72f, 0.34f);
            ll.range = 16f;
            ll.intensity = 3.8f;
            var lcc = lantern.AddComponent<CapsuleCollider>();
            lcc.height = 3.8f;
            lcc.radius = 0.28f;
            lcc.center = new Vector3(0f, 1.9f, 0f);
            built.Add(SavePrefab(lantern, $"{PrefabRoot}/Props/Prop_LanternPost.prefab"));

            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Props/Prop_WoodenLantern.prefab", "Assets/ThirdParty/PolyHaven/Models/wooden_lantern_01/wooden_lantern_01.fbx", 1.25f, true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Props/Prop_BrassLantern.prefab", "Assets/ThirdParty/PolyHaven/Models/Lantern_01/Lantern_01.gltf", 2.1f, true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Props/Prop_Barrel.prefab", "Assets/ThirdParty/PolyHaven/Models/barrel_03/barrel_03.gltf", 1.10f, true, addBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Props/Prop_Crate.prefab", "Assets/Echoverse/Art/External/Props/wooden_crate_01/wooden_crate_01.gltf", 1.15f, true, addBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Props/Prop_Bucket.prefab", "Assets/ThirdParty/PolyHaven/Models/wooden_bucket_01/wooden_bucket_01.fbx", 1.2f, true, addBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Props/Prop_Bench.prefab", "Assets/ThirdParty/PolyHaven/Models/painted_wooden_bench/painted_wooden_bench.fbx", 1.15f, true, addBoxCollider: true));

            // Authentic rustic weathered timber trestle table & twin benches (replaces modern painted blue picnic table!)
            var tablePlanksMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/Arch_Planks040_Mat.mat");
            var tableIronMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/Arch_Iron_Mat.mat") ?? tablePlanksMat;
            var tableRoot = new GameObject("Prop_PicnicTable");
            CreateBoxPart("TableTop", tableRoot.transform, new Vector3(0f, 0.78f, 0f), new Vector3(2.15f, 0.10f, 0.96f), Vector3.zero, tablePlanksMat);
            CreateBoxPart("LegWest", tableRoot.transform, new Vector3(-0.75f, 0.39f, 0f), new Vector3(0.14f, 0.78f, 0.74f), Vector3.zero, tablePlanksMat);
            CreateBoxPart("LegEast", tableRoot.transform, new Vector3(0.75f, 0.39f, 0f), new Vector3(0.14f, 0.78f, 0.74f), Vector3.zero, tablePlanksMat);
            CreateBoxPart("CrossBeam", tableRoot.transform, new Vector3(0f, 0.24f, 0f), new Vector3(1.55f, 0.10f, 0.12f), Vector3.zero, tablePlanksMat);
            CreateBoxPart("BenchNorth", tableRoot.transform, new Vector3(0f, 0.44f, 0.78f), new Vector3(2.05f, 0.08f, 0.34f), Vector3.zero, tablePlanksMat);
            CreateBoxPart("BenchSouth", tableRoot.transform, new Vector3(0f, 0.44f, -0.78f), new Vector3(2.05f, 0.08f, 0.34f), Vector3.zero, tablePlanksMat);
            CreateBoxPart("BenchSupportN", tableRoot.transform, new Vector3(-0.68f, 0.22f, 0.78f), new Vector3(0.10f, 0.44f, 0.26f), Vector3.zero, tablePlanksMat);
            CreateBoxPart("BenchSupportN2", tableRoot.transform, new Vector3(0.68f, 0.22f, 0.78f), new Vector3(0.10f, 0.44f, 0.26f), Vector3.zero, tablePlanksMat);
            CreateBoxPart("BenchSupportS", tableRoot.transform, new Vector3(-0.68f, 0.22f, -0.78f), new Vector3(0.10f, 0.44f, 0.26f), Vector3.zero, tablePlanksMat);
            CreateBoxPart("BenchSupportS2", tableRoot.transform, new Vector3(0.68f, 0.22f, -0.78f), new Vector3(0.10f, 0.44f, 0.26f), Vector3.zero, tablePlanksMat);
            CreateBoxPart("IronStrapL", tableRoot.transform, new Vector3(-0.75f, 0.78f, 0f), new Vector3(0.16f, 0.12f, 0.98f), Vector3.zero, tableIronMat);
            CreateBoxPart("IronStrapR", tableRoot.transform, new Vector3(0.75f, 0.78f, 0f), new Vector3(0.16f, 0.12f, 0.98f), Vector3.zero, tableIronMat);
            var tCol = tableRoot.AddComponent<BoxCollider>();
            tCol.center = new Vector3(0f, 0.42f, 0f);
            tCol.size = new Vector3(2.2f, 0.84f, 1.9f);
            built.Add(SavePrefab(tableRoot, $"{PrefabRoot}/Props/Prop_PicnicTable.prefab"));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Props/Prop_Axe.prefab", "Assets/ThirdParty/PolyHaven/Models/wooden_axe/wooden_axe.gltf", 1.2f, true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Props/Prop_Ladder.prefab", "Assets/ThirdParty/PolyHaven/Models/wooden_ladder/wooden_ladder.gltf", 1.15f, true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Props/Prop_Cart.prefab", "Assets/ThirdParty/Quaternius/Village/Cart.glb", 1.85f, true, addBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Props/Prop_Flag.prefab", "Assets/ThirdParty/Kenney/Pirate/flag-high.glb", 1.7f, true, addBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Props/Prop_BannerRed.prefab", "Assets/ThirdParty/Kenney/FantasyTown/banner-red.glb", 2.0f, true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Props/Prop_BannerGreen.prefab", "Assets/ThirdParty/Kenney/FantasyTown/banner-green.glb", 2.0f, true));

            var planksMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/Arch_Planks040_Mat.mat");
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Props/Prop_Boat.prefab", "Assets/Echoverse/Art/External/Architecture/ship_pinnace/ship_pinnace.gltf", 0.24f, true, addBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Props/Prop_Rowboat.prefab", "Assets/ThirdParty/Kenney/Nature/canoe.glb", 2.8f, true, planksMat, addBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Props/Prop_Canoe.prefab", "Assets/ThirdParty/Kenney/Nature/canoe.glb", 3.4f, true, addBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Props/Prop_Raft.prefab", "Assets/ThirdParty/Quaternius/Survival/Raft.glb", 0.16f, true, addBoxCollider: true));
        }

        private static void BuildExplorationActorPrefabs(List<string> built)
        {
            var urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            // 1. Hiker Explorer Locomotion Controller (EchoverseHiker.glb — 28.5k tris realistic scan, 10 distinct clips)
            string hikerPath = "Assets/Echoverse/Art/Professional/Characters/EchoverseHiker.glb";
            var sClips = AssetDatabase.LoadAllAssetsAtPath(hikerPath).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToList();
            var cIdle = CloneLoopingClip(FindClip(sClips, "Idle") ?? sClips.FirstOrDefault(), $"{AnimRoot}/Ranger_Idle.anim");
            RelaxIdleArmPose(cIdle, hikerPath);
            var cWalk = CloneLoopingClip(FindClip(sClips, "Walk") ?? cIdle, $"{AnimRoot}/Ranger_Walk.anim");
            var cRun = CloneLoopingClip(FindClip(sClips, "Run") ?? cWalk, $"{AnimRoot}/Ranger_Run.anim");
            var cCIdle = CloneLoopingClip(FindClip(sClips, "Crouch_Idle") ?? cIdle, $"{AnimRoot}/Ranger_CrouchIdle.anim");
            var cCWalk = CloneLoopingClip(FindClip(sClips, "Crouch_Walk") ?? cCIdle, $"{AnimRoot}/Ranger_CrouchWalk.anim");
            var cJump = CloneLoopingClip(FindClip(sClips, "Jump") ?? cRun, $"{AnimRoot}/Ranger_Jump.anim");
            var cMIdle = CloneLoopingClip(FindClip(sClips, "Mount_Idle") ?? cIdle, $"{AnimRoot}/Ranger_MountIdle.anim");
            var cMRide = CloneLoopingClip(FindClip(sClips, "Mount_Ride") ?? cMIdle, $"{AnimRoot}/Ranger_MountRide.anim");
            var cBIdle = CloneLoopingClip(FindClip(sClips, "Boat_Sit_Idle") ?? cIdle, $"{AnimRoot}/Ranger_BoatSitIdle.anim");
            var cBRow = CloneLoopingClip(FindClip(sClips, "Boat_Row") ?? cBIdle, $"{AnimRoot}/Ranger_BoatRow.anim");

            var rCtrl = CreateOrResetController($"{AnimRoot}/RangerLocomotion.controller");
            rCtrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            rCtrl.AddParameter("Mounted", AnimatorControllerParameterType.Bool);
            rCtrl.AddParameter("Boating", AnimatorControllerParameterType.Bool);
            rCtrl.AddParameter("Crouching", AnimatorControllerParameterType.Bool);
            rCtrl.AddParameter("RowSpeed", AnimatorControllerParameterType.Float);
            rCtrl.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
            var rSm = rCtrl.layers[0].stateMachine;
            var rsIdle = rSm.AddState("Idle"); rsIdle.motion = cIdle;
            var rsWalk = rSm.AddState("Walk"); rsWalk.motion = cWalk;
            var rsRun = rSm.AddState("Run"); rsRun.motion = cRun;
            var rsCIdle = rSm.AddState("Crouch_Idle"); rsCIdle.motion = cCIdle;
            var rsCWalk = rSm.AddState("Crouch_Walk"); rsCWalk.motion = cCWalk;
            var rsJump = rSm.AddState("Jump"); rsJump.motion = cJump;
            var rsMIdle = rSm.AddState("Mount_Idle"); rsMIdle.motion = cMIdle;
            var rsMRide = rSm.AddState("Mount_Ride"); rsMRide.motion = cMRide;
            var rsBIdle = rSm.AddState("Boat_Sit_Idle"); rsBIdle.motion = cBIdle;
            var rsBRow = rSm.AddState("Boat_Row"); rsBRow.motion = cBRow;
            rSm.defaultState = rsIdle;

            var tIW = rsIdle.AddTransition(rsWalk); tIW.hasExitTime = false; tIW.duration = 0.14f; tIW.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed"); tIW.AddCondition(AnimatorConditionMode.IfNot, 0f, "Mounted"); tIW.AddCondition(AnimatorConditionMode.IfNot, 0f, "Boating"); tIW.AddCondition(AnimatorConditionMode.IfNot, 0f, "Crouching");
            var tWI = rsWalk.AddTransition(rsIdle); tWI.hasExitTime = false; tWI.duration = 0.16f; tWI.AddCondition(AnimatorConditionMode.Less, 0.08f, "Speed");
            var tWR = rsWalk.AddTransition(rsRun); tWR.hasExitTime = false; tWR.duration = 0.14f; tWR.AddCondition(AnimatorConditionMode.Greater, 0.72f, "Speed");
            var tRW = rsRun.AddTransition(rsWalk); tRW.hasExitTime = false; tRW.duration = 0.16f; tRW.AddCondition(AnimatorConditionMode.Less, 0.68f, "Speed");

            // Crouch transitions
            var tCI = rSm.AddAnyStateTransition(rsCIdle); tCI.hasExitTime = false; tCI.duration = 0.15f; tCI.canTransitionToSelf = false; tCI.AddCondition(AnimatorConditionMode.If, 0f, "Crouching"); tCI.AddCondition(AnimatorConditionMode.IfNot, 0f, "Mounted"); tCI.AddCondition(AnimatorConditionMode.IfNot, 0f, "Boating"); tCI.AddCondition(AnimatorConditionMode.Less, 0.08f, "Speed");
            var tCW = rSm.AddAnyStateTransition(rsCWalk); tCW.hasExitTime = false; tCW.duration = 0.15f; tCW.canTransitionToSelf = false; tCW.AddCondition(AnimatorConditionMode.If, 0f, "Crouching"); tCW.AddCondition(AnimatorConditionMode.IfNot, 0f, "Mounted"); tCW.AddCondition(AnimatorConditionMode.IfNot, 0f, "Boating"); tCW.AddCondition(AnimatorConditionMode.Greater, 0.07f, "Speed");
            var tUnc = rsCIdle.AddTransition(rsIdle); tUnc.hasExitTime = false; tUnc.duration = 0.15f; tUnc.AddCondition(AnimatorConditionMode.IfNot, 0f, "Crouching");
            var tUncW = rsCWalk.AddTransition(rsWalk); tUncW.hasExitTime = false; tUncW.duration = 0.15f; tUncW.AddCondition(AnimatorConditionMode.IfNot, 0f, "Crouching");

            // Jump transitions
            var tJmp = rSm.AddAnyStateTransition(rsJump); tJmp.hasExitTime = false; tJmp.duration = 0.10f; tJmp.canTransitionToSelf = false; tJmp.AddCondition(AnimatorConditionMode.IfNot, 0f, "Grounded"); tJmp.AddCondition(AnimatorConditionMode.IfNot, 0f, "Mounted"); tJmp.AddCondition(AnimatorConditionMode.IfNot, 0f, "Boating");
            var tLand = rsJump.AddTransition(rsIdle); tLand.hasExitTime = false; tLand.duration = 0.12f; tLand.AddCondition(AnimatorConditionMode.If, 0f, "Grounded");

            // Mounted horse transitions
            var tMI = rSm.AddAnyStateTransition(rsMIdle); tMI.hasExitTime = false; tMI.duration = 0.15f; tMI.canTransitionToSelf = false; tMI.AddCondition(AnimatorConditionMode.If, 0f, "Mounted"); tMI.AddCondition(AnimatorConditionMode.Less, 0.25f, "Speed");
            var tMR = rSm.AddAnyStateTransition(rsMRide); tMR.hasExitTime = false; tMR.duration = 0.15f; tMR.canTransitionToSelf = false; tMR.AddCondition(AnimatorConditionMode.If, 0f, "Mounted"); tMR.AddCondition(AnimatorConditionMode.Greater, 0.24f, "Speed");
            var tUnm = rsMIdle.AddTransition(rsIdle); tUnm.hasExitTime = false; tUnm.duration = 0.16f; tUnm.AddCondition(AnimatorConditionMode.IfNot, 0f, "Mounted");
            var tUnmR = rsMRide.AddTransition(rsIdle); tUnmR.hasExitTime = false; tUnmR.duration = 0.16f; tUnmR.AddCondition(AnimatorConditionMode.IfNot, 0f, "Mounted");

            // Seated Rowboat transitions (completely distinct from Mounted horseback!)
            var tBI = rSm.AddAnyStateTransition(rsBIdle); tBI.hasExitTime = false; tBI.duration = 0.15f; tBI.canTransitionToSelf = false; tBI.AddCondition(AnimatorConditionMode.If, 0f, "Boating"); tBI.AddCondition(AnimatorConditionMode.Less, 0.14f, "RowSpeed");
            var tBR = rSm.AddAnyStateTransition(rsBRow); tBR.hasExitTime = false; tBR.duration = 0.15f; tBR.canTransitionToSelf = false; tBR.AddCondition(AnimatorConditionMode.If, 0f, "Boating"); tBR.AddCondition(AnimatorConditionMode.Greater, 0.12f, "RowSpeed");
            var tUnb = rsBIdle.AddTransition(rsIdle); tUnb.hasExitTime = false; tUnb.duration = 0.16f; tUnb.AddCondition(AnimatorConditionMode.IfNot, 0f, "Boating");
            var tUnbR = rsBRow.AddTransition(rsIdle); tUnbR.hasExitTime = false; tUnbR.duration = 0.16f; tUnbR.AddCondition(AnimatorConditionMode.IfNot, 0f, "Boating");
            EditorUtility.SetDirty(rCtrl);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            var rCtrlAsset = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>($"{AnimRoot}/RangerLocomotion.controller");

            var wetPbrShader = Shader.Find("Echoverse/RealisticSurfacePBR") ?? urpLit;

            // 2K Realistic Hiker PBR material (with live rain wetness & snow frost!)
            var hikerMat = CreatePbrCharacterMaterial($"{FixedMatRoot}/Mat_Hiker_Outfit.mat", wetPbrShader,
                "Assets/Echoverse/Art/Professional/Characters/Textures/T_Hiker_BaseColor.png",
                "Assets/Echoverse/Art/Professional/Characters/Textures/T_Hiker_Normal.png", 0.34f, Color.white,
                "Assets/Echoverse/Art/Professional/Characters/Textures/T_Hiker_Roughness.png",
                "Assets/Echoverse/Art/Professional/Characters/Textures/T_Hiker_AO.png");

            // 2. Player_Explorer.prefab
            var playerRoot = new GameObject("Player_Explorer");
            var rangerChild = InstantiateModelChild(hikerPath, "RangerVisual", playerRoot.transform, 1.0f, false, hikerMat);
            if (PrefabUtility.IsPartOfPrefabInstance(rangerChild))
                PrefabUtility.UnpackPrefabInstance(rangerChild, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            rangerChild.transform.localPosition = new Vector3(-0.0034f, 0f, -0.0433f);
            var rAnim = rangerChild.GetComponentInChildren<Animator>(true);
            if (rAnim == null) rAnim = rangerChild.AddComponent<Animator>();
            rAnim.runtimeAnimatorController = rCtrlAsset ?? rCtrl;
            rAnim.applyRootMotion = false;
            rAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            EditorUtility.SetDirty(rAnim);

            var eyeAnchor = new GameObject("FirstPersonEyeAnchor");
            eyeAnchor.transform.SetParent(playerRoot.transform, false);
            eyeAnchor.transform.localPosition = new Vector3(0f, 1.62f, 0.08f);
            var lookTarget = new GameObject("ThirdPersonLookTarget");
            lookTarget.transform.SetParent(playerRoot.transform, false);
            lookTarget.transform.localPosition = new Vector3(0f, 1.48f, 0f);

            var pCc = playerRoot.AddComponent<CharacterController>();
            pCc.height = 1.78f;
            pCc.radius = 0.34f;
            pCc.skinWidth = 0.02f;
            pCc.center = new Vector3(0f, 0.91f, 0f);
            pCc.slopeLimit = 45f;
            pCc.stepOffset = 0.45f;

            var pAudio = playerRoot.AddComponent<AudioSource>();
            pAudio.playOnAwake = false; pAudio.spatialBlend = 0.2f; pAudio.volume = 0.65f;

            var pCtrl = playerRoot.AddComponent<PlayerCharacterController>();
            pCtrl.visualRoot = rangerChild.transform;
            pCtrl.firstPersonEyeAnchor = eyeAnchor.transform;
            pCtrl.thirdPersonLookTarget = lookTarget.transform;
            pCtrl.animator = rAnim;
            pCtrl.footstepAudioSource = pAudio;
            pCtrl.clipStepGrass = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Echoverse/Art/Immersive/Audio/RealSFX/SFX_Step_Grass_Real.wav")
                ?? AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Echoverse/Art/Immersive/Audio/SFX_Step_Grass.wav");
            pCtrl.clipStepDirt = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Echoverse/Art/Immersive/Audio/RealSFX/SFX_Step_Gravel_Real.wav")
                ?? AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Echoverse/Art/Immersive/Audio/SFX_Step_Dirt.wav");
            pCtrl.clipStepWood = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Echoverse/Art/Immersive/Audio/SFX_Step_Wood.wav");
            pCtrl.clipStepSnow = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Echoverse/Art/Immersive/Audio/SFX_Step_Snow.wav");
            pCtrl.clipStepWater = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Echoverse/Art/Immersive/Audio/RealSFX/SFX_Splash_Water_Real.wav")
                ?? AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Echoverse/Art/Immersive/Audio/SFX_Step_Water.wav");

            var pInt = playerRoot.AddComponent<PlayerInteractionSystem>();
            pInt.player = pCtrl;
            built.Add(SavePrefab(playerRoot, $"{PrefabRoot}/Characters/Player_Explorer.prefab"));

            // 3. Horse Locomotion Controller (EchoverseHorse_Pro — smoothed 20.4k tri chestnut bay + mane/hoof 2K maps)
            string horseGlb = "Assets/Echoverse/Art/Professional/Characters/EchoverseHorse_Pro.glb";
            var hClips = AssetDatabase.LoadAllAssetsAtPath(horseGlb).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToList();
            var hIdle = CloneLoopingClip(FindClip(hClips, "Idle"), $"{AnimRoot}/Horse_Idle.anim");
            var hWalk = CloneLoopingClip(FindClip(hClips, "Walk") ?? hIdle, $"{AnimRoot}/Horse_Walk.anim");
            var hTrot = CloneLoopingClip(FindClip(hClips, "Trot") ?? hWalk, $"{AnimRoot}/Horse_Trot.anim");
            var hRun = CloneLoopingClip(FindClip(hClips, "Run") ?? hTrot, $"{AnimRoot}/Horse_Run.anim");
            var hRear = CloneLoopingClip(FindClip(hClips, "Rear") ?? hIdle, $"{AnimRoot}/Horse_Rear.anim");

            var hCtrl = CreateOrResetController($"{AnimRoot}/HorseLocomotion.controller");
            hCtrl.AddParameter("Gait", AnimatorControllerParameterType.Int);
            hCtrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            hCtrl.AddParameter("Rear", AnimatorControllerParameterType.Trigger);
            var hSm = hCtrl.layers[0].stateMachine;
            var hsIdle = hSm.AddState("Idle"); hsIdle.motion = hIdle;
            var hsWalk = hSm.AddState("Walk"); hsWalk.motion = hWalk;
            var hsTrot = hSm.AddState("Trot"); hsTrot.motion = hTrot;
            var hsRun = hSm.AddState("Run"); hsRun.motion = hRun;
            var hsRear = hSm.AddState("Rear"); hsRear.motion = hRear;
            hSm.defaultState = hsIdle;

            void AddGaitTr(AnimatorState s, int gVal)
            {
                var tr = hSm.AddAnyStateTransition(s);
                tr.hasExitTime = false; tr.duration = 0.18f; tr.canTransitionToSelf = false;
                tr.AddCondition(AnimatorConditionMode.Equals, gVal, "Gait");
            }
            AddGaitTr(hsIdle, 0);
            AddGaitTr(hsWalk, 1);
            AddGaitTr(hsTrot, 2);
            AddGaitTr(hsRun, 3);
            var trGal = hSm.AddAnyStateTransition(hsRun);
            trGal.hasExitTime = false; trGal.duration = 0.16f; trGal.canTransitionToSelf = false;
            trGal.AddCondition(AnimatorConditionMode.Equals, 4, "Gait");
            var trRear = hSm.AddAnyStateTransition(hsRear);
            trRear.hasExitTime = false; trRear.duration = 0.10f;
            trRear.AddCondition(AnimatorConditionMode.If, 0f, "Rear");
            var trRearExit = hsRear.AddTransition(hsIdle);
            trRearExit.hasExitTime = true; trRearExit.exitTime = 0.85f; trRearExit.duration = 0.2f;
            EditorUtility.SetDirty(hCtrl);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 4. Horse_Rideable.prefab (Smoothed Bay Horse + Baked 2K Coat/Mane/Hoof + Saddle + Bridle/Bit/Reins + Front & Hind Hoof IK)
            var horseCoatMat = CreatePbrCharacterMaterial($"{FixedMatRoot}/Mat_HorseCoat.mat", wetPbrShader,
                "Assets/Echoverse/Art/Professional/Characters/Textures/T_Horse_BaseColor.png",
                "Assets/Echoverse/Art/Professional/Characters/Textures/T_Horse_Normal.png", 0.36f, Color.white,
                "Assets/Echoverse/Art/Professional/Characters/Textures/T_Horse_Roughness.png");
            var saddleMat = CreatePbrCharacterMaterial($"{FixedMatRoot}/Mat_HorseSaddle.mat", wetPbrShader,
                "Assets/ThirdParty/AmbientCG/Wood049/Wood049_1K-JPG_Color.jpg",
                "Assets/ThirdParty/AmbientCG/Wood049/Wood049_1K-JPG_NormalGL.jpg", 0.32f, new Color(0.46f, 0.24f, 0.13f),
                "Assets/ThirdParty/AmbientCG/Wood049/Wood049_1K-JPG_Roughness.jpg");
            var ironMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/Arch_Iron_Mat.mat") ?? saddleMat;

            var horseRoot = new GameObject("Horse_Rideable");
            var horseVis = InstantiateModelChild(horseGlb, "HorseModel", horseRoot.transform, 1.0f, false, horseCoatMat);
            if (PrefabUtility.IsPartOfPrefabInstance(horseVis))
                PrefabUtility.UnpackPrefabInstance(horseVis, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            horseVis.transform.localPosition = new Vector3(0f, 0.005f, 0.048f);
            var hAnim = horseVis.GetComponentInChildren<Animator>(true);
            if (hAnim == null) hAnim = horseVis.AddComponent<Animator>();
            var hCtrlAsset = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>($"{AnimRoot}/HorseLocomotion.controller");
            hAnim.runtimeAnimatorController = hCtrlAsset ?? hCtrl;
            hAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            EditorUtility.SetDirty(hAnim);

            // UV-mapped Saddle + SaddlePad + Stirrups seated cleanly OVER horse withers/back (no back clipping in idle or gallop)
            var saddleVis = InstantiateModelChild("Assets/Echoverse/Art/Professional/Characters/EchoverseSaddle_Pro.glb", "HorseSaddle", horseRoot.transform, 0.94f, false);
            saddleVis.transform.localPosition = new Vector3(0f, 1.497f, 0.02f);
            saddleVis.transform.localRotation = Quaternion.identity;
            foreach (var r in saddleVis.GetComponentsInChildren<Renderer>(true))
            {
                bool isMetal = r.name.ToLowerInvariant().Contains("stirrup");
                r.sharedMaterial = isMetal ? ironMat : saddleMat;
            }

            // Full Bridle, Cheekstraps, Noseband, Steel Snaffle Bit & Dual Reins matching Horse head/muzzle cleanly
            var bridleVis = InstantiateModelChild("Assets/Echoverse/Art/Professional/Characters/EchoverseBridle_Pro.glb", "HorseBridle", horseRoot.transform, 1.0f, false);
            bridleVis.transform.localPosition = new Vector3(0f, -0.043f, 0f);
            foreach (var r in bridleVis.GetComponentsInChildren<Renderer>(true))
            {
                var bmats = r.sharedMaterials;
                for (int bi = 0; bi < bmats.Length; bi++)
                {
                    bool isBit = bmats[bi] != null && bmats[bi].name.ToLowerInvariant().Contains("iron");
                    bmats[bi] = isBit ? ironMat : saddleMat;
                }
                r.sharedMaterials = bmats;
            }

            var riderSeat = new GameObject("RiderSeat");
            riderSeat.transform.SetParent(horseRoot.transform, false);
            riderSeat.transform.localPosition = new Vector3(0f, 0.855f, 0.02f);
            riderSeat.transform.localRotation = Quaternion.identity;

            var hCc = horseRoot.AddComponent<CharacterController>();
            hCc.height = 1.65f;
            hCc.radius = 0.52f;
            hCc.skinWidth = 0.02f;
            hCc.center = new Vector3(0f, 0.845f, 0f);
            hCc.slopeLimit = 42f;
            hCc.stepOffset = 0.50f;

            var hAudio = horseRoot.AddComponent<AudioSource>();
            hAudio.playOnAwake = false; hAudio.spatialBlend = 0.4f; hAudio.volume = 0.72f;

            var hComp = horseRoot.AddComponent<HorseController>();
            hComp.riderSeatAnchor = riderSeat.transform;
            hComp.horseAnimator = hAnim;
            hComp.alignFrontHooves = true;
            hComp.alignHindHooves = true;
            hComp.horseAudioSource = hAudio;
            var realHoof = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Echoverse/Art/Immersive/Audio/RealSFX/SFX_Hoof_Step_Real.wav");
            var realWhinny = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Echoverse/Art/Immersive/Audio/RealSFX/SFX_Horse_Whinny_Real.wav");
            hComp.clipHoofWalk = realHoof ?? AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Echoverse/Art/Immersive/Audio/SFX_Hoof_Walk.wav");
            hComp.clipHoofTrot = realHoof ?? AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Echoverse/Art/Immersive/Audio/SFX_Hoof_Trot.wav");
            hComp.clipHoofGallop = realHoof ?? AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Echoverse/Art/Immersive/Audio/SFX_Hoof_Gallop.wav");
            hComp.clipSnort = realWhinny ?? AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Echoverse/Art/Immersive/Audio/SFX_Horse_Snort.wav");

            var hMount = horseRoot.AddComponent<HorseMountSystem>();
            hMount.horse = hComp;
            hMount.saddleAudioSource = hAudio;
            hMount.clipSaddleLeather = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Echoverse/Art/Immersive/Audio/SFX_Saddle_Leather.wav");
            hMount.clipWhistleShort = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Echoverse/Art/Immersive/Audio/SFX_Player_Whistle_Short.wav");
            hMount.clipWhistleLong = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Echoverse/Art/Immersive/Audio/SFX_Player_Whistle_Long.wav");
            hMount.clipArrivalSnort = realWhinny ?? AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Echoverse/Art/Immersive/Audio/SFX_Horse_Snort.wav");
            built.Add(SavePrefab(horseRoot, $"{PrefabRoot}/Characters/Horse_Rideable.prefab"));

            // 5. Playable Clinker Wooden Rowboats (EchoverseRowboat.glb with planks UVs, oak ribs, thwart bench & pivoted oars!)
            var boatHullMat = CreatePbrCharacterMaterial($"{FixedMatRoot}/Mat_RowboatWood.mat", wetPbrShader,
                "Assets/ThirdParty/AmbientCG/Planks040/Planks040_1K-JPG_Color.jpg",
                "Assets/ThirdParty/AmbientCG/Planks040/Planks040_1K-JPG_NormalGL.jpg", 0.24f, new Color(0.84f, 0.72f, 0.58f),
                "Assets/ThirdParty/AmbientCG/Planks040/Planks040_1K-JPG_Roughness.jpg",
                "Assets/ThirdParty/AmbientCG/Planks040/Planks040_1K-JPG_AmbientOcclusion.jpg");
            var boatTrimMat = CreatePbrCharacterMaterial($"{FixedMatRoot}/Mat_RowboatOak.mat", wetPbrShader,
                "Assets/ThirdParty/AmbientCG/Wood049/Wood049_1K-JPG_Color.jpg",
                "Assets/ThirdParty/AmbientCG/Wood049/Wood049_1K-JPG_NormalGL.jpg", 0.26f, new Color(0.76f, 0.62f, 0.48f),
                "Assets/ThirdParty/AmbientCG/Wood049/Wood049_1K-JPG_Roughness.jpg");

            void CreatePlayableBoatPrefab(string boatPrefabName, string boatId, bool isLake)
            {
                var bRoot = new GameObject(boatPrefabName);
                var boatVis = InstantiateModelChild("Assets/Echoverse/Art/Professional/Props/EchoverseRowboat.glb", "BoatHull", bRoot.transform, 1.0f, false);
                if (PrefabUtility.IsPartOfPrefabInstance(boatVis))
                    PrefabUtility.UnpackPrefabInstance(boatVis, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                foreach (var r in boatVis.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        string mn = mats[i] != null ? mats[i].name.ToLowerInvariant() : string.Empty;
                        if (mn.Contains("iron")) mats[i] = ironMat;
                        else if (mn.Contains("oak") || r.name.Contains("Oar")) mats[i] = boatTrimMat;
                        else mats[i] = boatHullMat;
                    }
                    r.sharedMaterials = mats;
                }

                var bc = bRoot.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, 0.26f, 0f);
                bc.size = new Vector3(1.42f, 0.72f, 3.85f);

                var seat = new GameObject("HelmSeatAnchor");
                seat.transform.SetParent(bRoot.transform, false);
                seat.transform.localPosition = new Vector3(0f, 0.0175f, -0.05f);

                // Reparent sculpted Blender oars under cleanly aligned rowlock pivot nodes
                Transform FindNamed(string token) => boatVis.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0);
                Transform oarMeshL = FindNamed("Oar_Left");
                Transform oarMeshR = FindNamed("Oar_Right");

                var oarPivotL = new GameObject("OarLeftPivot").transform;
                oarPivotL.SetParent(bRoot.transform, false);
                oarPivotL.position = oarMeshL != null ? oarMeshL.position : new Vector3(-0.68f, 0.52f, 0.34f);
                if (oarMeshL != null) oarMeshL.SetParent(oarPivotL, true);

                var oarPivotR = new GameObject("OarRightPivot").transform;
                oarPivotR.SetParent(bRoot.transform, false);
                oarPivotR.position = oarMeshR != null ? oarMeshR.position : new Vector3(0.68f, 0.52f, 0.34f);
                if (oarMeshR != null) oarMeshR.SetParent(oarPivotR, true);

                var bAudio = bRoot.AddComponent<AudioSource>();
                bAudio.playOnAwake = false; bAudio.spatialBlend = 0.4f; bAudio.volume = 0.55f;
                var bCtrl = bRoot.AddComponent<BoatController>();
                bCtrl.boatId = boatId;
                bCtrl.isHighlandLakeBoat = isLake;
                bCtrl.helmSeatAnchor = seat.transform;
                bCtrl.leftOarPivot = oarPivotL;
                bCtrl.rightOarPivot = oarPivotR;
                bCtrl.waterLapAudioSource = bAudio;
                bCtrl.clipWaterLap = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Echoverse/Art/Immersive/Audio/RealSFX/SFX_River_Real.wav")
                    ?? AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Echoverse/Art/Immersive/Audio/SFX_Boat_WaterLap.wav");
                built.Add(SavePrefab(bRoot, $"{PrefabRoot}/Props/{boatPrefabName}.prefab"));
            }
            CreatePlayableBoatPrefab("Boat_PlayableLake", "Boat_PlayableLake", true);
            CreatePlayableBoatPrefab("Boat_PlayableRiver", "Boat_PlayableRiver", false);

            // 6. Real Animated Khronos Fox (Wildlife_FoxReal.prefab)
            string foxGlb = "Assets/Echoverse/Art/Immersive/Wildlife/Fox_Khronos.glb";
            var fxClips = AssetDatabase.LoadAllAssetsAtPath(foxGlb).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToList();
            var fxSurvey = CloneLoopingClip(FindClip(fxClips, "Survey") ?? fxClips.FirstOrDefault(), $"{AnimRoot}/FoxReal_Survey.anim");
            var fxWalk = CloneLoopingClip(FindClip(fxClips, "Walk") ?? fxSurvey, $"{AnimRoot}/FoxReal_Walk.anim");
            var fxRun = CloneLoopingClip(FindClip(fxClips, "Run") ?? fxWalk, $"{AnimRoot}/FoxReal_Run.anim");

            var fxCtrl = CreateOrResetController($"{AnimRoot}/FoxReal.controller");
            fxCtrl.AddParameter("State", AnimatorControllerParameterType.Int);
            var fxSm = fxCtrl.layers[0].stateMachine;
            var fsIdle = fxSm.AddState("Survey"); fsIdle.motion = fxSurvey;
            var fsEat = fxSm.AddState("Eat"); fsEat.motion = fxSurvey;
            var fsWalk = fxSm.AddState("Walk"); fsWalk.motion = fxWalk;
            var fsGallop = fxSm.AddState("Run"); fsGallop.motion = fxRun;
            fxSm.defaultState = fsIdle;
            AddIntTransition(fxSm, fsIdle, 0);
            AddIntTransition(fxSm, fsEat, 1);
            AddIntTransition(fxSm, fsWalk, 2);
            AddIntTransition(fxSm, fsGallop, 3);
            EditorUtility.SetDirty(fxCtrl);

            var foxRoot = new GameObject("Wildlife_FoxReal");
            var foxChild = InstantiateModelChild(foxGlb, "Model", foxRoot.transform, 0.011f, true);
            var fxAnim = foxChild.GetComponentInChildren<Animator>(true);
            if (fxAnim == null) fxAnim = foxChild.AddComponent<Animator>();
            fxAnim.runtimeAnimatorController = fxCtrl;
            fxAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var foxCol = foxRoot.AddComponent<CapsuleCollider>();
            foxCol.center = new Vector3(0f, 0.25f, 0f);
            foxCol.radius = 0.24f;
            foxCol.height = 0.72f;
            built.Add(SavePrefab(foxRoot, $"{PrefabRoot}/Wildlife/Wildlife_FoxReal.prefab"));
        }

        private static Material CreatePbrCharacterMaterial(string path, Shader shader, string albedoPath, string normalPath, float smoothness, Color tint, string roughnessPath = null, string aoPath = null)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            else
            {
                m.shader = shader;
            }
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_UseTriplanar", 0f);
            if (!string.IsNullOrEmpty(albedoPath))
                m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath));
            if (!string.IsNullOrEmpty(roughnessPath))
                m.SetTexture("_RoughnessMap", AssetDatabase.LoadAssetAtPath<Texture2D>(roughnessPath));
            if (!string.IsNullOrEmpty(aoPath))
                m.SetTexture("_OcclusionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(aoPath));
            if (!string.IsNullOrEmpty(normalPath))
            {
                var nTex = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
                if (nTex != null)
                {
                    var ti = AssetImporter.GetAtPath(normalPath) as TextureImporter;
                    if (ti != null && ti.textureType != TextureImporterType.NormalMap)
                    {
                        ti.textureType = TextureImporterType.NormalMap;
                        ti.sRGBTexture = false;
                        ti.SaveAndReimport();
                        nTex = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
                    }
                    m.SetTexture("_BumpMap", nTex);
                    m.EnableKeyword("_NORMALMAP");
                }
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        private static string SaveLowProfileTimberPierPrefab(string prefabPath, string objName, float lengthX, float widthZ, bool addNorthRail, Material planksMat, Material barkMat, Material ironMat)
        {
            var root = new GameObject(objName);
            Material timber = planksMat != null ? planksMat : AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/Arch_Planks040_Mat.mat");
            Material piling = barkMat != null ? barkMat : timber;
            Material metal = ironMat != null ? ironMat : timber;

            float halfL = lengthX * 0.5f;
            float halfW = widthZ * 0.5f;

            // Main longitudinal stringer beams under deck (deck top cleanly at local y = 0.0)
            CreateBoxPart("StringerNorth", root.transform, new Vector3(0f, -0.18f, halfW - 0.25f), new Vector3(lengthX, 0.16f, 0.20f), Vector3.zero, piling);
            CreateBoxPart("StringerSouth", root.transform, new Vector3(0f, -0.18f, -(halfW - 0.25f)), new Vector3(lengthX, 0.16f, 0.20f), Vector3.zero, piling);

            // Individual horizontal pier deck planks sitting flush at local y = -0.05..0.0
            int plankCount = Mathf.Max(10, Mathf.RoundToInt(lengthX / 0.34f));
            float step = lengthX / plankCount;
            for (int i = 0; i < plankCount; i++)
            {
                float px = -halfL + (i + 0.5f) * step;
                CreateBoxPart($"DeckPlank_{i}", root.transform, new Vector3(px, -0.05f, 0f), new Vector3(step * 0.88f, 0.10f, widthZ), Vector3.zero, timber);
            }

            // Shore approach ramp at +X end bridging pier seamlessly onto gravel beach
            CreateBoxPart("ShoreApproachRamp", root.transform, new Vector3(halfL + 0.72f, -0.14f, 0f), new Vector3(1.65f, 0.10f, widthZ * 0.94f), new Vector3(0f, 0f, -8f), timber);

            // Submerged cylindrical timber pilings along both sides + corner bollards above deck
            int pileCols = Mathf.Max(3, Mathf.RoundToInt(lengthX / 3.0f) + 1);
            for (int i = 0; i < pileCols; i++)
            {
                float px = Mathf.Lerp(-halfL + 0.45f, halfL - 0.45f, i / (float)(pileCols - 1));
                for (int side = -1; side <= 1; side += 2)
                {
                    float pz = side * (halfW - 0.18f);
                    CreateCylinderPart($"Piling_{i}_{side}", root.transform, new Vector3(px, -1.75f, pz), new Vector3(0.24f, 1.85f, 0.24f), Vector3.zero, piling);
                    if (i == 0 || i == pileCols - 1)
                    {
                        CreateCylinderPart($"BollardCap_{i}_{side}", root.transform, new Vector3(px, 0.22f, pz), new Vector3(0.26f, 0.22f, 0.26f), Vector3.zero, piling);
                        CreateCylinderPart($"MooringRing_{i}_{side}", root.transform, new Vector3(px, 0.20f, pz - side * 0.12f), new Vector3(0.11f, 0.04f, 0.11f), new Vector3(90f, 0f, 0f), metal);
                    }
                }
            }

            if (addNorthRail)
            {
                float railZ = halfW - 0.14f;
                CreateBoxPart("NorthHandrail", root.transform, new Vector3(-0.3f, 0.86f, railZ), new Vector3(lengthX - 0.9f, 0.10f, 0.12f), Vector3.zero, timber);
                for (int i = 0; i < pileCols; i++)
                {
                    float px = Mathf.Lerp(-halfL + 0.45f, halfL - 0.45f, i / (float)(pileCols - 1));
                    CreateBoxPart($"RailPost_{i}", root.transform, new Vector3(px, 0.44f, railZ), new Vector3(0.14f, 0.88f, 0.14f), Vector3.zero, piling);
                }
            }

            var deckCol = root.AddComponent<BoxCollider>();
            deckCol.center = new Vector3(0.4f, -0.18f, 0f);
            deckCol.size = new Vector3(lengthX + 1.8f, 0.36f, widthZ);

            return SavePrefab(root, prefabPath);
        }

        private static GameObject InstantiateMultiLodChild(string glbPath, string name, Transform parent)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(glbPath);
            if (src == null)
            {
                Debug.LogWarning($"Missing GLB LOD asset: {glbPath}");
                var fallback = new GameObject(name);
                fallback.transform.SetParent(parent, false);
                return fallback;
            }
            var child = (GameObject)PrefabUtility.InstantiatePrefab(src);
            child.name = name;
            child.transform.SetParent(parent, false);
            child.transform.localPosition = Vector3.zero;
            child.transform.localRotation = Quaternion.identity;

            var rends = child.GetComponentsInChildren<Renderer>(true);
            UpgradePolyHavenLodMaterials(rends);

            var l0 = rends.Where(r => r.name.Contains("_LOD0")).ToArray();
            var l1 = rends.Where(r => r.name.Contains("_LOD1")).ToArray();
            var l2 = rends.Where(r => r.name.Contains("_LOD2")).ToArray();

            foreach (var r in l2) r.shadowCastingMode = ShadowCastingMode.Off;

            if (l0.Length > 0 && l1.Length > 0)
            {
                var lg = child.GetComponent<LODGroup>();
                if (lg == null) lg = child.AddComponent<LODGroup>();
                var lods = l2.Length > 0
                    ? new[] { new LOD(0.36f, l0), new LOD(0.13f, l1), new LOD(0.025f, l2) }
                    : new[] { new LOD(0.35f, l0), new LOD(0.04f, l1) };
                lg.SetLODs(lods);
                lg.RecalculateBounds();
            }
            return child;
        }

        private static void UpgradePolyHavenLodMaterials(Renderer[] rends)
        {
            var urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            string foliageMatDir = $"{FixedMatRoot}/Foliage";
            if (!Directory.Exists(foliageMatDir)) Directory.CreateDirectory(foliageMatDir);

            foreach (var r in rends)
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var srcMat = mats[i];
                    if (srcMat == null) continue;
                    string mName = srcMat.name;
                    if (mName.Contains("_URP")) continue;
                    string lower = mName.ToLowerInvariant();
                    string assetPath = $"{foliageMatDir}/{mName}_URP.mat";
                    var dst = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
                    if (dst == null)
                    {
                        dst = new Material(urpLit);
                        AssetDatabase.CreateAsset(dst, assetPath);
                    }
                    else
                    {
                        dst.shader = urpLit;
                    }

                    // Extract glTFast albedo/normal maps cleanly
                    Texture tex = srcMat.HasProperty("_BaseMap") ? srcMat.GetTexture("_BaseMap") : null;
                    if (tex == null && srcMat.HasProperty("baseColorTexture")) tex = srcMat.GetTexture("baseColorTexture");
                    if (tex == null && srcMat.HasProperty("_MainTex")) tex = srcMat.GetTexture("_MainTex");

                    Texture norm = srcMat.HasProperty("_BumpMap") ? srcMat.GetTexture("_BumpMap") : null;
                    if (norm == null && srcMat.HasProperty("normalTexture")) norm = srcMat.GetTexture("normalTexture");

                    // Route black-background BLEND foliage sheets to our dilated RGBA cutout textures
                    string rgbaOverride = null;
                    if (lower.Contains("island_tree_01_leaves")) rgbaOverride = "Assets/Echoverse/Art/Immersive/TreesLOD/Textures/island_tree_01_leaves_rgba.png";
                    else if (lower.Contains("island_tree_02_leaves")) rgbaOverride = "Assets/Echoverse/Art/Immersive/TreesLOD/Textures/island_tree_02_leaves_rgba.png";
                    else if (lower.Contains("fir_sapling_medium_twigs")) rgbaOverride = "Assets/Echoverse/Art/Immersive/TreesLOD/Textures/fir_sapling_medium_twigs_rgba.png";
                    else if (lower.Contains("wild_rooibos_bush")) rgbaOverride = "Assets/Echoverse/Art/Immersive/TreesLOD/Textures/wild_rooibos_bush_rgba.png";
                    else if (lower.Contains("searsia_lucida")) rgbaOverride = "Assets/Echoverse/Art/Immersive/TreesLOD/Textures/searsia_lucida_rgba.png";
                    else if (lower.Contains("fir_tree_01_twig"))
                    {
                        rgbaOverride = "Assets/ThirdParty/PolyHaven/Benchmark/fir_canopy_single/textures/fir_tree_01_twig_diff_1k.png";
                        norm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/PolyHaven/Benchmark/fir_canopy_single/textures/fir_tree_01_twig_nor_gl_1k.jpg") ?? norm;
                    }
                    else if (lower.Contains("fir_tree_01_bark") || lower.Contains("fir_tree_01_trunk"))
                    {
                        tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/PolyHaven/Benchmark/fir_canopy_single/textures/fir_tree_01_bark_diff_1k.jpg") ?? tex;
                        norm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/PolyHaven/Benchmark/fir_canopy_single/textures/fir_tree_01_bark_nor_gl_1k.jpg") ?? norm;
                    }

                    if (!string.IsNullOrEmpty(rgbaOverride))
                    {
                        var rgbaTex = AssetDatabase.LoadAssetAtPath<Texture2D>(rgbaOverride);
                        if (rgbaTex != null) tex = rgbaTex;
                    }

                    bool isCutoutFoliage = !string.IsNullOrEmpty(rgbaOverride)
                        || (srcMat.HasProperty("_AlphaClip") && srcMat.GetFloat("_AlphaClip") > 0.5f)
                        || srcMat.IsKeywordEnabled("_ALPHATEST_ON");
                    bool isCliffOrRock = lower.Contains("cliff") || lower.Contains("rock") || lower.Contains("trunk") || lower.Contains("stump") || lower.Contains("bark");
                    bool isFoliageSlot = !isCliffOrRock && (isCutoutFoliage || lower.Contains("leaves") || lower.Contains("leaf") || lower.Contains("twig") || lower.Contains("bush") || lower.Contains("shrub"));

                    dst.SetFloat("_Surface", 0f); // Opaque
                    dst.SetFloat("_Metallic", 0f);
                    dst.SetFloat("_Smoothness", isFoliageSlot ? 0.14f : (isCliffOrRock ? 0.16f : 0.12f));
                    dst.SetFloat("_Cull", isFoliageSlot ? 0f : 2f); // Double-sided leaves/twigs, back-culled trunks & cliffs

                    if (isCutoutFoliage)
                    {
                        dst.SetFloat("_AlphaClip", 1f);
                        dst.SetFloat("_Cutoff", 0.22f);
                        dst.EnableKeyword("_ALPHATEST_ON");
                        dst.SetOverrideTag("RenderType", "TransparentCutout");
                        dst.renderQueue = (int)RenderQueue.AlphaTest;
                    }
                    else
                    {
                        dst.SetFloat("_AlphaClip", 0f);
                        dst.DisableKeyword("_ALPHATEST_ON");
                        dst.SetOverrideTag("RenderType", "Opaque");
                        dst.renderQueue = (int)RenderQueue.Geometry;
                    }

                    Color tint = isCutoutFoliage
                        ? (lower.Contains("fir") ? new Color(0.62f, 0.78f, 0.52f) : new Color(0.66f, 0.82f, 0.54f))
                        : (isFoliageSlot ? new Color(0.60f, 0.76f, 0.50f) : (isCliffOrRock ? new Color(0.84f, 0.82f, 0.80f) : new Color(0.76f, 0.72f, 0.68f)));
                    dst.SetColor("_BaseColor", tint);

                    if (tex != null) dst.SetTexture("_BaseMap", tex);
                    if (norm != null && isFoliageSlot == false)
                    {
                        dst.SetTexture("_BumpMap", norm);
                        dst.SetFloat("_BumpScale", 0.75f);
                        dst.EnableKeyword("_NORMALMAP");
                    }

                    EditorUtility.SetDirty(dst);
                    mats[i] = dst;
                }
                r.sharedMaterials = mats;
            }
        }

        private static string SaveSeparateLodGlbPrefab(string prefabPath, string lod0Glb, string lod1Glb, string lod2Glb, float trunkRadius, bool addTrunkCollider)
        {
            var root = new GameObject(Path.GetFileNameWithoutExtension(prefabPath));
            var vis = new GameObject("Visual");
            vis.transform.SetParent(root.transform, false);

            Renderer[] SpawnLod(string glb, string tag, ShadowCastingMode shadow)
            {
                var src = AssetDatabase.LoadAssetAtPath<GameObject>(glb);
                if (src == null) return Array.Empty<Renderer>();
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
                inst.name = tag;
                inst.transform.SetParent(vis.transform, false);
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                var rs = inst.GetComponentsInChildren<Renderer>(true);
                UpgradePolyHavenLodMaterials(rs);
                foreach (var r in rs) r.shadowCastingMode = shadow;
                return rs;
            }

            var l0 = SpawnLod(lod0Glb, "LOD0", ShadowCastingMode.On);
            var l1 = SpawnLod(lod1Glb, "LOD1", ShadowCastingMode.On);
            var l2 = SpawnLod(lod2Glb, "LOD2", ShadowCastingMode.Off);
            if (l0.Length > 0 && l1.Length > 0)
            {
                var lg = vis.AddComponent<LODGroup>();
                var lods = l2.Length > 0
                    ? new[] { new LOD(0.42f, l0), new LOD(0.16f, l1), new LOD(0.025f, l2) }
                    : new[] { new LOD(0.35f, l0), new LOD(0.04f, l1) };
                lg.SetLODs(lods);
                lg.RecalculateBounds();
            }

            var b = ComputeWorldBounds(vis);
            if (addTrunkCollider && trunkRadius > 0.01f && b.size.y > 0.5f)
            {
                var cc = root.AddComponent<CapsuleCollider>();
                float h = Mathf.Max(2.0f, b.size.y * 0.72f);
                cc.center = new Vector3(0f, h * 0.5f, 0f);
                cc.radius = trunkRadius;
                cc.height = h;
            }
            return SavePrefab(root, prefabPath);
        }

        private static string SaveMultiLodGlbPrefab(string prefabPath, string glbPath, float trunkRadius, bool addTrunkCollider, bool addBoxCollider = false)
        {
            var root = new GameObject(Path.GetFileNameWithoutExtension(prefabPath));
            var vis = InstantiateMultiLodChild(glbPath, "Visual", root.transform);
            var b = ComputeWorldBounds(vis);
            if (addTrunkCollider && trunkRadius > 0.01f && b.size.y > 0.5f)
            {
                var cc = root.AddComponent<CapsuleCollider>();
                float h = Mathf.Max(2.0f, b.size.y * 0.72f);
                cc.center = new Vector3(0f, h * 0.5f, 0f);
                cc.radius = trunkRadius;
                cc.height = h;
            }
            else if (addBoxCollider && b.size.sqrMagnitude > 0.0001f)
            {
                var bc = root.AddComponent<BoxCollider>();
                bc.center = b.center;
                bc.size = b.size;
            }
            return SavePrefab(root, prefabPath);
        }

        // ==================== HELPERS ====================

        private static GameObject InstantiateModelChild(string assetPath, string name, Transform parent, float scale, bool groundToZero, Material overrideMat = null)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (src == null)
            {
                Debug.LogWarning($"Missing model asset: {assetPath}");
                var fallback = new GameObject(name);
                fallback.transform.SetParent(parent, false);
                return fallback;
            }
            var child = (GameObject)PrefabUtility.InstantiatePrefab(src);
            child.name = name;
            child.transform.SetParent(parent, false);
            child.transform.localScale = Vector3.one * scale;
            child.transform.localPosition = Vector3.zero;
            child.transform.localRotation = Quaternion.identity;

            if (overrideMat != null) AssignMatToRenderers(child, overrideMat);

            if (groundToZero)
            {
                var bounds = ComputeWorldBounds(child);
                if (bounds.size.sqrMagnitude > 0.0001f)
                    child.transform.localPosition = new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);
            }
            return child;
        }

        private static void AssignMatToRenderers(GameObject go, Material mat)
        {
            if (mat == null) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
            }
        }

        private static void TintShrubMaterialsGreen(string folderPath, Color greenTint)
        {
            var guids = AssetDatabase.FindAssets("t:Material", new[] { folderPath });
            foreach (var g in guids)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
                if (m == null) continue;
                if (m.HasProperty("baseColorFactor")) m.SetColor("baseColorFactor", greenTint);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", greenTint);
                if (m.HasProperty("_Color")) m.SetColor("_Color", greenTint);
                if (m.HasProperty("roughnessFactor")) m.SetFloat("roughnessFactor", 0.88f);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.14f);
                EditorUtility.SetDirty(m);
            }
        }

        private static string SaveGroundedChildVariantPrefab(string prefabPath, string modelPath, string childName, float scale, bool addBoxCollider = false)
        {
            var root = new GameObject(Path.GetFileNameWithoutExtension(prefabPath));
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (src != null)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
                var targetChild = inst.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.Equals(childName, StringComparison.OrdinalIgnoreCase));
                if (targetChild != null)
                {
                    // Keep only target child's mesh filter + renderer cleanly centered at origin
                    var mfSrc = targetChild.GetComponent<MeshFilter>();
                    var mrSrc = targetChild.GetComponent<MeshRenderer>();
                    if (mfSrc != null && mrSrc != null)
                    {
                        var vis = new GameObject("Visual");
                        vis.transform.SetParent(root.transform, false);
                        vis.AddComponent<MeshFilter>().sharedMesh = mfSrc.sharedMesh;
                        var mr = vis.AddComponent<MeshRenderer>();
                        mr.sharedMaterials = mrSrc.sharedMaterials;
                        vis.transform.localScale = Vector3.one * scale;
                        var b = ComputeWorldBounds(vis);
                        if (b.size.sqrMagnitude > 0.0001f)
                            vis.transform.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z);
                    }
                }
                UnityEngine.Object.DestroyImmediate(inst);
            }
            if (addBoxCollider)
            {
                var b = ComputeWorldBounds(root);
                if (b.size.sqrMagnitude > 0.0001f)
                {
                    var bc = root.AddComponent<BoxCollider>();
                    bc.center = b.center;
                    bc.size = b.size;
                }
            }
            return SavePrefab(root, prefabPath);
        }

        private static string SaveGroundedModelPrefab(
            string prefabPath, string modelPath, float scale, bool groundToZero,
            Material overrideMat = null, bool addCapsuleCollider = false, bool addBoxCollider = false)
        {
            var root = new GameObject(Path.GetFileNameWithoutExtension(prefabPath));
            InstantiateModelChild(modelPath, "Visual", root.transform, scale, groundToZero, overrideMat);
            var b = ComputeWorldBounds(root);
            if (addCapsuleCollider && b.size.sqrMagnitude > 0.0001f)
            {
                var cc = root.AddComponent<CapsuleCollider>();
                cc.center = new Vector3(0f, b.extents.y, 0f);
                cc.radius = Mathf.Clamp(Mathf.Min(b.extents.x, b.extents.z) * 0.25f, 0.22f, 1.0f);
                cc.height = Mathf.Max(b.size.y, 1.0f);
            }
            else if (addBoxCollider && b.size.sqrMagnitude > 0.0001f)
            {
                var bc = root.AddComponent<BoxCollider>();
                bc.center = b.center;
                bc.size = b.size;
            }
            return SavePrefab(root, prefabPath);
        }

        private static void UpgradeVillageModelMaterials(GameObject root)
        {
            var bricksMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/Arch_Bricks105_Mat.mat");
            var plasterMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/Arch_Plaster001_Mat.mat");
            var roofMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/Arch_RoofingTiles_Mat.mat");
            var planksMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/Arch_Planks040_Mat.mat");
            var pavingMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/Arch_PavingStones_Mat.mat");
            var winMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/Arch_WindowEmissive_Mat.mat");

            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string n = mats[i].name.ToLowerInvariant();
                    if (n.Contains("roof")) { mats[i] = roofMat; changed = true; }
                    else if (n.Contains("plaster")) { mats[i] = plasterMat; changed = true; }
                    else if (n.Contains("wood") || n.Contains("plank")) { mats[i] = planksMat; changed = true; }
                    else if (n.Contains("stone_light")) { mats[i] = pavingMat; changed = true; }
                    else if (n.Contains("stone")) { mats[i] = bricksMat; changed = true; }
                    else if (n.Contains("window")) { mats[i] = winMat; changed = true; }
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        private static string SavePbrStructurePrefab(string prefabPath, string modelPath, float scale, Vector3 chimneyLocalOffset, Vector3 lightLocalOffset, bool addHingedDoor, bool addShutters)
        {
            var bricksMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/Arch_Bricks105_Mat.mat");
            var planksMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/Arch_Planks040_Mat.mat");
            var ironMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/Arch_Iron_Mat.mat");

            var root = new GameObject(Path.GetFileNameWithoutExtension(prefabPath));
            var bMesh = InstantiateModelChild(modelPath, "BuildingMesh", root.transform, scale, true);
            UpgradeVillageModelMaterials(bMesh);

            var b = ComputeWorldBounds(bMesh);

            // Embedded stone foundation plinth reaching -1.4m down so buildings never float on valley slopes
            float fW = Mathf.Max(3.6f, b.size.x * 0.94f);
            float fD = Mathf.Max(3.6f, b.size.z * 0.94f);
            CreateBoxPart("StoneFoundationPlinth", root.transform, new Vector3(0f, -0.58f, 0f), new Vector3(fW, 1.55f, fD), Vector3.zero, bricksMat);

            // Integrated Front Hinged Door (replaces disconnected floating wall doors!)
            if (addHingedDoor)
            {
                var doorPivot = new GameObject("IntegratedDoorPivot");
                doorPivot.transform.SetParent(root.transform, false);
                doorPivot.transform.localPosition = new Vector3(-0.55f, 0.1f, b.extents.z * 0.88f);
                CreateBoxPart("DoorLeaf", doorPivot.transform, new Vector3(0.55f, 1.05f, 0.06f), new Vector3(1.1f, 2.1f, 0.12f), Vector3.zero, planksMat);
                CreateBoxPart("DoorHandle", doorPivot.transform, new Vector3(0.95f, 1.05f, 0.15f), new Vector3(0.10f, 0.24f, 0.10f), Vector3.zero, ironMat);
            }

            // Shutters omitted when wall windows are flush so timber boards never float outside masonry eaves
            if (false && addShutters)
            {
                var shL = new GameObject("ShutterPivotL");
                shL.transform.SetParent(root.transform, false);
                shL.transform.localPosition = new Vector3(-b.extents.x * 0.86f, 2.2f, 0.4f);
                CreateBoxPart("ShutterBoardL", shL.transform, new Vector3(0f, 0f, 0.28f), new Vector3(0.08f, 0.95f, 0.52f), Vector3.zero, planksMat);
            }

            var bc = root.AddComponent<BoxCollider>();
            bc.center = b.center;
            bc.size = b.size;

            // Grounded stone brick Chimney Stack rising flush from roof to ChimneyAnchor so smoke never floats
            float flueH = Mathf.Max(2.2f, chimneyLocalOffset.y - 2.6f);
            CreateBoxPart("ChimneyStack", root.transform,
                new Vector3(chimneyLocalOffset.x, chimneyLocalOffset.y - flueH * 0.5f - 0.1f, chimneyLocalOffset.z),
                new Vector3(0.78f, flueH, 0.78f), Vector3.zero, bricksMat);
            CreateBoxPart("ChimneyCollar", root.transform,
                new Vector3(chimneyLocalOffset.x, chimneyLocalOffset.y - 0.08f, chimneyLocalOffset.z),
                new Vector3(0.96f, 0.22f, 0.96f), Vector3.zero, bricksMat);

            var chimneyAnchor = new GameObject("ChimneyAnchor");
            chimneyAnchor.transform.SetParent(root.transform, false);
            chimneyAnchor.transform.localPosition = chimneyLocalOffset;

            var lightObj = new GameObject("InteriorWarmLight");
            lightObj.transform.SetParent(root.transform, false);
            lightObj.transform.localPosition = lightLocalOffset;
            var pt = lightObj.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.color = new Color(1.0f, 0.72f, 0.35f);
            pt.range = 16f;
            pt.intensity = 2.8f;

            return SavePrefab(root, prefabPath);
        }

        private static string SaveGroundedPbrVillageAsset(string prefabPath, string modelPath, float scale, bool addBoxCollider)
        {
            var bricksMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/Arch_Bricks105_Mat.mat");
            var root = new GameObject(Path.GetFileNameWithoutExtension(prefabPath));
            var child = InstantiateModelChild(modelPath, "Visual", root.transform, scale, true);
            UpgradeVillageModelMaterials(child);
            var b = ComputeWorldBounds(root);
            if (b.size.x > 1.5f)
                CreateBoxPart("StoneFoundationPlinth", root.transform, new Vector3(0f, -0.45f, 0f), new Vector3(b.size.x * 0.85f, 1.1f, b.size.z * 0.85f), Vector3.zero, bricksMat);
            if (addBoxCollider && b.size.sqrMagnitude > 0.0001f)
            {
                var bc = root.AddComponent<BoxCollider>();
                bc.center = b.center;
                bc.size = b.size;
            }
            return SavePrefab(root, prefabPath);
        }

        private static string SaveAnimatedWildlifePrefab(string prefabPath, string modelPath, float scale, bool groundToZero, RuntimeAnimatorController controller, Texture2D coatBump)
        {
            var root = new GameObject(Path.GetFileNameWithoutExtension(prefabPath));
            var child = InstantiateModelChild(modelPath, "Model", root.transform, scale, groundToZero);
            var anim = child.GetComponentInChildren<Animator>(true);
            if (anim == null) anim = child.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            string key = Path.GetFileNameWithoutExtension(prefabPath);
            EchoverseWildlifeUpgrader.UpgradeWildlifeMeshes(child, key, coatBump);

            var b = ComputeWorldBounds(root);
            var sc = root.AddComponent<CapsuleCollider>();
            sc.center = b.center;
            sc.radius = Mathf.Max(0.28f, Mathf.Min(b.extents.x, b.extents.z));
            sc.height = Mathf.Max(0.45f, b.size.y);
            return SavePrefab(root, prefabPath);
        }

        private static GameObject CreateBoxPart(string name, Transform parent, Vector3 pos, Vector3 scale, Vector3 euler, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static GameObject CreateCylinderPart(string name, Transform parent, Vector3 pos, Vector3 scale, Vector3 euler, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static Bounds ComputeWorldBounds(GameObject root)
        {
            var rends = root.GetComponentsInChildren<Renderer>(true);
            if (rends.Length == 0) return new Bounds(Vector3.zero, Vector3.zero);
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
            return b;
        }

        private static string SavePrefab(GameObject root, string path)
        {
            PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return path;
        }
    }
}