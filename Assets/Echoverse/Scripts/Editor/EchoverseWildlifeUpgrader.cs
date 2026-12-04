using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Echoverse.EditorTools
{
    /// <summary>
    /// Smoothly welds split flat-shaded vertices, performs weight-preserving 1-level triangle subdivision,
    /// recalculates smooth organic normals, and calibrates matte velvet fur PBR properties on SkinnedMeshRenderers.
    /// </summary>
    public static class EchoverseWildlifeUpgrader
    {
        private const string MeshOutDir = "Assets/Echoverse/Meshes/WildlifeUpgraded";

        public static void UpgradeWildlifeMeshes(GameObject root, string prefabKey, Texture2D coatBump)
        {
            Directory.CreateDirectory(MeshOutDir);
            var smrs = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int rIdx = 0; rIdx < smrs.Length; rIdx++)
            {
                var smr = smrs[rIdx];
                if (smr == null || smr.sharedMesh == null) continue;

                var src = smr.sharedMesh;
                if (src.subMeshCount >= 1 && src.vertexCount > 60 && src.vertexCount < 12000)
                {
                    Mesh upgraded = WeldAndSubdivideSkinned(src, doSubdivide: true);
                    string assetPath = $"{MeshOutDir}/{prefabKey}_SMR{rIdx}.asset";
                    var existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
                    if (existing != null) AssetDatabase.DeleteAsset(assetPath);
                    AssetDatabase.CreateAsset(upgraded, assetPath);
                    smr.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
                }

                // Calibrate realistic velvet fur PBR coat materials (eliminates glossy plastic sheen!)
                foreach (var m in smr.sharedMaterials)
                {
                    if (m == null) continue;
                    if (coatBump != null && m.HasProperty("_BumpMap"))
                    {
                        m.SetTexture("_BumpMap", coatBump);
                        m.SetFloat("_BumpScale", 0.32f);
                        m.EnableKeyword("_NORMALMAP");
                    }
                    if (m.HasProperty("roughnessFactor")) m.SetFloat("roughnessFactor", 1.0f);
                    if (m.HasProperty("metallicFactor")) m.SetFloat("metallicFactor", 0.0f);
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.08f);
                    if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.08f);
                    if (m.HasProperty("_GlossMapScale")) m.SetFloat("_GlossMapScale", 0.0f);
                    if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.0f);
                }
            }
        }

        private struct KeyV3
        {
            public long X, Y, Z;
            public KeyV3(Vector3 v)
            {
                X = Mathf.RoundToInt(v.x * 1000f);
                Y = Mathf.RoundToInt(v.y * 1000f);
                Z = Mathf.RoundToInt(v.z * 1000f);
            }
        }

        private static Mesh WeldAndSubdivideSkinned(Mesh src, bool doSubdivide)
        {
            var srcVerts = src.vertices;
            var srcUvs = src.uv;
            var srcWeights = src.boneWeights;
            var bindposes = src.bindposes;

            bool hasUv = srcUvs != null && srcUvs.Length == srcVerts.Length;
            bool hasBones = srcWeights != null && srcWeights.Length == srcVerts.Length;

            // Step 1: Weld position-coincident flat-shaded split vertices cleanly across all submeshes
            var map = new Dictionary<KeyV3, int>(srcVerts.Length);
            var wVerts = new List<Vector3>(srcVerts.Length);
            var wUvs = new List<Vector2>(srcVerts.Length);
            var wWeights = new List<BoneWeight>(srcVerts.Length);
            var remap = new int[srcVerts.Length];

            for (int i = 0; i < srcVerts.Length; i++)
            {
                var k = new KeyV3(srcVerts[i]);
                if (!map.TryGetValue(k, out int idx))
                {
                    idx = wVerts.Count;
                    map[k] = idx;
                    wVerts.Add(srcVerts[i]);
                    wUvs.Add(hasUv ? srcUvs[i] : Vector2.zero);
                    wWeights.Add(hasBones ? srcWeights[i] : default);
                }
                remap[i] = idx;
            }

            int smCount = Mathf.Max(1, src.subMeshCount);
            var wSubTris = new List<int>[smCount];
            var allWTris = new List<int>();
            for (int sm = 0; sm < smCount; sm++)
            {
                var st = src.GetTriangles(sm);
                wSubTris[sm] = new List<int>(st.Length);
                for (int i = 0; i < st.Length; i++)
                {
                    int mapped = remap[st[i]];
                    wSubTris[sm].Add(mapped);
                    allWTris.Add(mapped);
                }
            }

            // Gentle 1-ring relaxation on welded mesh eliminates angular boxiness while keeping anatomy intact
            var neighbors = new List<int>[wVerts.Count];
            for (int i = 0; i < wVerts.Count; i++) neighbors[i] = new List<int>(6);
            for (int i = 0; i + 2 < allWTris.Count; i += 3)
            {
                int a = allWTris[i], b = allWTris[i + 1], c = allWTris[i + 2];
                if (!neighbors[a].Contains(b)) neighbors[a].Add(b);
                if (!neighbors[a].Contains(c)) neighbors[a].Add(c);
                if (!neighbors[b].Contains(a)) neighbors[b].Add(a);
                if (!neighbors[b].Contains(c)) neighbors[b].Add(c);
                if (!neighbors[c].Contains(a)) neighbors[c].Add(a);
                if (!neighbors[c].Contains(b)) neighbors[c].Add(b);
            }
            var relaxed = new List<Vector3>(wVerts.Count);
            for (int i = 0; i < wVerts.Count; i++)
            {
                var nb = neighbors[i];
                if (nb.Count < 3) { relaxed.Add(wVerts[i]); continue; }
                Vector3 avg = Vector3.zero;
                for (int k = 0; k < nb.Count; k++) avg += wVerts[nb[k]];
                avg /= nb.Count;
                relaxed.Add(Vector3.Lerp(wVerts[i], avg, 0.22f));
            }
            wVerts = relaxed;

            if (!doSubdivide)
            {
                var mSimple = new Mesh { name = src.name + "_Smooth" };
                mSimple.SetVertices(wVerts);
                mSimple.SetUVs(0, wUvs);
                if (hasBones) mSimple.boneWeights = wWeights.ToArray();
                if (bindposes != null && bindposes.Length > 0) mSimple.bindposes = bindposes;
                mSimple.subMeshCount = smCount;
                for (int sm = 0; sm < smCount; sm++) mSimple.SetTriangles(wSubTris[sm], sm);
                mSimple.RecalculateNormals();
                mSimple.RecalculateTangents();
                mSimple.RecalculateBounds();
                return mSimple;
            }

            // Compute initial smooth vertex normals on welded mesh for organic curvature lift
            var baseMesh = new Mesh();
            baseMesh.SetVertices(wVerts);
            baseMesh.SetTriangles(allWTris, 0);
            baseMesh.RecalculateNormals();
            var wNorms = baseMesh.normals;
            UnityEngine.Object.DestroyImmediate(baseMesh);

            // Step 2: Multi-submesh 1-to-4 smooth subdivision preserving bone weights & material slots
            var subVerts = new List<Vector3>(wVerts);
            var subUvs = new List<Vector2>(wUvs);
            var subWeights = new List<BoneWeight>(wWeights);
            var edgeMid = new Dictionary<ulong, int>(allWTris.Count);

            int GetMidpoint(int a, int b)
            {
                int lo = a < b ? a : b;
                int hi = a < b ? b : a;
                ulong key = ((ulong)(uint)lo << 32) | (uint)hi;
                if (edgeMid.TryGetValue(key, out int mIdx)) return mIdx;

                mIdx = subVerts.Count;
                edgeMid[key] = mIdx;

                Vector3 pA = wVerts[a], pB = wVerts[b];
                Vector3 avgN = (wNorms[a] + wNorms[b]).normalized;
                float edgeLen = Vector3.Distance(pA, pB);
                Vector3 midPos = (pA + pB) * 0.5f + avgN * (edgeLen * 0.068f * (1f - Mathf.Max(0f, Vector3.Dot(wNorms[a], wNorms[b]))));

                subVerts.Add(midPos);
                subUvs.Add((wUvs[a] + wUvs[b]) * 0.5f);
                subWeights.Add(hasBones ? BlendWeights(wWeights[a], wWeights[b]) : default);
                return mIdx;
            }

            var outMesh = new Mesh
            {
                name = src.name + "_SubdivSmooth",
                indexFormat = (wVerts.Count + allWTris.Count) > 60000
                    ? UnityEngine.Rendering.IndexFormat.UInt32
                    : UnityEngine.Rendering.IndexFormat.UInt16
            };

            var outSubTris = new List<int>[smCount];
            for (int sm = 0; sm < smCount; sm++)
            {
                var srcList = wSubTris[sm];
                var dstList = new List<int>(srcList.Count * 4);
                for (int i = 0; i + 2 < srcList.Count; i += 3)
                {
                    int i0 = srcList[i];
                    int i1 = srcList[i + 1];
                    int i2 = srcList[i + 2];
                    if (i0 == i1 || i1 == i2 || i2 == i0) continue;

                    int m01 = GetMidpoint(i0, i1);
                    int m12 = GetMidpoint(i1, i2);
                    int m20 = GetMidpoint(i2, i0);

                    dstList.Add(i0); dstList.Add(m01); dstList.Add(m20);
                    dstList.Add(m01); dstList.Add(i1); dstList.Add(m12);
                    dstList.Add(m20); dstList.Add(m12); dstList.Add(i2);
                    dstList.Add(m01); dstList.Add(m12); dstList.Add(m20);
                }
                outSubTris[sm] = dstList;
            }

            outMesh.SetVertices(subVerts);
            outMesh.SetUVs(0, subUvs);
            if (hasBones) outMesh.boneWeights = subWeights.ToArray();
            if (bindposes != null && bindposes.Length > 0) outMesh.bindposes = bindposes;
            outMesh.subMeshCount = smCount;
            for (int sm = 0; sm < smCount; sm++) outMesh.SetTriangles(outSubTris[sm], sm);
            outMesh.RecalculateNormals();
            outMesh.RecalculateTangents();
            outMesh.RecalculateBounds();
            return outMesh;
        }

        private static BoneWeight BlendWeights(BoneWeight a, BoneWeight b)
        {
            var accum = new Dictionary<int, float>(8);
            void Add(int bone, float w)
            {
                if (w <= 0f) return;
                accum[bone] = accum.TryGetValue(bone, out float cur) ? cur + w : w;
            }
            Add(a.boneIndex0, a.weight0 * 0.5f); Add(a.boneIndex1, a.weight1 * 0.5f); Add(a.boneIndex2, a.weight2 * 0.5f); Add(a.boneIndex3, a.weight3 * 0.5f);
            Add(b.boneIndex0, b.weight0 * 0.5f); Add(b.boneIndex1, b.weight1 * 0.5f); Add(b.boneIndex2, b.weight2 * 0.5f); Add(b.boneIndex3, b.weight3 * 0.5f);

            var sorted = new List<KeyValuePair<int, float>>(accum);
            sorted.Sort((x, y) => y.Value.CompareTo(x.Value));
            BoneWeight res = default;
            float sum = 0f;
            int cnt = Mathf.Min(4, sorted.Count);
            for (int i = 0; i < cnt; i++) sum += sorted[i].Value;
            if (sum <= 0.0001f) return a;
            if (cnt > 0) { res.boneIndex0 = sorted[0].Key; res.weight0 = sorted[0].Value / sum; }
            if (cnt > 1) { res.boneIndex1 = sorted[1].Key; res.weight1 = sorted[1].Value / sum; }
            if (cnt > 2) { res.boneIndex2 = sorted[2].Key; res.weight2 = sorted[2].Value / sum; }
            if (cnt > 3) { res.boneIndex3 = sorted[3].Key; res.weight3 = sorted[3].Value / sum; }
            return res;
        }
    }
}
