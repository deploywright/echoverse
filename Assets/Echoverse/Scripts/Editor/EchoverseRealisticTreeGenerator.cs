using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Echoverse.EditorTools
{
    public enum RealisticTreeSpecies
    {
        AlpineSpruce,
        ScotsPine,
        ValleyOak,
        SilverBirch,
        ForestAlder
    }

    /// <summary>
    /// Procedural multi-order realistic tree builder generating flared trunks, primary/secondary branches,
    /// 2K PBR bark materials, backlit alpha-cutout botanical bough clusters, and 3-level LODGroups.
    /// </summary>
    public static class EchoverseRealisticTreeGenerator
    {
        private const string MeshDir = "Assets/Echoverse/Meshes/RealisticTrees";
        private const string MatDir = "Assets/Echoverse/Materials/RealisticTrees";
        private const string AtlasDir = "Assets/Echoverse/Art/External/Textures/Foliage";
        private const string Bark2kDir = "Assets/Echoverse/Art/External/Textures/AmbientCG2K";

        public static GameObject BuildTreeObject(string name, RealisticTreeSpecies species, int seed, float targetHeight)
        {
            Directory.CreateDirectory(MeshDir);
            Directory.CreateDirectory(MatDir);

            GetMaterials(species, out var barkMat, out var leafMat);

            var root = new GameObject(name);
            var rand = new System.Random(seed);

            // Generate 3 LOD meshes (full, 55% boughs, 26% silhouette boughs)
            var lods = new LOD[3];
            float[] thresholds = { 0.45f, 0.16f, 0.02f };
            float[] branchFactors = { 1.0f, 0.56f, 0.25f };
            int[] radialSegs = { 9, 6, 4 };

            for (int lodIdx = 0; lodIdx < 3; lodIdx++)
            {
                BuildTreeMeshes(
                    species, seed, targetHeight, branchFactors[lodIdx], radialSegs[lodIdx],
                    out var barkMesh, out var leafMesh);

                string bPath = $"{MeshDir}/{name}_LOD{lodIdx}_Bark.asset";
                string lPath = $"{MeshDir}/{name}_LOD{lodIdx}_Leaf.asset";
                barkMesh = SaveMesh(barkMesh, bPath);
                leafMesh = SaveMesh(leafMesh, lPath);

                var lodGo = new GameObject($"LOD{lodIdx}");
                lodGo.transform.SetParent(root.transform, false);

                var barkGo = new GameObject("Trunk");
                barkGo.transform.SetParent(lodGo.transform, false);
                barkGo.AddComponent<MeshFilter>().sharedMesh = barkMesh;
                var bmr = barkGo.AddComponent<MeshRenderer>();
                bmr.sharedMaterial = barkMat;

                var leafGo = new GameObject("Foliage");
                leafGo.transform.SetParent(lodGo.transform, false);
                leafGo.AddComponent<MeshFilter>().sharedMesh = leafMesh;
                var lmr = leafGo.AddComponent<MeshRenderer>();
                lmr.sharedMaterial = leafMat;
                lmr.shadowCastingMode = lodIdx < 2 ? ShadowCastingMode.On : ShadowCastingMode.Off;

                lods[lodIdx] = new LOD(thresholds[lodIdx], new Renderer[] { bmr, lmr });
            }

            var lg = root.AddComponent<LODGroup>();
            lg.fadeMode = LODFadeMode.CrossFade;
            lg.animateCrossFading = true;
            lg.SetLODs(lods);
            lg.RecalculateBounds();
            return root;
        }

        private static void GetMaterials(RealisticTreeSpecies sp, out Material barkMat, out Material leafMat)
        {
            var surfShader = Shader.Find("Echoverse/RealisticSurfacePBR") ?? Shader.Find("Universal Render Pipeline/Lit");
            var folShader = Shader.Find("Echoverse/RealisticFoliage") ?? Shader.Find("Universal Render Pipeline/Lit");

            bool conifer = sp == RealisticTreeSpecies.AlpineSpruce || sp == RealisticTreeSpecies.ScotsPine;
            string barkName = sp switch
            {
                RealisticTreeSpecies.SilverBirch => "Mat_Bark_Birch",
                RealisticTreeSpecies.ValleyOak => "Mat_Bark_Oak",
                RealisticTreeSpecies.ForestAlder => "Mat_Bark_Oak",
                _ => "Mat_Bark_Conifer"
            };
            barkMat = LoadOrCreate($"{MatDir}/{barkName}.mat", surfShader);
            string acgBark = sp == RealisticTreeSpecies.SilverBirch || sp == RealisticTreeSpecies.ValleyOak || sp == RealisticTreeSpecies.ForestAlder
                ? $"{Bark2kDir}/Bark015/Bark015_2K-JPG"
                : $"{Bark2kDir}/Bark014/Bark014_2K-JPG";

            barkMat.SetTexture("_BaseMap", LoadTex($"{acgBark}_Color.jpg"));
            barkMat.SetTexture("_BumpMap", LoadTex($"{acgBark}_NormalGL.jpg"));
            barkMat.SetTexture("_RoughnessMap", LoadTex($"{acgBark}_Roughness.jpg"));
            barkMat.SetTexture("_OcclusionMap", LoadTex($"{acgBark}_AmbientOcclusion.jpg"));
            Color bCol = sp switch
            {
                RealisticTreeSpecies.SilverBirch => new Color(0.76f, 0.72f, 0.66f),
                RealisticTreeSpecies.ScotsPine => new Color(0.86f, 0.72f, 0.62f),
                _ => new Color(0.78f, 0.74f, 0.70f)
            };
            barkMat.SetColor("_BaseColor", bCol);
            barkMat.SetFloat("_Smoothness", 0.14f);
            barkMat.SetFloat("_BumpScale", 1.15f);
            barkMat.SetFloat("_SnowAccumulate", 0.55f);
            barkMat.SetVector("_Tiling", new Vector4(1.2f, 2.6f, 0, 0));
            barkMat.enableInstancing = true;
            EditorUtility.SetDirty(barkMat);

            string atlasBase = sp switch
            {
                RealisticTreeSpecies.AlpineSpruce => "SpruceBough",
                RealisticTreeSpecies.ScotsPine => "PineBough",
                RealisticTreeSpecies.SilverBirch => "BirchTwig",
                _ => "OakTwig"
            };
            leafMat = LoadOrCreate($"{MatDir}/Mat_Leaf_{sp}.mat", folShader);
            leafMat.SetTexture("_MainTex", LoadTex($"{AtlasDir}/{atlasBase}_Diff.png"));
            leafMat.SetTexture("_BumpMap", LoadTex($"{AtlasDir}/{atlasBase}_Norm.png"));

            Color lTint = sp switch
            {
                RealisticTreeSpecies.AlpineSpruce => new Color(0.86f, 0.94f, 0.88f),
                RealisticTreeSpecies.ScotsPine => new Color(0.90f, 0.96f, 0.86f),
                RealisticTreeSpecies.ValleyOak => new Color(0.88f, 0.96f, 0.82f),
                RealisticTreeSpecies.SilverBirch => new Color(0.95f, 1.00f, 0.84f),
                RealisticTreeSpecies.ForestAlder => new Color(0.82f, 0.92f, 0.78f),
                _ => Color.white
            };
            leafMat.SetColor("_BaseColor", lTint);
            leafMat.SetColor("_SubsurfaceColor", conifer ? new Color(0.42f, 0.62f, 0.22f) : new Color(0.68f, 0.86f, 0.26f));
            leafMat.SetFloat("_SubsurfaceStrength", conifer ? 0.38f : 0.62f);
            leafMat.SetFloat("_Cutoff", 0.36f);
            leafMat.SetFloat("_Smoothness", 0.22f);
            leafMat.SetFloat("_WindAmplitude", conifer ? 0.14f : 0.22f);
            leafMat.SetFloat("_WindFlutter", 0.045f);
            leafMat.SetFloat("_IsDeciduous", conifer ? 0.0f : 1.0f);
            leafMat.SetFloat("_GrassRootHeight", 0f);
            leafMat.enableInstancing = true;
            EditorUtility.SetDirty(leafMat);
        }

        private static void BuildTreeMeshes(
            RealisticTreeSpecies species, int seed, float height, float detailScale, int radialSegs,
            out Mesh barkMesh, out Mesh leafMesh)
        {
            var r = new System.Random(seed);
            var bVerts = new List<Vector3>();
            var bNorms = new List<Vector3>();
            var bUvs = new List<Vector2>();
            var bTris = new List<int>();

            var lVerts = new List<Vector3>();
            var lNorms = new List<Vector3>();
            var lUvs = new List<Vector2>();
            var lTris = new List<int>();

            bool isSpruce = species == RealisticTreeSpecies.AlpineSpruce;
            bool isPine = species == RealisticTreeSpecies.ScotsPine;
            bool isConifer = isSpruce || isPine;

            float baseRadius = height * (isConifer ? 0.026f : 0.036f);
            int trunkSteps = isConifer ? 9 : 7;

            // Main organic trunk spline points
            var trunkPts = new Vector3[trunkSteps + 1];
            float leanX = (float)(r.NextDouble() - 0.5) * 0.55f;
            float leanZ = (float)(r.NextDouble() - 0.5) * 0.55f;
            for (int i = 0; i <= trunkSteps; i++)
            {
                float t = i / (float)trunkSteps;
                float sway = Mathf.Sin(t * Mathf.PI * 1.6f) * (isConifer ? 0.18f : 0.42f);
                trunkPts[i] = new Vector3(
                    leanX * t + sway * 0.6f,
                    t * height * (isConifer ? 0.96f : 0.68f),
                    leanZ * t + (float)(r.NextDouble() - 0.5) * 0.18f * t);
            }
            AddTubeAlongSpline(trunkPts, baseRadius * 1.48f, baseRadius * 0.12f, radialSegs, bVerts, bNorms, bUvs, bTris, rootFlare: true);

            // Primary branches & bough clusters
            int boughCount = Mathf.RoundToInt((isSpruce ? 38 : isPine ? 28 : 26) * detailScale);
            float cardSizeScale = Mathf.Lerp(1.38f, 1.0f, detailScale);

            for (int bi = 0; bi < boughCount; bi++)
            {
                float bt = bi / (float)Mathf.Max(1, boughCount - 1);
                float azimuth = bi * 2.39996f + (float)r.NextDouble() * 0.45f; // Golden angle natural phyllotaxis!
                Vector3 radialDir = new Vector3(Mathf.Cos(azimuth), 0f, Mathf.Sin(azimuth));

                if (isConifer)
                {
                    // Start lower branches on spruce, higher umbrella crown on Scots Pine
                    float hT = isSpruce ? Mathf.Lerp(0.18f, 0.95f, bt) : Mathf.Lerp(0.46f, 0.96f, bt);
                    Vector3 anchor = SampleSpline(trunkPts, hT);
                    float maxReach = height * (isSpruce ? Mathf.Lerp(0.30f, 0.08f, bt) : Mathf.Lerp(0.28f, 0.12f, bt));
                    float droopY = isSpruce ? -0.25f * maxReach : 0.18f * maxReach;
                    Vector3 mid = anchor + radialDir * (maxReach * 0.55f) + new Vector3(0f, droopY * 0.5f, 0f);
                    Vector3 tip = anchor + radialDir * maxReach + new Vector3(0f, droopY, 0f);

                    if (bi % 2 == 0)
                        AddTubeAlongSpline(new[] { anchor, mid, tip }, baseRadius * 0.24f * (1f - bt * 0.5f), 0.02f, Mathf.Max(4, radialSegs - 3), bVerts, bNorms, bUvs, bTris, false);

                    // Add 2 overlapping angled conifer bough cards along branch + tip
                    float w = Mathf.Lerp(1.55f, 0.72f, bt) * (height / 12f) * cardSizeScale;
                    AddCrossedBoughFan(mid, (mid - anchor).normalized, w, w * 1.15f, lVerts, lNorms, lUvs, lTris, (float)r.NextDouble() * 25f - 12f);
                    AddCrossedBoughFan(tip, (tip - mid).normalized, w * 0.92f, w * 1.1f, lVerts, lNorms, lUvs, lTris, (float)r.NextDouble() * 30f - 15f);
                }
                else
                {
                    // Deciduous multi-limbed spreading crown (Oak / Birch / Alder)
                    float hT = Mathf.Lerp(0.42f, 0.98f, bt * 0.85f);
                    Vector3 anchor = SampleSpline(trunkPts, hT);
                    float upLift = species == RealisticTreeSpecies.SilverBirch ? 0.62f : 0.44f;
                    Vector3 bDir = (radialDir + new Vector3(0f, upLift + (float)r.NextDouble() * 0.28f, 0f)).normalized;
                    float len = height * Mathf.Lerp(0.42f, 0.22f, bt);
                    Vector3 mid = anchor + bDir * (len * 0.54f);
                    Vector3 tip = mid + (bDir + new Vector3((float)r.NextDouble() * 0.3f - 0.15f, 0.2f, (float)r.NextDouble() * 0.3f - 0.15f)).normalized * (len * 0.52f);

                    if (bi % 2 == 0)
                        AddTubeAlongSpline(new[] { anchor, mid, tip }, baseRadius * 0.36f * (1f - bt * 0.4f), 0.03f, Mathf.Max(4, radialSegs - 3), bVerts, bNorms, bUvs, bTris, false);

                    float cSize = height * 0.22f * cardSizeScale * (0.85f + (float)r.NextDouble() * 0.32f);
                    AddCrossedBoughFan(tip, bDir, cSize, cSize * 1.05f, lVerts, lNorms, lUvs, lTris, (float)r.NextDouble() * 40f - 20f);
                    if (detailScale > 0.4f)
                        AddCrossedBoughFan(Vector3.Lerp(mid, tip, 0.52f), bDir, cSize * 0.86f, cSize * 0.95f, lVerts, lNorms, lUvs, lTris, (float)r.NextDouble() * 45f - 22f);
                }
            }

            // Crown Apex bough cap
            Vector3 topPos = trunkPts[trunkSteps];
            float apexSize = height * (isConifer ? 0.16f : 0.25f) * cardSizeScale;
            AddCrossedBoughFan(topPos, Vector3.up, apexSize, apexSize * 1.1f, lVerts, lNorms, lUvs, lTris, 15f);

            barkMesh = new Mesh { name = "BarkMesh", indexFormat = bVerts.Count > 60000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            barkMesh.SetVertices(bVerts);
            barkMesh.SetNormals(bNorms);
            barkMesh.SetUVs(0, bUvs);
            barkMesh.SetTriangles(bTris, 0);
            barkMesh.RecalculateTangents();
            barkMesh.RecalculateBounds();

            leafMesh = new Mesh { name = "LeafMesh", indexFormat = lVerts.Count > 60000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            leafMesh.SetVertices(lVerts);
            leafMesh.SetNormals(lNorms);
            leafMesh.SetUVs(0, lUvs);
            leafMesh.SetTriangles(lTris, 0);
            leafMesh.RecalculateTangents();
            leafMesh.RecalculateBounds();
        }

        private static void AddTubeAlongSpline(
            Vector3[] pts, float rStart, float rEnd, int segs,
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris, bool rootFlare)
        {
            int startV = verts.Count;
            float accumLen = 0f;
            for (int i = 0; i < pts.Length; i++)
            {
                if (i > 0) accumLen += Vector3.Distance(pts[i - 1], pts[i]);
                float t = i / (float)(pts.Length - 1);
                float radius = Mathf.Lerp(rStart, rEnd, Mathf.Pow(t, 0.82f));
                if (rootFlare && t < 0.14f) radius *= Mathf.Lerp(1.38f, 1.0f, t / 0.14f);

                Vector3 tang = i == 0 ? (pts[1] - pts[0]).normalized :
                               i == pts.Length - 1 ? (pts[i] - pts[i - 1]).normalized :
                               (pts[i + 1] - pts[i - 1]).normalized;
                Vector3 upRef = Mathf.Abs(Vector3.Dot(tang, Vector3.right)) > 0.9f ? Vector3.forward : Vector3.right;
                Vector3 binorm = Vector3.Cross(tang, upRef).normalized;
                Vector3 norm = Vector3.Cross(binorm, tang).normalized;

                for (int s = 0; s <= segs; s++)
                {
                    float u = s / (float)segs;
                    float ang = u * Mathf.PI * 2f;
                    float flareMult = rootFlare && t < 0.10f ? (1f + 0.18f * Mathf.Cos(ang * 4f) * (1f - t / 0.10f)) : 1f;
                    Vector3 rad = (norm * Mathf.Cos(ang) + binorm * Mathf.Sin(ang)).normalized;
                    verts.Add(pts[i] + rad * (radius * flareMult));
                    norms.Add(rad);
                    uvs.Add(new Vector2(u * 2f, accumLen * 0.45f));
                }
            }

            int ringVerts = segs + 1;
            for (int i = 0; i < pts.Length - 1; i++)
            {
                for (int s = 0; s < segs; s++)
                {
                    int a = startV + i * ringVerts + s;
                    int b = a + ringVerts;
                    tris.Add(a); tris.Add(b); tris.Add(a + 1);
                    tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
                }
            }
        }

        private static void AddCrossedBoughFan(
            Vector3 origin, Vector3 growDir, float width, float length,
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris, float rollDeg)
        {
            if (growDir.sqrMagnitude < 0.001f) growDir = Vector3.up;
            Quaternion q = Quaternion.LookRotation(growDir.normalized, Vector3.up) * Quaternion.Euler(0f, 0f, rollDeg);

            // Two crossed curved dihedral planes at ±32 deg so foliage looks plush from side, top, and below
            float[] tilts = { -32f, 32f };
            foreach (float tilt in tilts)
            {
                Quaternion pq = q * Quaternion.Euler(0f, 0f, tilt);
                Vector3 r = pq * Vector3.right;
                Vector3 u = pq * Vector3.up;
                Vector3 f = pq * Vector3.forward;

                int vIdx = verts.Count;
                Vector3 pBL = origin - r * (width * 0.5f) - u * (width * 0.08f);
                Vector3 pBR = origin + r * (width * 0.5f) - u * (width * 0.08f);
                Vector3 pML = origin - r * (width * 0.55f) + f * (length * 0.52f) + u * (width * 0.12f);
                Vector3 pMR = origin + r * (width * 0.55f) + f * (length * 0.52f) + u * (width * 0.12f);
                Vector3 pTL = origin - r * (width * 0.42f) + f * length - u * (width * 0.06f);
                Vector3 pTR = origin + r * (width * 0.42f) + f * length - u * (width * 0.06f);

                verts.Add(pBL); verts.Add(pBR); verts.Add(pML); verts.Add(pMR); verts.Add(pTL); verts.Add(pTR);
                for (int k = 0; k < 6; k++) norms.Add(u);
                uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f));
                uvs.Add(new Vector2(0f, 0.5f)); uvs.Add(new Vector2(1f, 0.5f));
                uvs.Add(new Vector2(0f, 1f)); uvs.Add(new Vector2(1f, 1f));

                tris.Add(vIdx + 0); tris.Add(vIdx + 2); tris.Add(vIdx + 1);
                tris.Add(vIdx + 1); tris.Add(vIdx + 2); tris.Add(vIdx + 3);
                tris.Add(vIdx + 2); tris.Add(vIdx + 4); tris.Add(vIdx + 3);
                tris.Add(vIdx + 3); tris.Add(vIdx + 4); tris.Add(vIdx + 5);
            }
        }

        private static Vector3 SampleSpline(Vector3[] pts, float t)
        {
            float scaled = Mathf.Clamp01(t) * (pts.Length - 1);
            int i0 = Mathf.Min(pts.Length - 2, Mathf.FloorToInt(scaled));
            return Vector3.Lerp(pts[i0], pts[i0 + 1], scaled - i0);
        }

        private static Mesh SaveMesh(Mesh mesh, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            return AssetDatabase.LoadAssetAtPath<Mesh>(path);
        }

        private static Material LoadOrCreate(string path, Shader sh)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            else m.shader = sh;
            return m;
        }

        private static Texture2D LoadTex(string path) => AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
}
