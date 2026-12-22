using UnityEngine;
using UnityEngine.Rendering;

namespace Echoverse.World
{
    // Additive dressing, scoped to the production scene. No scene or terrain assets are overwritten.
    public sealed class LivingValley : MonoBehaviour
    {
        public Mesh portrait;
        public Texture2D complexion, pores;
        public Texture2D pearBark;
        public Material joinery, limewash, masonry;
        public GameObject cooperedCask;
        public Texture2D caskColour, caskNormal;
        public GameObject motionRig;
        public AnimationClip reachMotion, restMotion;
        public GameObject fir, broadleaf, shrub;
        public GameObject cottage, farmhouse, millHouse, cart, barrel, sacks, bench, lantern, fence, fern, flowers;
        public static bool HasPass { get; private set; }
        static float[] heights;
        const int Columns = 1025;
        const int Rim = 512;

        // Use the same diagonal as the collision mesh. Re-evaluating nonlinear noise
        // between vertices otherwise puts feet well above or below steep ridgelines.
        public static float Ground(float x, float z)
        {
            float u = Mathf.Clamp((x + 450) * 1024 / 900, 0, 1024);
            float v = z <= 450 ? z * 512 / 450 : Rim + Mathf.Min(64, (z-450)/1.5f);
            int i = Mathf.Min(1023, Mathf.FloorToInt(u));
            int j = Mathf.Min(575, Mathf.FloorToInt(v));
            u -= i;
            v -= j;
            int k = j * Columns + i;
            float a = heights[k], b = heights[k+1], c = heights[k+Columns], d = heights[k+Columns+1];
            return u + v <= 1 ? a + u*(b-a) + v*(c-a) : d + (1-u)*(c-d) + (1-v)*(b-d);
        }

        Mesh pass;
        readonly Mesh[] slopes = new Mesh[4];
        readonly System.Random random = new System.Random(71403);
        float Range(float lo, float hi) => Mathf.Lerp(lo, hi, (float)random.NextDouble());

        void Start()
        {
            var north = GameObject.Find("ValleyTerrain_NE");
            if (!north) return;
            var west = GameObject.Find("ValleyTerrain_NW");
            if (!west) return;
            var mountain = GameObject.Find("RegionA_MountainRange");
            if (mountain)
                foreach (Transform child in mountain.transform)
                {
                    var p = child.position;
                    if (p.z <= WorldTopology.AlpineStart || p.y <= 42) continue;
                    float y = WorldTopology.SampleHeight(p.x, p.z);
                    child.position += Vector3.up * (WorldTopology.SculptAlpine(p.x,p.z,y) - y);
                }
            heights = new float[Columns * (Rim+65)];
            slopes[0] = Sculpt(north);
            slopes[1] = Sculpt(west);
            BuildPass(north.GetComponent<MeshRenderer>().sharedMaterial);
            slopes[2] = Grade(GameObject.Find("ValleyTerrain_SE"));
            slopes[3] = Grade(GameObject.Find("ValleyTerrain_SW"));
            HasPass = true;
            SeatRiverStones();
            // Keep the authored boulder and its collider together, outside the riding lane.
            if (mountain)
            {
                foreach(Transform boulder in mountain.transform)
                {
                    var p=boulder.position;
                    if (boulder.name!="Boulder_01" || Vector2.Distance(new Vector2(p.x,p.z),
                        new Vector2(142,128))>=.5f) continue;
                    boulder.position=new Vector3(151,Ground(151,125)-.35f,125);
                }
            }
            Plant();
            gameObject.AddComponent<Orchard>().Grow(pearBark);
            PlantUnderstory();
            DressCanopies();
            var cameraRig = FindFirstObjectByType<Echoverse.Exploration.UnifiedCameraSystem>();
            if(cameraRig)
            {
                cameraRig.thirdPersonDistance=3.65f;
                cameraRig.horseFollowDistance=5.5f;
            }
            gameObject.AddComponent<ChestnutGroom>();
            gameObject.AddComponent<VillageMarket>();
            var environment=FindFirstObjectByType<Echoverse.Systems.ValleyEnvironmentVisualController>();
            if (environment) environment.ConfigureValleyRain();
        }

        // The moss scan contains six separate stones spread across several metres.
        // A single box bridges the gaps and leaves the downhill stones suspended.
        static void SeatRiverStones()
        {
            var basin = GameObject.Find("RegionF_RiverBasin");
            if (!basin) return;
            foreach (Transform cluster in basin.transform)
            {
                if (cluster.name != "Rock_Moss" || !cluster.TryGetComponent<BoxCollider>(out var box)) continue;
                var parts = cluster.GetComponentsInChildren<MeshFilter>();
                if (parts.Length < 2 || System.Array.Exists(parts, part => !part.sharedMesh ||
                    !part.sharedMesh.name.StartsWith("rock_moss_set_01_rock"))) continue;

                foreach (var part in parts)
                {
                    if (!part.TryGetComponent<MeshCollider>(out var stone))
                        stone = part.gameObject.AddComponent<MeshCollider>();
                    if (stone.sharedMesh != part.sharedMesh) stone.sharedMesh = part.sharedMesh;
                    var b = stone.bounds;
                    // Probe the underside, ignoring empty corners of the world bounds.
                    float lift = float.NegativeInfinity;
                    for (int i = -2; i <= 2; ++i)
                    for (int j = -2; j <= 2; ++j)
                    {
                        var start = new Vector3(b.center.x + i * b.extents.x * .31f,
                            b.min.y - .1f, b.center.z + j * b.extents.z * .31f);
                        if (stone.Raycast(new Ray(start, Vector3.up), out var hit, b.size.y + .2f))
                            lift = Mathf.Max(lift, WorldTopology.SampleHeight(start.x, start.z) - hit.point.y);
                    }
                    if (float.IsNegativeInfinity(lift))
                        lift = WorldTopology.SampleHeight(b.center.x, b.center.z) - b.min.y;
                    part.transform.position += Vector3.up * (lift - .32f * b.size.y);
                }
                box.enabled = false;
            }
            // Final grounding pass across ALL rocks/boulders in RegionF_RiverBasin & RegionA_MountainRange
            // so zero stones float above sloped terrain (fixes 12 floaters up to 0.43m detected by EnvProbe).
            foreach (var regionName in new[] { "RegionF_RiverBasin", "RegionA_MountainRange" })
            {
                var region = GameObject.Find(regionName);
                if (!region) continue;
                foreach (var mr in region.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!(mr.name.Contains("Rock") || mr.name.Contains("Boulder") || mr.name.Contains("rock"))) continue;
                    var b = mr.bounds;
                    // Sample lowest ground across center + 4 downhill corners so steep-slope boulders sit solidly embedded
                    float g = WorldTopology.SampleHeight(b.center.x, b.center.z);
                    float ex = b.extents.x * 0.42f, ez = b.extents.z * 0.42f;
                    g = Mathf.Min(g,
                        Mathf.Min(WorldTopology.SampleHeight(b.center.x - ex, b.center.z - ez),
                                  WorldTopology.SampleHeight(b.center.x + ex, b.center.z - ez)),
                        Mathf.Min(WorldTopology.SampleHeight(b.center.x - ex, b.center.z + ez),
                                  WorldTopology.SampleHeight(b.center.x + ex, b.center.z + ez)));
                    float gap = b.min.y - g;
                    if (gap > -0.14f)
                        mr.transform.position -= Vector3.up * (gap + Mathf.Clamp(b.size.y * 0.30f, 0.18f, 0.62f));
                }
            }
        }

        static Mesh Grade(GameObject tile)
        {
            var mesh=tile.GetComponent<MeshFilter>().mesh;
            var vertices=mesh.vertices;
            for(int i=0;i<vertices.Length;i++)
            {
                Vector3 v=vertices[i];
                if(v.z < -100 && v.z > -185)
                    vertices[i].y=WorldTopology.HamletGrade(v.x,v.z,v.y);
            }
            mesh.vertices=vertices;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            tile.GetComponent<MeshCollider>().sharedMesh=mesh;
            return mesh;
        }

        // Raise shallow gravel bars inside the east ribbon, tapering out before
        // the tributary mouth. Apply before caching heights and seating stones.
        static float MillBank(float x, float z, float y)
        {
            if (z <= 18f || z >= 62f) return y;
            float edge = WorldTopology.GetRiverCenterX(z) + WorldTopology.GetRiverHalfWidth(z) * 1.15f;
            float d = x - edge;
            if (d < -6f || d > 4.5f) return y;
            float reach = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(18, 30, z))
                        * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(62, 50, z));
            float meander = 2.65f + 1.05f * Mathf.Sin(.42f * z) + .65f * Mathf.Sin(.81f * z) + .35f * Mathf.Cos(1.64f * z);
            float ramp = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-meander - 1.2f, .35f, d));
            float back = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(4.2f, .35f, d));
            float pebbleRipple = 0.14f * Mathf.Sin(x * 0.9f + z * 0.65f);
            return y + (0.86f + pebbleRipple) * reach * ramp * back;
        }

        static Mesh Sculpt(GameObject tile)
        {
            var filter = tile.GetComponent<MeshFilter>();
            var mesh = filter.mesh;
            var points = mesh.vertices;
            for (int i=0; i<points.Length; i++)
                points[i].y = WorldTopology.SculptAlpine(points[i].x, points[i].z,
                    WorldTopology.GorgeShoulder(points[i].x,points[i].z,
                        MillBank(points[i].x,points[i].z,points[i].y)));
            foreach (Vector3 point in points)
            {
                int col = Mathf.RoundToInt((point.x + 450) * 1024 / 900);
                int row = Mathf.RoundToInt(point.z * 512 / 450);
                heights[row * Columns + col] = point.y;
            }
            mesh.vertices = points;
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
            tile.GetComponent<MeshCollider>().sharedMesh = mesh;
            return mesh;
        }

        void BuildPass(Material terrain)
        {
            const int width = 1025, rows = 65;
            var vertices = new Vector3[width * rows];
            var uv = new Vector2[vertices.Length];
            var indices = new int[6 * (width - 1) * (rows - 1)];
            int k = 0;
            for (int i = 0; i < width; i++)
            {
                float x = i * 900f / (width - 1) - 450;
                float rim = heights[Rim * Columns + i];
                for (int j = 0; j < rows; j++)
                {
                    int a = j * width + i;
                    float z = 450 + j * 1.5f;
                    vertices[a] = new Vector3(x, WorldTopology.NorthernPass(x, z, rim), z);
                    heights[(Rim+j)*Columns+i] = vertices[a].y;
                    uv[a] = new Vector2(i / 1024f, 0.999f - j * 0.001f);
                    if (i == width - 1 || j == rows - 1) continue;
                    indices[k++] = a; indices[k++] = a + width; indices[k++] = a + 1;
                    indices[k++] = a + 1; indices[k++] = a + width; indices[k++] = a + width + 1;
                }
            }
            pass = new Mesh { name = "North Pass", indexFormat = IndexFormat.UInt32, vertices = vertices, uv = uv, triangles = indices };
            pass.RecalculateNormals();
            var ridge = new GameObject("North Pass");
            ridge.transform.SetParent(transform, false);
            ridge.AddComponent<MeshFilter>().sharedMesh = pass;
            ridge.AddComponent<MeshRenderer>().sharedMaterial = terrain;
            ridge.AddComponent<MeshCollider>().sharedMesh = pass;
        }

        void OnDestroy()
        {
            foreach (var mesh in crowns.Values) Destroy(mesh);
            foreach (var tint in leafTints.Values) Destroy(tint);
            HasPass = false;
            heights = null;
            if (pass) Destroy(pass);
            foreach (var slope in slopes) if (slope) Destroy(slope);
        }

        void Plant()
        {
            // Groups follow contours and leave the lake, roads and dock approaches clear.
            for (int group = 0; group < 82; group++)
            {
                float cx = Range(-175, 176), cz = Range(143, 217);
                for (int i = 0; i < 8; i++)
                {
                    float x = cx + Range(-14,14), z = cz + Range(-10,10);
                    float y = WorldTopology.SampleHeight(x,z);
                    if (y < 40 || y > 106 || WorldTopology.GetRoadDistance(x,z) < 6 ||
                        WorldTopology.SampleLakeOrganicFactor(x,z) < 1.15f) continue;
                    float grade = Mathf.Abs(WorldTopology.SampleHeight(x,z+2) - y);
                    if (grade > 1.55f) continue;
                    Place(fir, x,z, Range(8,19));
                }
            }
            foreach (Vector2 point in new Vector2[] {
                new(77,-73), new(84,-86), new(110,-72), new(112,-82), new(73,-75), new(83,-84), new(87,-55), new(104,-54), new(117,-69),
                new(118,-88), new(104,-96), new(86,-98), new(71,-87), new(127,-85),
                new(71,-62), new(114,-101), new(122,-56), new(101,-42) })
            {
                Place(broadleaf,point.x,point.y, Range(6,11));
                for (int i=0; i<6; i++)
                    Place(i%3==0 ? flowers : fern,point.x+Range(-2,2),point.y+Range(-1.6f,1.6f),Range(0.34f,0.72f));
            }
        }

        readonly System.Collections.Generic.Dictionary<Mesh, Mesh> crowns = new();
        readonly System.Collections.Generic.Dictionary<Material, Material> leafTints = new();

        void DressCanopies()
        {
            var seasons = FindFirstObjectByType<Echoverse.Systems.ValleyVegetationController>();
            foreach (var group in FindObjectsByType<LODGroup>(FindObjectsSortMode.None))
            {
                Mesh middle = null;
                var levels = group.GetLODs();
                for (int i = 0; i < levels.Length; i++)
                foreach (var renderer in levels[i].renderers)
                {
                    if (!renderer || !renderer.TryGetComponent<MeshFilter>(out var filter)) continue;
                    bool firTree = renderer.name.StartsWith("LOD");
                    if (!firTree && !renderer.name.StartsWith("Tree_Broadleaf_")) continue;
                    int leaves = firTree ? 2 : 1;
                    var materials = renderer.sharedMaterials;
                    if (materials.Length <= leaves) continue;
                    var leaf = materials[leaves];
                    if (!leaf || (firTree ? leaf.name != "fir_tree_01_twig_URP" :
                        !leaf.name.StartsWith("island_tree_") || !leaf.name.Contains("_leaves"))) continue;
                    var source = filter.sharedMesh;
                    if (!source || !source.isReadable || source.subMeshCount <= leaves) continue;
                    // The final broadleaf reduction drops almost all crown triangles.
                    if (!firTree && i == 2 && middle) source = middle;
                    if (i == 1) middle = source;
                    if (!crowns.TryGetValue(source, out var crown))
                    {
                        crown = ExpandSprays(source, leaves, firTree ? 1.48f : 1.38f);
                        crowns.Add(source, crown);
                    }
                    filter.sharedMesh = crown;
                    if (!leafTints.TryGetValue(leaf, out var tint))
                    {
                        tint = new Material(leaf);
                        tint.SetColor("_BaseColor", firTree ? new Color(.82f,.92f,.78f) : new Color(1.48f,1.41f,1.08f));
                        leafTints.Add(leaf, tint);
                    }
                    materials[leaves] = tint;
                    renderer.sharedMaterials = materials;
                    if (seasons) seasons.SetCanopyBase(renderer, leaves, tint.GetColor("_BaseColor"));
                }
            }
        }

        // Grow each connected spray around its own centre. Shared trunks, bark
        // and large joined branches retain their original positions and UVs.
        static Mesh ExpandSprays(Mesh source, int slot, float factor)
        {
            var positions = source.vertices;
            var triangles = source.GetTriangles(slot);
            var parent = new int[positions.Length];
            System.Array.Fill(parent, -1);
            int Root(int v)
            {
                if (parent[v] < 0) parent[v] = v;
                while (parent[v] != v)
                {
                    parent[v] = parent[parent[v]];
                    v = parent[v];
                }
                return v;
            }
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int a = Root(triangles[i]);
                parent[Root(triangles[i+1])] = a;
                parent[Root(triangles[i+2])] = a;
            }
            var bounds = new Bounds[positions.Length];
            for (int i = 0; i < positions.Length; i++)
                if (parent[i] == i) bounds[i] = new Bounds(positions[i], Vector3.zero);
            for (int i = 0; i < positions.Length; i++)
                if (parent[i] >= 0) bounds[Root(i)].Encapsulate(positions[i]);
            for (int i = 0; i < positions.Length; i++)
            {
                if (parent[i] < 0) continue;
                var b = bounds[Root(i)];
                if (b.size.sqrMagnitude < 6.25f)
                    positions[i] = b.center + (positions[i] - b.center) * factor;
            }
            var mesh = Instantiate(source);
            mesh.vertices = positions;
            mesh.RecalculateBounds();
            return mesh;
        }

        void PlantUnderstory()
        {
            if(!fern || !flowers) return;
            var bed=new GameObject("Gorge and orchard understory").transform;
            bed.SetParent(transform,false);
            void Cluster(float cx,float cz,bool gorge)
            {
                float scale=Range(.72f,1.27f);
                for(int i=0;i<6;i++)
                {
                    float angle=Range(0,Mathf.PI*2);
                    float reach=i==0?0:Range(.45f,1.68f)*scale;
                    float x=cx+Mathf.Cos(angle)*reach,z=cz+Mathf.Sin(angle)*reach;
                    if(WorldTopology.GetRoadDistance(x,z)<3.4f) continue;
                    float y=WorldTopology.SampleHeight(x,z);
                    if(gorge && (Mathf.Abs(x)<7 || y<14.4f || z>86)) continue;
                    if(WorldTopology.IsInRiverOrLakeWater(x,z,out float water) && water>y-.1f) continue;
                    float dx=WorldTopology.SampleHeight(x+.4f,z)-WorldTopology.SampleHeight(x-.4f,z);
                    float dz=WorldTopology.SampleHeight(x,z+.4f)-WorldTopology.SampleHeight(x,z-.4f);
                    if(dx*dx+dz*dz>.54f) continue;
                    var prefab=!gorge && i>=4?flowers:fern;
                    float height=(i==0?Range(.62f,1.03f):Range(.27f,.72f))*scale;
                    Place(prefab,x,z,height,bed);
                }
            }
            foreach(var c in new[]{new Vector2(109,-124),new Vector2(-122,-159)})
                for(int i=0;i<7;i++)
                    Cluster(c.x-14+i*4.7f+Range(-.8f,.8f),c.y-9+Range(-.8f,.5f),false);
            for(int side=-1;side<=1;side+=2)
                for(int i=0;i<32;i++)
                    Cluster(side*Range(7.8f,21),Range(53,85),true);
            // Boost small turf/wildflower/fern density around Bell Square outskirts & central meadow trails
            foreach(var patch in new[]{new Vector2(78,-70),new Vector2(84,-60),new Vector2(96,-62),new Vector2(106,-72),new Vector2(102,-88),new Vector2(88,-92),new Vector2(68,-80),new Vector2(18,-25),new Vector2(-24,-20),new Vector2(12,18),new Vector2(-18,22)})
                Cluster(patch.x+Range(-2.5f,2.5f),patch.y+Range(-2.5f,2.5f),false);
        }

        void Place(GameObject source, float x, float z, float height,Transform bed=null)
        {
            var item = Instantiate(source, bed?bed:transform);
            if(bed)
                foreach(var collider in item.GetComponentsInChildren<Collider>(true)) collider.enabled=false;
            var t = item.transform;
            t.rotation = Quaternion.Euler(0,Range(0,360),0);
            var renderers = item.GetComponentsInChildren<MeshRenderer>();
            if (renderers.Length == 0) { Destroy(item); return; }
            Bounds bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            float scale = height / Mathf.Max(0.1f,bounds.size.y);
            float bottom = (bounds.min.y - t.position.y) * scale;
            t.localScale *= scale;
            t.position = new Vector3(x,WorldTopology.SampleHeight(x,z) - bottom - height * 0.055f,z);
        }
    }
}
