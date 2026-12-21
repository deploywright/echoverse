using System.Collections.Generic;
using Echoverse.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace Echoverse.Systems
{
    /// <summary>
    /// High-density chunked GPU-instanced 3D meadow grass, forest understory, and riverbank tuft renderer.
    /// Scatters 50,000+ wind-reactive grass clumps across valid valley biomes while skipping roads,
    /// water beds, steep bedrock cliffs, and cobbled village courtyards.
    /// </summary>
    public sealed class ValleyGrassInstancer : MonoBehaviour
    {
        public Mesh grassClumpMesh;
        public Material meadowGrassMaterial;
        public int targetGrassClumps = 54000;

        private struct GrassChunk
        {
            public Vector3 Center;
            public Matrix4x4[] AllMatrices;
            public int Count;
        }

        private readonly List<GrassChunk> _chunks = new List<GrassChunk>();
        private readonly Matrix4x4[] _scratchBatch = new Matrix4x4[1023];
        private Camera _cachedCam;

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
        }

        private void Start()
        {
            if (grassClumpMesh == null || meadowGrassMaterial == null) return;
            meadowGrassMaterial.enableInstancing = true;
            BuildGrassChunks();
        }

        private void BuildGrassChunks()
        {
            _chunks.Clear();
            const float cellSize = 32f;
            var bins = new Dictionary<Vector2Int, List<Matrix4x4>>();
            var rand = new System.Random(20261203);

            int attempts = targetGrassClumps * 3;
            int placed = 0;

            for (int i = 0; i < attempts && placed < targetGrassClumps; i++)
            {
                // Concentrate dense clumps in Valley Bowl [-215..+215, -215..+110]
                float x = Mathf.Lerp(-215f, 215f, (float)rand.NextDouble());
                float z = Mathf.Lerp(-215f, 118f, (float)rand.NextDouble());

                if (WorldTopology.IsInRiverOrLakeWater(x, z, out _)) continue;
                if (WorldTopology.GetRoadDistance(x, z) < 2.6f) continue;
                if (Mathf.Abs(z+159)<10 && Mathf.Abs(x+122)<15 ||
                    Mathf.Abs(z+124)<10 && Mathf.Abs(x-109)<15) continue;
                if (Vector2.Distance(new Vector2(x, z), WorldTopology.SettlementCenter) < 25f) continue;

                float y = WorldTopology.SampleHeight(x, z);
                if (y > 46f) continue; // Above alpine grass line

                float hL = WorldTopology.SampleHeight(x - 1.5f, z);
                float hR = WorldTopology.SampleHeight(x + 1.5f, z);
                float hD = WorldTopology.SampleHeight(x, z - 1.5f);
                float hU = WorldTopology.SampleHeight(x, z + 1.5f);
                Vector3 normal = new Vector3(hL - hR, 3.0f, hD - hU).normalized;
                if (normal.y < 0.86f) continue; // Avoid rocky cliff walls

                // Organic clustered meadow swaths (avoid isolated polka-dot tufts on bare ground)
                float meadowBias = x > 18f ? 0.96f : (x < -55f ? 0.76f : 0.88f);
                float patchMacro = Mathf.PerlinNoise(x * 0.028f + 2.3f, z * 0.028f + 7.1f);
                float patchMicro = Mathf.PerlinNoise(x * 0.095f + 13.7f, z * 0.095f + 4.9f);
                float patch = patchMacro * 0.72f + patchMicro * 0.28f;
                if (patch < 0.36f) continue; // Keep natural bare-earth clearings without stray tufts
                float clusterProb = Mathf.Clamp01((patch - 0.32f) * 1.65f);
                if (rand.NextDouble() > meadowBias * clusterProb) continue;

                float yaw = (float)rand.NextDouble() * 360f;
                float edgeSoften = Mathf.InverseLerp(0.36f, 0.62f, patch);
                float sXZ = Mathf.Lerp(0.74f, 1.7f, (float)rand.NextDouble());
                float sY = Mathf.Lerp(0.22f, 0.46f, edgeSoften * 0.65f + (float)rand.NextDouble() * 0.35f);
                Quaternion rot = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, normal, 0.55f)) * Quaternion.Euler(0f, yaw, 0f);
                Vector3 pos = new Vector3(x, y - 0.05f, z);
                Matrix4x4 mtx = Matrix4x4.TRS(pos, rot, new Vector3(sXZ, sY, sXZ));

                var key = new Vector2Int(Mathf.FloorToInt(x / cellSize), Mathf.FloorToInt(z / cellSize));
                if (!bins.TryGetValue(key, out var list))
                {
                    list = new List<Matrix4x4>(512);
                    bins[key] = list;
                }
                list.Add(mtx);
                // Stagger shorter neighbouring shoots to soften the cutout clump silhouette.
                if (clusterProb > 0.35f)
                {
                    float theta=yaw*Mathf.Deg2Rad;
                    var offset=Vector3.ProjectOnPlane(new Vector3(Mathf.Cos(theta),0,Mathf.Sin(theta)),normal)*.42f;
                    list.Add(Matrix4x4.TRS(pos+offset,rot*Quaternion.Euler(0,75,0),new Vector3(sXZ*.9f,sY*.69f,sXZ*.86f)));
                }
                placed++;
            }

            // Leave a mown path between the stalls and the pear trees. Seed the
            // edges separately so additions do not reshuffle the rest of the valley.
            if(GetComponent<LivingValley>() || FindFirstObjectByType<LivingValley>())
            {
                foreach(var orchard in new[]{new Vector2(109,-124),new Vector2(-122,-159)})
                for(int i=0;i<1900;i++)
                {
                    float x=orchard.x+(float)rand.NextDouble()*34-17;
                    float z=orchard.y-7.1f-(float)rand.NextDouble()*6.9f;
                    float patch=Mathf.PerlinNoise(x*.41f,z*.38f);
                    float verge=Mathf.SmoothStep(0,1,(orchard.y-z-7.1f)*.62f)
                        *Mathf.SmoothStep(0,1,(patch-.24f)*2.8f);
                    if(rand.NextDouble()>verge || WorldTopology.GetRoadDistance(x,z)<2.8f) continue;
                    float y=WorldTopology.SampleHeight(x,z);
                    float size=.54f+.53f*Mathf.PerlinNoise(x*.8f,z*.8f);
                    var key=new Vector2Int(Mathf.FloorToInt(x/cellSize),Mathf.FloorToInt(z/cellSize));
                    if(!bins.TryGetValue(key,out var batch)) bins[key]=batch=new List<Matrix4x4>();
                    batch.Add(Matrix4x4.TRS(new Vector3(x,y-.025f,z),
                        Quaternion.Euler(0,(float)rand.NextDouble()*360,0),new Vector3(size,size*verge*.57f,size)));
                }
            }

            foreach (var kv in bins)
            {
                var list = kv.Value;
                if (list.Count == 0) continue;
                Vector3 avgPos = Vector3.zero;
                for (int k = 0; k < list.Count; k++)
                    avgPos += (Vector3)list[k].GetColumn(3);
                avgPos /= list.Count;

                _chunks.Add(new GrassChunk
                {
                    Center = avgPos,
                    AllMatrices = list.ToArray(),
                    Count = list.Count
                });
            }
        }

        private void OnBeginCameraRendering(ScriptableRenderContext context, Camera cam)
        {
            if (cam == null || grassClumpMesh == null || meadowGrassMaterial == null || _chunks.Count == 0) return;
            if (cam.cameraType != CameraType.Game && cam.cameraType != CameraType.SceneView) return;
            _cachedCam = cam;
            DrawChunksForCamera(cam);
        }

        private void DrawChunksForCamera(Camera cam)
        {
            var hub = WorldEngineHub.Instance;
            QualityPresetType qp = hub != null && hub.Core != null ? hub.Core.QualityPreset : QualityPresetType.High;

            float maxDist = qp switch
            {
                QualityPresetType.Low => 42f,
                QualityPresetType.Medium => 68f,
                QualityPresetType.Cinematic => 120f,
                _ => 88f
            };
            float densityBudget = qp switch
            {
                QualityPresetType.Low => 0.35f,
                QualityPresetType.Medium => 0.68f,
                _ => 1.0f
            };

            Vector3 camPos = cam.transform.position;
            Vector3 camFwd = cam.transform.forward;
            float maxDistSq = maxDist * maxDist;

            for (int c = 0; c < _chunks.Count; c++)
            {
                var chunk = _chunks[c];
                Vector3 toChunk = chunk.Center - camPos;
                float distSq = toChunk.sqrMagnitude;
                if (distSq > maxDistSq) continue;

                // Generous forward frustum check unless camera sits right over the chunk
                if (distSq > 1100f && Vector3.Dot(toChunk.normalized, camFwd) < -0.18f) continue;

                float distNorm = Mathf.Clamp01(Mathf.Sqrt(distSq) / maxDist);
                float fadeRatio = Mathf.Clamp01((1.0f - distNorm * distNorm * 0.55f) * densityBudget);
                int drawCount = Mathf.Clamp(Mathf.RoundToInt(chunk.Count * fadeRatio), 0, chunk.Count);
                if (drawCount <= 0) continue;

                int offset = 0;
                while (offset < drawCount)
                {
                    int batch = Mathf.Min(1023, drawCount - offset);
                    System.Array.Copy(chunk.AllMatrices, offset, _scratchBatch, 0, batch);
                    Graphics.DrawMeshInstanced(
                        grassClumpMesh, 0, meadowGrassMaterial, _scratchBatch, batch,
                        null, ShadowCastingMode.Off, true, 0, cam);
                    offset += batch;
                }
            }
        }
    }
}
