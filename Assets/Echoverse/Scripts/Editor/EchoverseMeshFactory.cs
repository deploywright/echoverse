using System;
using System.Collections.Generic;
using Echoverse.Environment;
using UnityEngine;

namespace Echoverse.EditorTools
{
    public static class EchoverseMeshFactory
    {
        public static Mesh BuildLandscapeMesh(int resolution = 192)
        {
            float size = TerrainTopology.WorldSize;
            float half = TerrainTopology.HalfWorld;
            int vertsPerSide = resolution + 1;
            int vertCount = vertsPerSide * vertsPerSide;

            var vertices = new Vector3[vertCount];
            var normals = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var colors = new Color[vertCount];
            var indices = new int[resolution * resolution * 6];

            const float eps = 0.25f;
            for (int z = 0; z < vertsPerSide; z++)
            {
                float tz = z / (float)resolution;
                float wz = -half + tz * size;
                for (int x = 0; x < vertsPerSide; x++)
                {
                    float tx = x / (float)resolution;
                    float wx = -half + tx * size;
                    int idx = z * vertsPerSide + x;

                    float h = TerrainTopology.SampleHeight(wx, wz);
                    vertices[idx] = new Vector3(wx, h, wz);
                    uvs[idx] = new Vector2(tx, tz);

                    float hL = TerrainTopology.SampleHeight(wx - eps, wz);
                    float hR = TerrainTopology.SampleHeight(wx + eps, wz);
                    float hD = TerrainTopology.SampleHeight(wx, wz - eps);
                    float hU = TerrainTopology.SampleHeight(wx, wz + eps);
                    normals[idx] = new Vector3(hL - hR, 2f * eps, hD - hU).normalized;

                    float rut = TerrainTopology.GetRoadRutFactor(wx, wz);
                    float forestNoise = Mathf.PerlinNoise(wx * 0.11f + 7f, wz * 0.11f + 31f);
                    float forestBand = TerrainTopology.SmoothRange(-2f, 4f, wz) * (1f - TerrainTopology.SmoothRange(14f, 22f, wz));
                    float forest = Mathf.Clamp01(forestBand * (0.45f + 0.55f * forestNoise));
                    float shoulder = TerrainTopology.GetRoadShoulderMask(wx, wz);
                    colors[idx] = new Color(rut, forest, shoulder, 1f);
                }
            }

            int tri = 0;
            for (int z = 0; z < resolution; z++)
            {
                for (int x = 0; x < resolution; x++)
                {
                    int bl = z * vertsPerSide + x;
                    int br = bl + 1;
                    int tl = bl + vertsPerSide;
                    int tr = tl + 1;

                    indices[tri++] = bl;
                    indices[tri++] = tl;
                    indices[tri++] = tr;

                    indices[tri++] = bl;
                    indices[tri++] = tr;
                    indices[tri++] = br;
                }
            }

            var mesh = new Mesh
            {
                name = "EchoverseLandscape",
                indexFormat = UnityEngine.Rendering.IndexFormat.UInt32
            };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = indices;
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static void BuildTerrainControlTextures(int texSize, out Texture2D controlTex, out Texture2D zoneTex)
        {
            controlTex = new Texture2D(texSize, texSize, TextureFormat.RGBA32, mipChain: true, linear: true)
            {
                name = "EchoverseControlTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            zoneTex = new Texture2D(texSize, texSize, TextureFormat.RGBA32, mipChain: true, linear: true)
            {
                name = "EchoverseZoneTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var ctrlPixels = new Color[texSize * texSize];
            var zonePixels = new Color[texSize * texSize];
            float size = TerrainTopology.WorldSize;
            float half = TerrainTopology.HalfWorld;

            for (int py = 0; py < texSize; py++)
            {
                float tz = (py + 0.5f) / texSize;
                float wz = -half + tz * size;
                for (int px = 0; px < texSize; px++)
                {
                    float tx = (px + 0.5f) / texSize;
                    float wx = -half + tx * size;
                    int idx = py * texSize + px;

                    float road = TerrainTopology.GetRoadMask(wx, wz);
                    float channel = TerrainTopology.GetChannelMask(wx, wz);
                    float river = TerrainTopology.GetRiverMask(wx, wz);

                    ctrlPixels[idx] = new Color(road, channel, river, 1f);

                    TerrainTopology.GetZoneWeights(wx, wz, out float w0, out float w1, out float w2, out float _, out float _);
                    zonePixels[idx] = new Color(w0, w1, w2, 1f);
                }
            }

            controlTex.SetPixels(ctrlPixels);
            controlTex.Apply(true, false);
            zoneTex.SetPixels(zonePixels);
            zoneTex.Apply(true, false);
        }

        public static Mesh BuildRiverWaterMesh(int segX = 96, int segZ = 14)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float halfW = TerrainTopology.HalfWorld;
            float riverWidth = 14.5f;

            for (int iz = 0; iz <= segZ; iz++)
            {
                float vz = iz / (float)segZ;
                float offsetZ = (vz - 0.5f) * riverWidth;
                for (int ix = 0; ix <= segX; ix++)
                {
                    float vx = ix / (float)segX;
                    float wx = Mathf.Lerp(-halfW, halfW, vx);
                    float wz = TerrainTopology.RiverCenterZ(wx) + offsetZ;
                    verts.Add(new Vector3(wx, 0f, wz));
                    uvs.Add(new Vector2(vx * 6f, vz));
                }
            }

            int stride = segX + 1;
            for (int iz = 0; iz < segZ; iz++)
            {
                for (int ix = 0; ix < segX; ix++)
                {
                    int bl = iz * stride + ix;
                    int br = bl + 1;
                    int tl = bl + stride;
                    int tr = tl + 1;

                    tris.Add(bl); tris.Add(tl); tris.Add(tr);
                    tris.Add(bl); tris.Add(tr); tris.Add(br);
                }
            }

            var mesh = new Mesh { name = "EchoverseRiverWater" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh BuildChannelWaterMesh(int segLength = 64, int segWidth = 6)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float zStart = 5.8f;
            float zEnd = -14.8f;
            float halfChannelW = 2.05f;

            for (int il = 0; il <= segLength; il++)
            {
                float t = il / (float)segLength;
                float wz = Mathf.Lerp(zStart, zEnd, t);
                float cx = TerrainTopology.ChannelCenterX(wz);
                // Match graded slope of channel bed so water flows downhill smoothly
                float baseY = Mathf.Lerp(1.85f, -0.05f, t);

                for (int iw = 0; iw <= segWidth; iw++)
                {
                    float wt = iw / (float)segWidth;
                    float wx = cx + (wt - 0.5f) * (halfChannelW * 2f);
                    verts.Add(new Vector3(wx, baseY, wz));
                    uvs.Add(new Vector2(wt, t * 5f));
                }
            }

            int stride = segWidth + 1;
            for (int il = 0; il < segLength; il++)
            {
                for (int iw = 0; iw < segWidth; iw++)
                {
                    int bl = il * stride + iw;
                    int br = bl + 1;
                    int tl = bl + stride;
                    int tr = tl + 1;

                    // Ensure upward normal
                    tris.Add(bl); tris.Add(br); tris.Add(tr);
                    tris.Add(bl); tris.Add(tr); tris.Add(tl);
                }
            }

            var mesh = new Mesh { name = "EchoverseChannelWater" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh BuildRoadFloodWaterMesh(int segX = 64, int segZ = 18)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float xMin = -18.5f;
            float xMax = 15.5f;
            float floodWidth = 9.4f;

            for (int iz = 0; iz <= segZ; iz++)
            {
                float vz = iz / (float)segZ;
                float offsetZ = (vz - 0.5f) * floodWidth;
                for (int ix = 0; ix <= segX; ix++)
                {
                    float vx = ix / (float)segX;
                    float wx = Mathf.Lerp(xMin, xMax, vx);
                    float wz = TerrainTopology.RoadCenterZ(wx) + offsetZ;
                    verts.Add(new Vector3(wx, 0f, wz));
                    uvs.Add(new Vector2(vx * 4f, vz * 1.4f));
                }
            }

            int stride = segX + 1;
            for (int iz = 0; iz < segZ; iz++)
            {
                for (int ix = 0; ix < segX; ix++)
                {
                    int bl = iz * stride + ix;
                    int br = bl + 1;
                    int tl = bl + stride;
                    int tr = tl + 1;

                    tris.Add(bl); tris.Add(tl); tris.Add(tr);
                    tris.Add(bl); tris.Add(tr); tris.Add(br);
                }
            }

            var mesh = new Mesh { name = "RoadFloodWaterMesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static void BuildPineTreeMeshes(out Mesh trunkMesh, out Mesh canopyMesh)
        {
            var trunkCombines = new List<CombineInstance>();
            // Slightly leaning organic pine trunk with root flare
            trunkCombines.Add(MakeTaperedBranch(new Vector3(0f, -0.15f, 0f), new Vector3(0.02f, 0.9f, -0.01f), 0.36f, 0.24f, 10, 3));
            trunkCombines.Add(MakeTaperedBranch(new Vector3(0.02f, 0.85f, -0.01f), new Vector3(0.09f, 4.45f, 0.06f), 0.24f, 0.05f, 9, 7));
            trunkCombines.Add(MakeTaperedBranch(new Vector3(0.02f, 1.35f, 0f), new Vector3(0.72f, 1.55f, 0.24f), 0.075f, 0.02f, 6, 3));
            trunkCombines.Add(MakeTaperedBranch(new Vector3(0.03f, 1.85f, 0f), new Vector3(-0.62f, 2.05f, -0.28f), 0.07f, 0.02f, 6, 3));
            trunkCombines.Add(MakeTaperedBranch(new Vector3(0.04f, 2.40f, 0.02f), new Vector3(0.24f, 2.65f, -0.58f), 0.06f, 0.018f, 6, 3));
            trunkMesh = CombineToMesh(trunkCombines, "PineTrunkMesh");

            var canopyCombines = new List<CombineInstance>();
            float[] heights = { 1.35f, 1.98f, 2.58f, 3.16f, 3.70f, 4.18f, 4.60f };
            float[] radii = { 1.65f, 1.44f, 1.24f, 1.02f, 0.80f, 0.56f, 0.34f };
            float[] tierHeights = { 1.18f, 1.08f, 0.98f, 0.88f, 0.80f, 0.72f, 0.65f };

            for (int i = 0; i < heights.Length; i++)
            {
                var tier = MakeSculptedPineTier(radii[i], tierHeights[i], 14, seed: i * 23 + 7);
                float ox = Mathf.Sin(i * 1.9f) * 0.06f;
                float oz = Mathf.Cos(i * 2.3f) * 0.06f;
                var m = Matrix4x4.TRS(
                    new Vector3(ox, heights[i], oz),
                    Quaternion.Euler(Mathf.Sin(i * 1.7f) * 2.5f, i * 31f, Mathf.Cos(i * 1.3f) * 2.5f),
                    Vector3.one);
                canopyCombines.Add(new CombineInstance { mesh = tier, transform = m });
            }
            canopyMesh = CombineToMesh(canopyCombines, "PineCanopyMesh");
            BakeFoliageVertexColors(canopyMesh, 1.25f, 5.25f);
        }

        public static void BuildDeciduousTreeMeshes(out Mesh trunkMesh, out Mesh canopyMesh)
        {
            var trunkCombines = new List<CombineInstance>();
            trunkCombines.Add(MakeTaperedBranch(new Vector3(0f, -0.15f, 0f), new Vector3(0.04f, 1.10f, -0.02f), 0.42f, 0.28f, 10, 3));
            trunkCombines.Add(MakeTaperedBranch(new Vector3(0.04f, 1.05f, -0.02f), new Vector3(0.08f, 2.40f, -0.04f), 0.28f, 0.16f, 9, 4));
            trunkCombines.Add(MakeTaperedBranch(new Vector3(0.06f, 1.95f, -0.02f), new Vector3(1.05f, 3.15f, 0.52f), 0.14f, 0.045f, 7, 4));
            trunkCombines.Add(MakeTaperedBranch(new Vector3(0.05f, 2.05f, -0.03f), new Vector3(-0.98f, 3.25f, 0.34f), 0.13f, 0.042f, 7, 4));
            trunkCombines.Add(MakeTaperedBranch(new Vector3(0.06f, 2.15f, -0.04f), new Vector3(-0.18f, 3.45f, -0.95f), 0.12f, 0.04f, 7, 4));
            trunkCombines.Add(MakeTaperedBranch(new Vector3(0.08f, 2.30f, -0.03f), new Vector3(0.32f, 3.85f, -0.22f), 0.11f, 0.038f, 6, 3));
            trunkCombines.Add(MakeTaperedBranch(new Vector3(0.55f, 2.55f, 0.26f), new Vector3(1.22f, 2.95f, -0.25f), 0.07f, 0.022f, 5, 3));
            trunkCombines.Add(MakeTaperedBranch(new Vector3(-0.48f, 2.65f, 0.16f), new Vector3(-1.18f, 3.05f, -0.40f), 0.07f, 0.022f, 5, 3));
            trunkMesh = CombineToMesh(trunkCombines, "DeciduousTrunkMesh");

            var canopyCombines = new List<CombineInstance>();
            Vector3[] lobeCenters =
            {
                new Vector3(0.05f, 3.65f, 0.02f),
                new Vector3(1.08f, 3.22f, 0.54f),
                new Vector3(-1.02f, 3.30f, 0.36f),
                new Vector3(-0.22f, 3.45f, -1.02f),
                new Vector3(0.24f, 4.38f, 0.12f),
                new Vector3(1.18f, 2.95f, -0.38f),
                new Vector3(-1.12f, 3.02f, -0.52f),
                new Vector3(0.45f, 3.92f, 0.85f),
                new Vector3(-0.55f, 4.02f, 0.72f),
                new Vector3(0.62f, 3.88f, -0.68f),
                new Vector3(-0.48f, 4.18f, -0.45f),
                new Vector3(-0.08f, 4.65f, -0.10f)
            };
            Vector3[] lobeScales =
            {
                new Vector3(1.42f, 1.08f, 1.38f),
                new Vector3(1.12f, 0.86f, 1.05f),
                new Vector3(1.10f, 0.90f, 1.08f),
                new Vector3(1.06f, 0.84f, 1.02f),
                new Vector3(1.08f, 0.88f, 1.05f),
                new Vector3(0.88f, 0.72f, 0.85f),
                new Vector3(0.86f, 0.74f, 0.88f),
                new Vector3(0.92f, 0.76f, 0.90f),
                new Vector3(0.88f, 0.75f, 0.86f),
                new Vector3(0.84f, 0.72f, 0.88f),
                new Vector3(0.82f, 0.70f, 0.82f),
                new Vector3(0.76f, 0.65f, 0.78f)
            };

            for (int i = 0; i < lobeCenters.Length; i++)
            {
                var lobe = MakeOrganicDisplacedIcoSphere(2, 0.24f, 2.65f, seed: 100 + i * 31);
                var m = Matrix4x4.TRS(lobeCenters[i], Quaternion.Euler(i * 17f, i * 53f, i * 9f), lobeScales[i]);
                canopyCombines.Add(new CombineInstance { mesh = lobe, transform = m });
            }

            canopyMesh = CombineToMesh(canopyCombines, "DeciduousCanopyMesh");
            BakeFoliageVertexColors(canopyMesh, 2.1f, 5.4f);
        }

        public static void BuildAlderTreeMeshes(out Mesh trunkMesh, out Mesh canopyMesh)
        {
            var trunkCombines = new List<CombineInstance>();
            // Slender twin-forked woodland alder / birch
            trunkCombines.Add(MakeTaperedBranch(new Vector3(0f, -0.12f, 0f), new Vector3(0.14f, 2.55f, 0.08f), 0.22f, 0.09f, 8, 5));
            trunkCombines.Add(MakeTaperedBranch(new Vector3(0.10f, 1.65f, 0.05f), new Vector3(-0.62f, 3.65f, -0.28f), 0.11f, 0.032f, 7, 4));
            trunkCombines.Add(MakeTaperedBranch(new Vector3(0.14f, 2.45f, 0.08f), new Vector3(0.68f, 4.25f, 0.36f), 0.095f, 0.028f, 7, 4));
            trunkCombines.Add(MakeTaperedBranch(new Vector3(0.12f, 2.30f, 0.06f), new Vector3(-0.12f, 4.55f, 0.42f), 0.085f, 0.024f, 6, 4));
            trunkMesh = CombineToMesh(trunkCombines, "AlderTrunkMesh");

            var canopyCombines = new List<CombineInstance>();
            Vector3[] centers =
            {
                new Vector3(0.65f, 4.15f, 0.34f),
                new Vector3(-0.58f, 3.62f, -0.26f),
                new Vector3(-0.10f, 4.62f, 0.38f),
                new Vector3(0.24f, 4.88f, -0.08f),
                new Vector3(-0.38f, 4.20f, 0.18f),
                new Vector3(0.42f, 3.55f, -0.35f),
                new Vector3(-0.04f, 3.30f, 0.58f),
                new Vector3(0.12f, 5.25f, 0.14f)
            };
            Vector3[] scales =
            {
                new Vector3(0.95f, 0.85f, 0.92f),
                new Vector3(0.92f, 0.82f, 0.88f),
                new Vector3(0.88f, 0.90f, 0.86f),
                new Vector3(0.82f, 0.88f, 0.80f),
                new Vector3(0.78f, 0.72f, 0.82f),
                new Vector3(0.76f, 0.70f, 0.76f),
                new Vector3(0.74f, 0.68f, 0.78f),
                new Vector3(0.66f, 0.74f, 0.66f)
            };

            for (int i = 0; i < centers.Length; i++)
            {
                var lobe = MakeOrganicDisplacedIcoSphere(2, 0.25f, 2.8f, seed: 310 + i * 37);
                var m = Matrix4x4.TRS(centers[i], Quaternion.Euler(i * 19f, i * 67f, i * 11f), scales[i]);
                canopyCombines.Add(new CombineInstance { mesh = lobe, transform = m });
            }

            canopyMesh = CombineToMesh(canopyCombines, "AlderCanopyMesh");
            BakeFoliageVertexColors(canopyMesh, 2.4f, 5.8f);
        }

        public static Mesh BuildBushMesh(int seed = 401)
        {
            var combines = new List<CombineInstance>();
            var rng = new System.Random(seed);
            for (int i = 0; i < 6; i++)
            {
                float a = (i / 6f) * Mathf.PI * 2f + (float)rng.NextDouble() * 0.5f;
                float r = i == 0 ? 0.05f : 0.34f + (float)rng.NextDouble() * 0.20f;
                float y = i == 0 ? 0.44f : 0.26f + (float)rng.NextDouble() * 0.18f;
                var lobe = MakeOrganicDisplacedIcoSphere(2, 0.24f, 2.7f, seed + i * 19);
                float sx = (i == 0 ? 0.62f : 0.45f) + (float)rng.NextDouble() * 0.16f;
                float sy = (i == 0 ? 0.48f : 0.36f) + (float)rng.NextDouble() * 0.12f;
                var m = Matrix4x4.TRS(
                    new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r),
                    Quaternion.Euler((float)rng.NextDouble() * 35f, (float)rng.NextDouble() * 360f, 0f),
                    new Vector3(sx, sy, sx * 0.92f));
                combines.Add(new CombineInstance { mesh = lobe, transform = m });
            }
            var mesh = CombineToMesh(combines, "BushMesh");
            BakeFoliageVertexColors(mesh, 0.05f, 0.95f);
            return mesh;
        }

        public static Mesh BuildBeveledPlankMesh()
        {
            // Unit chamfered timber beam/plank (-0.5..+0.5) with smooth UVs for wood grain texture
            var m = new Mesh { name = "BeveledPlankMesh" };
            const float b = 0.06f; // bevel inset
            Vector3[] v =
            {
                // Top face (beveled)
                new Vector3(-0.5f + b,  0.5f, -0.5f + b),
                new Vector3( 0.5f - b,  0.5f, -0.5f + b),
                new Vector3( 0.5f - b,  0.5f,  0.5f - b),
                new Vector3(-0.5f + b,  0.5f,  0.5f - b),
                // Upper outer ring
                new Vector3(-0.5f,  0.5f - b, -0.5f),
                new Vector3( 0.5f,  0.5f - b, -0.5f),
                new Vector3( 0.5f,  0.5f - b,  0.5f),
                new Vector3(-0.5f,  0.5f - b,  0.5f),
                // Bottom outer ring
                new Vector3(-0.5f, -0.5f, -0.5f),
                new Vector3( 0.5f, -0.5f, -0.5f),
                new Vector3( 0.5f, -0.5f,  0.5f),
                new Vector3(-0.5f, -0.5f,  0.5f),
            };
            Vector2[] uv =
            {
                new Vector2(0.05f, 0.05f), new Vector2(0.95f, 0.05f), new Vector2(0.95f, 0.95f), new Vector2(0.05f, 0.95f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            };
            int[] tris =
            {
                // Top
                0, 3, 2, 0, 2, 1,
                // Top bevel skirt
                4, 0, 1, 4, 1, 5,
                5, 1, 2, 5, 2, 6,
                6, 2, 3, 6, 3, 7,
                7, 3, 0, 7, 0, 4,
                // Sides
                8, 4, 5, 8, 5, 9,
                9, 5, 6, 9, 6, 10,
                10, 6, 7, 10, 7, 11,
                11, 7, 4, 11, 4, 8,
                // Bottom
                8, 9, 10, 8, 10, 11
            };
            m.vertices = v;
            m.uv = uv;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        public static Mesh BuildRockMesh(int seed, Vector3 baseScale)
        {
            var mesh = MakeOrganicDisplacedIcoSphere(2, 0.28f, 1.7f, seed);
            var verts = mesh.vertices;
            var rng = new System.Random(seed);
            for (int c = 0; c < 4; c++)
            {
                Vector3 planeN = new Vector3((float)rng.NextDouble() * 2f - 1f, (float)rng.NextDouble() * 0.8f + 0.1f, (float)rng.NextDouble() * 2f - 1f).normalized;
                float planeD = 0.62f + (float)rng.NextDouble() * 0.20f;
                for (int i = 0; i < verts.Length; i++)
                {
                    float d = Vector3.Dot(verts[i], planeN);
                    if (d > planeD)
                    {
                        verts[i] -= planeN * ((d - planeD) * 0.72f);
                    }
                }
            }

            for (int i = 0; i < verts.Length; i++)
            {
                verts[i] = Vector3.Scale(verts[i], baseScale);
            }

            mesh.vertices = verts;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.name = $"Rock_{seed}";
            return mesh;
        }

        public static Mesh BuildGrassClusterMesh(int blades = 7, float height = 0.52f, float width = 0.09f)
        {
            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var tris = new List<int>();
            var rng = new System.Random(777);

            for (int b = 0; b < blades; b++)
            {
                float angle = (b / (float)blades) * Mathf.PI * 2f + (float)rng.NextDouble() * 0.45f;
                float radial = (float)rng.NextDouble() * 0.24f;
                Vector3 root = new Vector3(Mathf.Cos(angle) * radial, 0f, Mathf.Sin(angle) * radial);
                Vector3 outDir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 side = new Vector3(-outDir.z, 0f, outDir.x);

                float bladeH = height * (0.72f + (float)rng.NextDouble() * 0.48f);
                float lean = 0.18f + (float)rng.NextDouble() * 0.18f;

                int baseIdx = verts.Count;
                const int segs = 3;
                for (int s = 0; s <= segs; s++)
                {
                    float t = s / (float)segs;
                    float w = width * (1f - t * 0.92f);
                    Vector3 center = root + Vector3.up * (bladeH * t) + outDir * (lean * t * t);
                    verts.Add(center - side * w);
                    verts.Add(center + side * w);
                    Color col = new Color(t, t, 0f, 1f);
                    colors.Add(col);
                    colors.Add(col);
                }

                for (int s = 0; s < segs; s++)
                {
                    int i0 = baseIdx + s * 2;
                    int i1 = i0 + 1;
                    int i2 = i0 + 2;
                    int i3 = i0 + 3;
                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                }
            }

            var mesh = new Mesh { name = "GrassCluster" };
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh BuildDebrisLogMesh()
        {
            var combines = new List<CombineInstance>();
            combines.Add(MakeTaperedBranch(new Vector3(-1.35f, 0.16f, -0.15f), new Vector3(1.35f, 0.20f, 0.18f), 0.17f, 0.12f, 8, 5));
            combines.Add(MakeTaperedBranch(new Vector3(-0.35f, 0.18f, 0.05f), new Vector3(0.45f, 0.56f, 0.62f), 0.09f, 0.03f, 6, 3));
            combines.Add(MakeTaperedBranch(new Vector3(0.20f, 0.18f, -0.08f), new Vector3(0.85f, 0.45f, -0.58f), 0.08f, 0.025f, 6, 3));
            combines.Add(MakeTaperedBranch(new Vector3(-0.75f, 0.14f, 0.25f), new Vector3(0.65f, 0.22f, 0.42f), 0.12f, 0.08f, 7, 4));
            return CombineToMesh(combines, "DebrisLogCluster");
        }

        private static CombineInstance MakeTaperedBranch(Vector3 start, Vector3 end, float rStart, float rEnd, int radialSegs, int lengthSegs)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            Vector3 dir = (end - start).normalized;
            Vector3 upRef = Mathf.Abs(Vector3.Dot(dir, Vector3.up)) > 0.9f ? Vector3.right : Vector3.up;
            Vector3 tangent = Vector3.Cross(dir, upRef).normalized;
            Vector3 bitangent = Vector3.Cross(dir, tangent).normalized;

            for (int y = 0; y <= lengthSegs; y++)
            {
                float t = y / (float)lengthSegs;
                float r = Mathf.Lerp(rStart, rEnd, t) * (1f + 0.05f * Mathf.Sin(t * Mathf.PI * 3f));
                Vector3 center = Vector3.Lerp(start, end, t) + tangent * (Mathf.Sin(t * Mathf.PI) * 0.06f);

                for (int x = 0; x <= radialSegs; x++)
                {
                    float a = (x / (float)radialSegs) * Mathf.PI * 2f;
                    Vector3 offset = (tangent * Mathf.Cos(a) + bitangent * Mathf.Sin(a)) * r;
                    verts.Add(center + offset);
                    uvs.Add(new Vector2(x / (float)radialSegs, t));
                }
            }

            int stride = radialSegs + 1;
            for (int y = 0; y < lengthSegs; y++)
            {
                for (int x = 0; x < radialSegs; x++)
                {
                    int bl = y * stride + x;
                    int br = bl + 1;
                    int tl = bl + stride;
                    int tr = tl + 1;

                    tris.Add(bl); tris.Add(tl); tris.Add(tr);
                    tris.Add(bl); tris.Add(tr); tris.Add(br);
                }
            }

            var m = new Mesh();
            m.SetVertices(verts);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            return new CombineInstance { mesh = m, transform = Matrix4x4.identity };
        }

        private static Mesh MakeSculptedPineTier(float radius, float height, int radialSegs, int seed)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var rng = new System.Random(seed);

            // Bottom rim, mid skirt, apex
            int rings = 3;
            for (int r = 0; r < rings; r++)
            {
                float rt = r / (float)(rings - 1);
                float ringY = rt * height;
                float ringR = Mathf.Lerp(radius, 0.08f, Mathf.Pow(rt, 0.85f));
                for (int s = 0; s <= radialSegs; s++)
                {
                    float a = (s / (float)radialSegs) * Mathf.PI * 2f;
                    float flute = 1f + 0.18f * Mathf.Sin(a * 5f + seed) + (float)(rng.NextDouble() - 0.5) * 0.08f;
                    float yDrop = (r == 0) ? -0.14f * Mathf.Abs(Mathf.Sin(a * 5f + seed)) : 0f;
                    verts.Add(new Vector3(Mathf.Cos(a) * ringR * flute, ringY + yDrop, Mathf.Sin(a) * ringR * flute));
                }
            }

            int centerBottomIdx = verts.Count;
            verts.Add(new Vector3(0f, 0.05f, 0f));

            int stride = radialSegs + 1;
            for (int r = 0; r < rings - 1; r++)
            {
                for (int s = 0; s < radialSegs; s++)
                {
                    int bl = r * stride + s;
                    int br = bl + 1;
                    int tl = bl + stride;
                    int tr = tl + 1;
                    tris.Add(bl); tris.Add(tl); tris.Add(tr);
                    tris.Add(bl); tris.Add(tr); tris.Add(br);
                }
            }

            // Cap bottom skirt
            for (int s = 0; s < radialSegs; s++)
            {
                tris.Add(centerBottomIdx);
                tris.Add(s);
                tris.Add(s + 1);
            }

            var mesh = new Mesh();
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            return mesh;
        }

        private static Mesh MakeOrganicDisplacedIcoSphere(int subdivisions, float displacementAmp, float noiseFreq, int seed)
        {
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var verts = new List<Vector3>
            {
                new Vector3(-1, t, 0).normalized, new Vector3(1, t, 0).normalized,
                new Vector3(-1, -t, 0).normalized, new Vector3(1, -t, 0).normalized,
                new Vector3(0, -1, t).normalized, new Vector3(0, 1, t).normalized,
                new Vector3(0, -1, -t).normalized, new Vector3(0, 1, -t).normalized,
                new Vector3(t, 0, -1).normalized, new Vector3(t, 0, 1).normalized,
                new Vector3(-t, 0, -1).normalized, new Vector3(-t, 0, 1).normalized
            };

            var tris = new List<int>
            {
                0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11,
                1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9,
                4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
            };

            var midCache = new Dictionary<long, int>();
            int GetMid(int i1, int i2)
            {
                long key = i1 < i2 ? ((long)i1 << 32) + i2 : ((long)i2 << 32) + i1;
                if (midCache.TryGetValue(key, out int cached)) return cached;
                Vector3 mid = ((verts[i1] + verts[i2]) * 0.5f).normalized;
                int idx = verts.Count;
                verts.Add(mid);
                midCache[key] = idx;
                return idx;
            }

            for (int s = 0; s < subdivisions; s++)
            {
                var nextTris = new List<int>(tris.Count * 4);
                for (int i = 0; i < tris.Count; i += 3)
                {
                    int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                    int ab = GetMid(a, b);
                    int bc = GetMid(b, c);
                    int ca = GetMid(c, a);
                    nextTris.Add(a); nextTris.Add(ab); nextTris.Add(ca);
                    nextTris.Add(b); nextTris.Add(bc); nextTris.Add(ab);
                    nextTris.Add(c); nextTris.Add(ca); nextTris.Add(bc);
                    nextTris.Add(ab); nextTris.Add(bc); nextTris.Add(ca);
                }
                tris = nextTris;
            }

            float off = seed * 3.17f;
            for (int i = 0; i < verts.Count; i++)
            {
                Vector3 v = verts[i];
                float n = Mathf.PerlinNoise(v.x * noiseFreq + off, v.y * noiseFreq + v.z * noiseFreq + off);
                verts[i] = v * (1f + (n - 0.5f) * 2f * displacementAmp);
            }

            var mesh = new Mesh();
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            return mesh;
        }

        private static Mesh CombineToMesh(List<CombineInstance> combines, string name)
        {
            var mesh = new Mesh { name = name };
            mesh.CombineMeshes(combines.ToArray(), true, true);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void BakeFoliageVertexColors(Mesh mesh, float minY, float maxY)
        {
            var verts = mesh.vertices;
            var cols = new Color[verts.Length];
            float span = Mathf.Max(0.1f, maxY - minY);
            for (int i = 0; i < verts.Length; i++)
            {
                float hNorm = Mathf.Clamp01((verts[i].y - minY) / span);
                float radial = Mathf.Clamp01(new Vector2(verts[i].x, verts[i].z).magnitude / 1.8f);
                cols[i] = new Color(hNorm, Mathf.Clamp01(hNorm * 0.7f + radial * 0.35f), 0f, 1f);
            }
            mesh.colors = cols;
        }
    }
}
