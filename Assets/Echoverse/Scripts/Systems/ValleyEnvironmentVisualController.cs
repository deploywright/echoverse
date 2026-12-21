using Echoverse.World;
using Echoverse.Exploration;
using UnityEngine;
using UnityEngine.Rendering;

namespace Echoverse.Systems
{
    /// <summary>
    /// Synchronizes terrain dynamic shader uniforms, conservative water surface elevations/flow/ice,
    /// road flood sheet, directional sun/moon lighting, sky shader, fog, weather particles, and ambient weather SFX.
    /// </summary>
    public sealed class ValleyEnvironmentVisualController : MonoBehaviour
    {
        [Header("Scene References (Serialized by Builder)")]
        public Terrain valleyTerrain;
        public ExplorationSurface explorationSurface;
        public Material skyMaterial;
        public Light mainDirectionalLight;
        public Light nightMoonFillLight;
        public Light[] localNightLights;
        public Transform highlandLakeWater;
        public Transform plungePoolWater;
        public Transform mainRiverWater;
        public Transform tributaryWater;
        public Transform waterfallSheet;
        public Renderer waterfallImpactPool;
        public Transform roadFloodWater;
        public Renderer roadFloodRenderer;

        [Header("Particle Systems")]
        public ParticleSystem rainParticles;
        public ParticleSystem rainSplashParticles;
        public ParticleSystem snowParticles;
        public ParticleSystem hailParticles;
        public ParticleSystem mistParticles;
        public ParticleSystem waterfallSprayParticles;
        public ParticleSystem dustParticles;

        [Header("Atmosphere, Reflection & Lightning")]
        public ReflectionProbe valleyReflectionProbe;
        public LineRenderer lightningBoltRenderer;
        public QualityPresetManager qualityManager;

        [Header("Ambient Audio")]
        public AudioSource rainAudioSource;
        public AudioSource waterAudioSource;
        public AudioSource windAudioSource;
        public AudioSource birdsAudioSource;
        public AudioSource cricketsAudioSource;
        public AudioSource thunderAudioSource;

        [Header("Shader Textures")]
        public Texture2D puddleNoiseFallback;

        private float _baseLakeY = WorldTopology.HighlandLakeBaseSurfaceY;
        private float _basePlungeY = WorldTopology.PlungePoolBaseSurfaceY;
        private readonly Vector4[] _burnShaderSpots = new Vector4[4];
        private Material _floodMatInstance;
        private float _probeRefreshTimer;
        private float _lastProbeHour = -10f;
        private float _lastProbeCloud = -1f;
        private float _boltCooldown;
        private float _boltVisibleTimer;

        private static readonly int PropWetness = Shader.PropertyToID("_ValleyWetness");
        private static readonly int PropMud = Shader.PropertyToID("_ValleyMud");
        private static readonly int PropPuddles = Shader.PropertyToID("_ValleyPuddles");
        private static readonly int PropSnow = Shader.PropertyToID("_ValleySnow");
        private static readonly int PropSnowLineY = Shader.PropertyToID("_ValleySnowLineY");
        private static readonly int PropFrost = Shader.PropertyToID("_ValleyFrost");
        private static readonly int PropDust = Shader.PropertyToID("_ValleyDust");
        private static readonly int PropAutumnLeaves = Shader.PropertyToID("_ValleyAutumnLeaves");
        private static readonly int PropRain = Shader.PropertyToID("_ValleyRain");
        private static readonly int PropBurnSpots = Shader.PropertyToID("_ValleyBurnSpots");

        private Material dropMaterial;
        private Texture2D dropMask;
        private readonly System.Random dropRandom=new System.Random(4621);
        private float dropBudget;
        public ParticleSystem ImpactDrops { get; private set; }
        private MaterialPropertyBlock _waterfallImpactBlock;
        private Vector4 _authoredWaterfallImpact;
        private static readonly int PropCascadeImpact = Shader.PropertyToID("_CascadeImpact");
        private static readonly int PropWaterFlow = Shader.PropertyToID("_ValleyWaterFlow");
        private static readonly int PropWindStrength = Shader.PropertyToID("_ValleyWindStrength");
        private static readonly int PropWindDirRad = Shader.PropertyToID("_ValleyWindDirRad");
        private static readonly int PropIceCoverage = Shader.PropertyToID("_ValleyIceCoverage");

        private static readonly int PropZenith = Shader.PropertyToID("_ZenithColor");
        private static readonly int PropHorizon = Shader.PropertyToID("_HorizonColor");
        private static readonly int PropSunColor = Shader.PropertyToID("_SunColor");
        private static readonly int PropCloudColor = Shader.PropertyToID("_CloudColor");
        private static readonly int PropSunDir = Shader.PropertyToID("_ValleySunDir");
        private static readonly int PropMoonDir = Shader.PropertyToID("_ValleyMoonDir");
        private static readonly int PropCloudCov = Shader.PropertyToID("_ValleyCloudCoverage");
        private static readonly int PropStars = Shader.PropertyToID("_ValleyStarIntensity");
        private static readonly int PropAurora = Shader.PropertyToID("_ValleyAuroraIntensity");
        private static readonly int PropLightning = Shader.PropertyToID("_ValleyLightningFlash");
        private static readonly int PropNightHdriExp = Shader.PropertyToID("_NightHdriExposure");

        GameObject ledges;
        readonly System.Collections.Generic.List<Mesh> runs=new();

        static float ShelfHeight(float v) => 38.95f-25.5f*Mathf.Pow(v,1.25f)
            +1.15f*Mathf.Sin(v*Mathf.PI*3)*Mathf.Sin(v*Mathf.PI);

        // Express all four flows in the same gorge frame. The older side
        // meshes used a separate straight chord between the gate and pool.
        void FitRun(MeshFilter filter,int lane)
        {
            const int rows=121,cols=25;
            var vertices=new Vector3[rows*cols];
            var uv=new Vector2[vertices.Length];
            var indices=new int[(rows-1)*(cols-1)*6];
            int n=0;
            bool side=lane==1 || lane==-1;
            for(int r=0;r<rows;r++)
            {
                float v=r/(rows-1f);
                float arc=Mathf.Sin(Mathf.PI*v);
                float width=Mathf.Lerp(2.23f,5.15f,Mathf.Pow(v,.85f));
                float split=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.04f,.32f,v));
                float axis=.41f*arc*Mathf.Sin(v*12);
                if(side) axis+=lane*width*(.49f+.39f*split+.09f*Mathf.Sin(19*v+lane));
                float span=width*(side?.30f+.07f*Mathf.Sin(23*v+lane):lane==2?.82f:1);
                for(int c=0;c<cols;c++)
                {
                    float u=c/(cols-1f),across=2*u-1;
                    float x=axis+span*across;
                    float ripple=.14f*Mathf.Sin(x*2.45f+v*9)+.08f*Mathf.Sin(x*4.7f-v*16);
                    float lip=Mathf.Repeat(v*6+.038f*x+.05f*lane,1);
                    float bounce=16*lip*lip*(1-lip)*(1-lip);
                    float crown=Mathf.Sqrt(Mathf.Max(0,1-across*across));
                    float y=ShelfHeight(v)+arc*(ripple+.38f*bounce+
                        (side?.31f:.49f)*(crown-.62f));
                    if(lane==2) y-=.31f+.17f*arc;
                    if(side) y-=.16f+.23f*arc;
                    y-=.48f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.95f,1,v));
                    int k=r*cols+c;
                    var p=new Vector3(x,y,91.5f-34*v);
                    vertices[k]=filter.transform==waterfallSheet?p:
                        filter.transform.InverseTransformPoint(waterfallSheet.TransformPoint(p));
                    uv[k]=new Vector2(u,1-v);
                    if(c==0 || r==0) continue;
                    indices[n++]=k-cols-1;indices[n++]=k-cols;indices[n++]=k;
                    indices[n++]=k-cols-1;indices[n++]=k;indices[n++]=k-1;
                }
            }
            var run=new Mesh{name="Gorge run "+lane,vertices=vertices,uv=uv,triangles=indices};
            run.RecalculateNormals();
            run.RecalculateTangents();
            run.RecalculateBounds();
            runs.Add(run);
            filter.sharedMesh=run;
        }
        Material wetRock;

        // Use the professional gorge's scanned rock variants. The banks are stationary
        // even when the simulation narrows or completely shuts off the sheet.
        void BuildLedges()
        {
            if (!waterfallSheet || !waterfallSheet.TryGetComponent<MeshFilter>(out var sheet)
                || !sheet.sharedMesh || sheet.sharedMesh.name != "WaterfallCascade_Pro") return;
            FitRun(sheet,0);
            foreach(var child in waterfallSheet.GetComponentsInChildren<MeshFilter>(true))
            {
                if(child.name=="WaterfallInnerCore") FitRun(child,2);
                if(child.name=="WaterfallSideL") FitRun(child,-1);
                if(child.name=="WaterfallSideR") FitRun(child,1);
            }
            var gorge = GameObject.Find("RegionC_WaterfallAndStreams");
            if (!gorge) return;
            var stones = System.Array.FindAll(gorge.GetComponentsInChildren<MeshFilter>(),
                f => f.sharedMesh && f.sharedMesh.name.StartsWith("rock_moss_set_01_rock")
                    && f.GetComponent<MeshRenderer>());
            if (stones.Length == 0) return;

            ledges = new GameObject("Spillway rock shelves");
            ledges.transform.SetParent(gorge.transform, false);
            wetRock = new Material(stones[0].GetComponent<MeshRenderer>().sharedMaterial);
            wetRock.name = "Wet gorge stone";
            if (wetRock.HasProperty("_BaseColor")) wetRock.SetColor("_BaseColor",new Color(.52f,.56f,.57f));
            if (wetRock.HasProperty("_Smoothness")) wetRock.SetFloat("_Smoothness",.51f);
            var random = new System.Random(817);
            float Rand(float min,float max) => Mathf.Lerp(min,max,(float)random.NextDouble());

            StartCoroutine(ExposeBerm(stones));

            // Profile matches BuildSculptedCascadeMesh. Bury the back of each shelf
            // in the slope and let the rough upper faces break the falling water.
            for (int row=0; row<9; row++)
            for (int lane=-1; lane<=1; lane++)
            {
                float v=(row+Rand(.38f,.62f))/9;
                float z=91.5f-34*v;
                float y=ShelfHeight(v);
                float x=lane*(3.35f+v*2.4f)+Rand(-.65f,.65f);
                var source=stones[random.Next(stones.Length)];
                var mesh=source.sharedMesh;
                var size=mesh.bounds.size;
                var item=new GameObject("Gorge shelf "+row+" "+lane);
                var t=item.transform;
                t.SetParent(ledges.transform,false);
                float depth=Mathf.Lerp(2.1f,7.2f,Mathf.Sin(v*Mathf.PI));
                float width=lane==0?6.3f:Rand(4,6);
                t.localScale=new Vector3(width/size.x,depth/size.y,Rand(6,8)/size.z);
                t.rotation=Quaternion.Euler(-Mathf.Lerp(22,48,v),Rand(-16,16),Rand(-14,14))
                    * Quaternion.Euler(0,random.Next(2)*180,0);
                float top=lane==0?-.54f:Rand(-.34f,.74f);
                t.position=new Vector3(x,y+top,z)-t.up*(depth*.47f)-t.TransformVector(mesh.bounds.center);
                item.AddComponent<MeshFilter>().sharedMesh=mesh;
                item.AddComponent<MeshCollider>().sharedMesh=mesh;
                item.AddComponent<MeshRenderer>().sharedMaterial=lane==0?wetRock:source.GetComponent<MeshRenderer>().sharedMaterial;
            }
        }

        System.Collections.IEnumerator ExposeBerm(MeshFilter[] stones)
        {
            // LivingValley builds the collider height grid in Start.
            yield return null;
            if(!LivingValley.HasPass || !ledges) yield break;
            var random=new System.Random(1831);
            float Range(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
            // Find the front face at each elevation, not the top of the dam.
            // Keep the crest clear and seat the centre of each mass inside the bank.
            for(int side=-1;side<=1;side+=2)
            for(float station=12;station<(side<0?66:35);station+=Range(4.1f,6.7f))
            {
                float tilt=Range(-.25f,.25f);
                float toe=Range(21.7f,23.3f);
                float height=Range(8.5f,11.5f);
                for(int layer=0;layer<3;layer++)
                {
                    float y=toe+layer*5.25f+Range(-1,1);
                    float x=side*(station+tilt*(y-toe)+Range(-1.3f,1.3f));
                    if(Mathf.Abs(x)<10 || Mathf.Abs(x-WorldTopology.GetTributaryCenterX(90))<9) continue;
                    float lo=80,hi=93;
                    if(WorldTopology.SampleHeight(x,lo)>y || WorldTopology.SampleHeight(x,hi)<y+2) continue;
                    for(int k=0;k<10;k++)
                    {
                        float mid=(lo+hi)*.5f;
                        if(WorldTopology.SampleHeight(x,mid)<y) lo=mid;
                        else hi=mid;
                    }
                    var source=stones[random.Next(stones.Length)];
                    var mesh=source.sharedMesh;
                    var size=mesh.bounds.size;
                    var rock=new GameObject("Berm outcrop",typeof(MeshFilter),typeof(MeshRenderer));
                    var t=rock.transform;
                    t.SetParent(ledges.transform,false);
                    t.localScale=new Vector3((Range(9,14)-layer*.85f)/size.x,
                        Mathf.Min(height*Range(.85f,1.36f),2*(38-y))/size.y,Range(6,9)/size.z);
                    t.rotation=Quaternion.Euler(Range(7,19),Range(-11,11)+180*random.Next(2),tilt*32+Range(-6,6));
                    t.position=new Vector3(x,y,hi-.95f+layer*.92f)-t.TransformVector(mesh.bounds.center);
                    rock.GetComponent<MeshFilter>().sharedMesh=mesh;
                    rock.GetComponent<MeshRenderer>().sharedMaterial=source.GetComponent<MeshRenderer>().sharedMaterial;
                    rock.AddComponent<MeshCollider>().sharedMesh=mesh;
                }
            }
        }

        private void Start()
        {
            BuildLedges();
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            DynamicGI.UpdateEnvironment();
            var hub = WorldEngineHub.Instance;
            if (hub != null) hub.OnResetVisualsRequested += HandleResetVisuals;
        }

        private void OnDestroy()
        {
            var hub = WorldEngineHub.Instance;
            foreach(var run in runs) if(run) Destroy(run);
            if (ledges) Destroy(ledges);
            if (wetRock) Destroy(wetRock);
            if(dropMaterial) Destroy(dropMaterial);
            if(dropMask) Destroy(dropMask);
            if(rainMaterial) Destroy(rainMaterial);
            if(rainMask) Destroy(rainMask);
            if (hub != null) hub.OnResetVisualsRequested -= HandleResetVisuals;
        }

        private void HandleResetVisuals(bool _)
        {
            ClearPS(rainParticles);
            ClearPS(rainSplashParticles);
            ClearPS(snowParticles);
            ClearPS(hailParticles);
            ClearPS(dustParticles);
            ClearPS(ImpactDrops);
            dropBudget=0;
        }

        private static void ClearPS(ParticleSystem ps)
        {
            if (ps == null) return;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.Clear(true);
        }

        private void Awake()
        {
            if (roadFloodRenderer != null) _floodMatInstance = roadFloodRenderer.material;
            if (waterfallImpactPool != null && waterfallImpactPool.sharedMaterial != null
                && waterfallImpactPool.sharedMaterial.HasProperty(PropCascadeImpact))
            {
                _waterfallImpactBlock = new MaterialPropertyBlock();
                _authoredWaterfallImpact = waterfallImpactPool.sharedMaterial.GetVector(PropCascadeImpact);
                if(waterfallSprayParticles && _authoredWaterfallImpact.w>0)
                    BuildImpactDrops();
            }
        }

        private void BuildImpactDrops()
        {
            var go=new GameObject("Plunge rebound droplets");
            go.transform.SetParent(transform,false);
            var ps=go.AddComponent<ParticleSystem>();
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;
            main.playOnAwake=false;
            // The gate can be operated from upstream, outside the pool camera frustum.
            main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.scalingMode=ParticleSystemScalingMode.Shape;
            main.maxParticles=1152;
            main.startSpeed=0;
            main.startColor=new Color(.87f,.95f,1,.82f);
            main.gravityModifier=1;
            var shape=ps.shape;
            shape.enabled=true;
            shape.shapeType=ParticleSystemShapeType.Box;
            var fade=ps.colorOverLifetime;
            fade.enabled=true;
            var gradient=new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(.4f,0),new GradientAlphaKey(1,.12f),
                    new GradientAlphaKey(.85f,.55f),new GradientAlphaKey(0,1)});
            fade.color=gradient;
            var renderer=go.GetComponent<ParticleSystemRenderer>();
            dropMaterial=new Material(waterfallSprayParticles.GetComponent<ParticleSystemRenderer>().sharedMaterial);
            dropMask=new Texture2D(32,32,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp};
            for(int y=0;y<32;y++)
            for(int x=0;x<32;x++)
            {
                float r=new Vector2(x-15.5f,y-15.5f).magnitude/16;
                dropMask.SetPixel(x,y,new Color(1,1,1,1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.22f,.96f,r))));
            }
            dropMask.Apply(true,true);
            dropMaterial.SetTexture("_BaseMap",dropMask);
            dropMaterial.renderQueue=3010;
            renderer.sharedMaterial=dropMaterial;
            var emission=ps.emission;
            emission.enabled=false;
            renderer.renderMode=ParticleSystemRenderMode.Stretch;
            renderer.velocityScale=.028f;
            renderer.lengthScale=1.25f;
            ImpactDrops=ps;
        }

        private void UpdateImpactDrops(WorldSimulationCore core,float density,Vector3 wind)
        {
            var ps=ImpactDrops;
            if(!ps || !waterfallImpactPool) return;
            if(core.LegacyEngine.Clock.IsPaused)
            {
                if(ps.isPlaying) ps.Pause();
                return;
            }
            float energy=Mathf.Sqrt(Mathf.InverseLerp(.03f,.8f,core.WaterfallFlow));
            float rate=energy*(210+820*energy)*density*(1-Mathf.Clamp01(core.SurfaceIceCoverage));
            if(rate<=0)
            {
                dropBudget=0;
                if(!ps.isStopped) ClearPS(ps);
                return;
            }
            float scale=Mathf.Min(1,_authoredWaterfallImpact.z/9f);
            var origin=new Vector3(_authoredWaterfallImpact.x,waterfallImpactPool.bounds.center.y+.065f,
                _authoredWaterfallImpact.y-1.32f*scale);
            ps.transform.position=origin;
            var shape=ps.shape;
            shape.scale=new Vector3((2+5*energy)*scale,.12f,1.25f*scale);
            if(!ps.isPlaying) ps.Play();
            float Range(float a,float b)=>Mathf.Lerp(a,b,(float)dropRandom.NextDouble());
            dropBudget+=rate*Mathf.Min(Time.deltaTime,.1f);
            float gravity=Mathf.Max(.1f,-Physics.gravity.y);
            while(dropBudget>=1)
            {
                dropBudget--;
                float vy=Range(.5f,1)*(2.4f+energy*4.3f);
                var start=origin+new Vector3(Range(-.5f,.5f)*shape.scale.x,0,Range(-.5f,.5f)*shape.scale.z);
                var launch=new Vector3(Range(-2.6f,2.6f),vy,Range(-4.3f,-.6f))+wind*.09f;
                ps.Emit(new ParticleSystem.EmitParams {
                    position=start,velocity=launch,startSize=Range(.018f,.076f),
                    startLifetime=(vy+Mathf.Sqrt(vy*vy+2*gravity*.065f))/gravity
                },1);
            }
        }

        private void Update()
        {
            var hub = WorldEngineHub.Instance;
            if (hub == null || hub.Core == null) return;
            var core = hub.Core;

            UpdateTerrainAndWaterGlobals(core);
            UpdateWaterMeshes(core);
            UpdateDayNightAndSky(core);
            UpdateWeatherParticlesAndAudio(core);
        }

        private void UpdateTerrainAndWaterGlobals(WorldSimulationCore core)
        {
            Shader.SetGlobalFloat(PropWetness, core.SurfaceWetness);
            Shader.SetGlobalFloat(PropMud, core.SurfaceMud);
            Shader.SetGlobalFloat(PropPuddles, core.PuddleCoverage);
            Shader.SetGlobalFloat(PropSnow, core.SnowAccumulation);

            float snowLine = core.Season == SeasonType.Winter ? 5f :
                             core.Season == SeasonType.Autumn ? 48f :
                             core.Season == SeasonType.Spring ? 62f : 82f;
            if (core.AmbientTempC < 1f) snowLine = Mathf.Min(snowLine, 12f + Mathf.Max(0f, core.AmbientTempC) * 4f);
            Shader.SetGlobalFloat(PropSnowLineY, snowLine);

            float frost = Mathf.Clamp01((2.5f - core.AmbientTempC) / 6f) * (1f - core.SnowAccumulation * 0.5f);
            Shader.SetGlobalFloat(PropFrost, frost);
            Shader.SetGlobalFloat(PropDust, core.DustLevel);
            Shader.SetGlobalFloat(PropAutumnLeaves, core.LeafScatter);
            Shader.SetGlobalFloat(PropRain, core.RainIntensity);

            Shader.SetGlobalFloat(PropWaterFlow, core.RiverFlow);
            Shader.SetGlobalFloat(PropWindStrength, core.WindStrength);
            Shader.SetGlobalFloat(PropWindDirRad, core.WindDirectionDeg * Mathf.Deg2Rad);
            Shader.SetGlobalFloat(PropIceCoverage, core.SurfaceIceCoverage);

            for (int i = 0; i < 4; i++)
            {
                if (i < core.BurnSpots.Count)
                {
                    var bs = core.BurnSpots[i];
                    _burnShaderSpots[i] = new Vector4(bs.Position.x, bs.Position.z, bs.Radius, bs.Intensity);
                }
                else
                {
                    _burnShaderSpots[i] = Vector4.zero;
                }
            }
            Shader.SetGlobalVectorArray(PropBurnSpots, _burnShaderSpots);
        }

        private void UpdateWaterMeshes(WorldSimulationCore core)
        {
            if (highlandLakeWater != null)
            {
                float lakeLift = (core.HighlandLakeLevel - 0.85f) * 1.45f;
                var p = highlandLakeWater.position;
                p.y = _baseLakeY + lakeLift;
                highlandLakeWater.position = p;
            }

            if (plungePoolWater != null)
            {
                var p = plungePoolWater.position;
                p.y = _basePlungeY + (core.RiverFlow - 0.5f) * 0.65f;
                plungePoolWater.position = p;
            }

            if (mainRiverWater != null)
            {
                var p = mainRiverWater.position;
                p.y = (core.RiverFlow - 0.55f) * 0.85f;
                mainRiverWater.position = p;
            }

            if (_waterfallImpactBlock != null && waterfallImpactPool != null)
            {
                var impact = _authoredWaterfallImpact;
                // A narrow jet still entrains air at contact. Grow the footprint
                // separately from opacity so it never blankets the pool at low flow.
                float discharge=Mathf.InverseLerp(.03f,.8f,core.WaterfallFlow);
                float aeration=Mathf.Sqrt(discharge);
                impact.z*=Mathf.Lerp(.31f,1f,aeration);
                impact.w*=Mathf.SmoothStep(0,1,Mathf.Min(1,discharge*100))*
                    Mathf.Lerp(.73f,1f,aeration);
                waterfallImpactPool.GetPropertyBlock(_waterfallImpactBlock);
                _waterfallImpactBlock.SetVector(PropCascadeImpact, impact);
                _waterfallImpactBlock.SetFloat("_PoolRim", 1f);
                waterfallImpactPool.SetPropertyBlock(_waterfallImpactBlock);
            }

            if (waterfallSheet != null)
            {
                float wScaleX = Mathf.Lerp(0.32f, 1.35f, Mathf.Clamp01(core.WaterfallFlow));
                waterfallSheet.localScale = new Vector3(wScaleX, 1f, 1f);
                bool showWf = core.WaterfallFlow > 0.03f;
                if (waterfallSheet.gameObject.activeSelf != showWf) waterfallSheet.gameObject.SetActive(showWf);
                foreach (Transform ch in waterfallSheet)
                {
                    if (ch.gameObject.activeSelf != showWf) ch.gameObject.SetActive(showWf);
                }
            }

            if (roadFloodWater != null)
            {
                bool visible = core.RoadFloodDepthMeters > 0.015f;
                if (roadFloodWater.gameObject.activeSelf != visible)
                    roadFloodWater.gameObject.SetActive(visible);
                if (visible)
                {
                    var p = roadFloodWater.position;
                    p.y = WorldTopology.LowRoadFloodBedY + core.RoadFloodDepthMeters;
                    roadFloodWater.position = p;
                }
            }
        }

        private void UpdateDayNightAndSky(WorldSimulationCore core)
        {
            float h = core.TimeOfDayHours;
            // Sun elevation: 0 at 06:00 and 18:00, +68deg peak at 12:30
            float sunAngleRad = ((h - 6f) / 24f) * Mathf.PI * 2f;
            float sunElev = Mathf.Sin(sunAngleRad);
            float sunHoriz = Mathf.Cos(sunAngleRad);
            Vector3 sunDir = new Vector3(sunHoriz * 0.72f, sunElev, sunHoriz * 0.48f - 0.35f).normalized;
            Vector3 moonDir = (-sunDir + new Vector3(0.15f, 0.2f, 0.1f)).normalized;

            float dayFactor = Mathf.Clamp01((sunElev + 0.08f) / 0.45f);
            float golden = Mathf.Clamp01(1f - Mathf.Abs(sunElev - 0.10f) * 4.5f) * (1f - core.CloudCoverage * 0.5f);
            float storm = Mathf.Clamp01(core.CloudCoverage * 0.8f + core.RainIntensity * 0.55f);

            Color zenithDay = new Color(0.11f, 0.34f, 0.78f);
            Color zenithSunset = new Color(0.18f, 0.22f, 0.48f); // Cool dusk blue-violet sky contrasting warm sun!
            Color zenithNight = new Color(0.025f, 0.045f, 0.11f);
            Color zenithStorm = new Color(0.15f, 0.19f, 0.24f);

            Color horizDay = new Color(0.56f, 0.76f, 0.94f);
            Color horizSunset = new Color(0.92f, 0.56f, 0.36f);
            Color horizNight = new Color(0.06f, 0.10f, 0.19f);
            Color horizStorm = new Color(0.32f, 0.37f, 0.42f);

            Color zCol = Color.Lerp(zenithNight, zenithDay, dayFactor);
            zCol = Color.Lerp(zCol, zenithSunset, golden * 0.72f);
            zCol = Color.Lerp(zCol, zenithStorm, storm * dayFactor * 0.82f);

            Color hCol = Color.Lerp(horizNight, horizDay, dayFactor);
            hCol = Color.Lerp(hCol, horizSunset, golden * 0.78f);
            hCol = Color.Lerp(hCol, horizStorm, storm * dayFactor * 0.80f);

            Color sunCol = Color.Lerp(new Color(0.45f, 0.58f, 0.82f), new Color(1.0f, 0.96f, 0.89f), dayFactor);
            sunCol = Color.Lerp(sunCol, new Color(1.0f, 0.68f, 0.38f), golden * 0.72f);

            if (skyMaterial != null)
            {
                if (RenderSettings.skybox != skyMaterial) RenderSettings.skybox = skyMaterial;
                skyMaterial.SetColor(PropZenith, zCol);
                skyMaterial.SetColor(PropHorizon, hCol);
                skyMaterial.SetColor(PropSunColor, sunCol);
                skyMaterial.SetColor(PropCloudColor, Color.Lerp(Color.Lerp(new Color(0.22f, 0.26f, 0.35f), Color.white, dayFactor), new Color(0.38f, 0.42f, 0.46f), storm * 0.85f));
                Shader.SetGlobalVector(PropSunDir, sunDir);
                Shader.SetGlobalVector(PropMoonDir, moonDir);
                Shader.SetGlobalFloat(PropCloudCov, core.CloudCoverage);
                Shader.SetGlobalFloat(PropStars, (1f - dayFactor) * (1f - core.CloudCoverage * 0.75f));
                Shader.SetGlobalFloat(PropAurora, core.AuroraActive ? Mathf.Clamp01(0.45f + (1f - dayFactor) * 0.55f) : 0f);
                Shader.SetGlobalFloat(PropLightning, core.LightningFlash);
                float nightExp = Mathf.Lerp(0.12f, 1.0f, dayFactor) * (1f - storm * 0.30f);
                Shader.SetGlobalFloat(PropNightHdriExp, nightExp);
                if (skyMaterial.HasProperty(PropNightHdriExp)) skyMaterial.SetFloat(PropNightHdriExp, nightExp);
            }

            if (mainDirectionalLight != null)
            {
                bool isDay = sunElev > -0.02f;
                Vector3 activeDir = isDay ? -sunDir : -moonDir;
                if (activeDir.y > -0.1f) activeDir.y = -0.18f;
                mainDirectionalLight.transform.forward = activeDir.normalized;
                float flashBoost = core.LightningFlash * 2.2f;
                float dayInt = Mathf.Lerp(0.24f, 1.48f, dayFactor) * (1f - storm * 0.44f);
                mainDirectionalLight.intensity = dayInt + flashBoost;
                mainDirectionalLight.color = flashBoost > 0.2f ? new Color(0.84f, 0.90f, 1.0f) : sunCol;
            }

            if (nightMoonFillLight != null)
            {
                // Crisp starlit night shadows with warm lantern contrast (never milky daytime night!)
                nightMoonFillLight.intensity = Mathf.Lerp(0.26f, 0.21f, dayFactor) + storm * 0.14f;
                nightMoonFillLight.color = Color.Lerp(new Color(0.42f, 0.54f, 0.80f), new Color(0.86f,0.91f,1f), dayFactor);
            }
            if (localNightLights != null)
                foreach (Light light in localNightLights)
                    if (light != null)
                        light.enabled = core.VillageLightsOn;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = zCol * (0.48f + dayFactor * 0.46f);
            RenderSettings.ambientEquatorColor = Color.Lerp(hCol, zCol, 0.25f) * (0.42f + dayFactor * 0.58f);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.08f, 0.09f, 0.12f), new Color(0.22f, 0.22f, 0.19f), dayFactor);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Color.Lerp(hCol, new Color(0.55f, 0.62f, 0.68f), core.FogDensity * 0.65f);
            RenderSettings.fogDensity = Mathf.Lerp(0.00022f, 0.0115f, Mathf.Pow(core.FogDensity, 1.35f)) + core.DustLevel * 0.0014f;

            // Update dynamic skybox reflection probe smoothly on clear sky/time transitions (safe in URP 17 RenderGraph!)
            _probeRefreshTimer -= Time.unscaledDeltaTime;
            if (_probeRefreshTimer <= 0f && (Mathf.Abs(_lastProbeHour - h) > 0.25f || Mathf.Abs(_lastProbeCloud - core.CloudCoverage) > 0.10f))
            {
                _lastProbeHour = h;
                _lastProbeCloud = core.CloudCoverage;
                _probeRefreshTimer = 1.5f;
                DynamicGI.UpdateEnvironment();
            }

            // Branching 3D Lightning Bolt & Thunder
            UpdateLightningBolt(core);
        }

        private void UpdateLightningBolt(WorldSimulationCore core)
        {
            if (_boltCooldown > 0f) _boltCooldown -= Time.unscaledDeltaTime;
            if (_boltVisibleTimer > 0f)
            {
                _boltVisibleTimer -= Time.unscaledDeltaTime;
                if (_boltVisibleTimer <= 0f && lightningBoltRenderer != null)
                    lightningBoltRenderer.enabled = false;
            }

            if (core.LightningFlash > 0.55f && _boltCooldown <= 0f)
            {
                _boltCooldown = 1.8f;
                _boltVisibleTimer = 0.16f;
                if (lightningBoltRenderer != null)
                {
                    float peakX = UnityEngine.Random.Range(-115f, 115f);
                    float peakZ = UnityEngine.Random.Range(145f, 220f);
                    float topY = 175f;
                    float groundY = WorldTopology.SampleHeight(peakX, peakZ);
                    const int segs = 10;
                    lightningBoltRenderer.positionCount = segs;
                    for (int i = 0; i < segs; i++)
                    {
                        float t = i / (float)(segs - 1);
                        float jitter = (i == 0 || i == segs - 1) ? 0f : 7.5f;
                        lightningBoltRenderer.SetPosition(i, new Vector3(
                            peakX + UnityEngine.Random.Range(-jitter, jitter),
                            Mathf.Lerp(topY, groundY, t),
                            peakZ + UnityEngine.Random.Range(-jitter, jitter)));
                    }
                    lightningBoltRenderer.enabled = true;
                }
                if (thunderAudioSource != null && thunderAudioSource.clip != null)
                {
                    if (thunderAudioSource.clip.loadState == AudioDataLoadState.Unloaded) thunderAudioSource.clip.LoadAudioData();
                    thunderAudioSource.PlayOneShot(thunderAudioSource.clip, 0.85f);
                }
            }
        }

        Material rainMaterial;
        Texture2D rainMask;
        bool localRain;
        const float DropSpeed = 17f;
        const float RainHeight = 11f;

        public void ConfigureValleyRain()
        {
            if (!rainParticles) return;
            if(localRain) return;
            localRain = true;
            var main = rainParticles.main;
            main.startSpeed = 0;
            main.startLifetime = 1.1f;
            main.startSize = new ParticleSystem.MinMaxCurve(.017f, .043f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(.72f,.82f,.91f,.32f), new Color(.95f,.97f,1f,.68f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var shape = rainParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(27f, 1.5f, 27f);
            var velocity = rainParticles.velocityOverLifetime;
            velocity.space = ParticleSystemSimulationSpace.World;
            var streaks = rainParticles.GetComponent<ParticleSystemRenderer>();
            streaks.velocityScale = .026f;
            streaks.lengthScale = 1.2f;
            streaks.maxParticleSize = .07f;
            // Stretch billboards run along texture U. A vertical mask on this
            // renderer compresses the drop to a dot even at terminal speed.
            rainMask = new Texture2D(128,32,TextureFormat.RGBA32,true) {wrapMode=TextureWrapMode.Clamp};
            var pixels = new Color32[128*32];
            for (int y=0; y<32; y++)
            for (int x=0; x<128; x++)
            {
                float u=(x+.5f)/128, v=((y+.5f)/32-.5f)*6;
                float alpha=Mathf.Exp(-v*v)*Mathf.Sin(Mathf.PI*u);
                pixels[y*128+x]=new Color(1,1,1,alpha);
            }
            rainMask.SetPixels32(pixels);
            rainMask.Apply(true,true);
            rainMaterial = new Material(streaks.sharedMaterial);
            rainMaterial.mainTexture = rainMask;
            streaks.sharedMaterial = rainMaterial;
            var contact=rainParticles.collision;
            contact.enabled=true;
            contact.type=ParticleSystemCollisionType.World;
            contact.mode=ParticleSystemCollisionMode.Collision3D;
            contact.quality=ParticleSystemCollisionQuality.Medium;
            contact.voxelSize=.4f;
            contact.lifetimeLoss=1;
            contact.radiusScale=.15f;
            contact.enableDynamicColliders=false;
            if (!rainSplashParticles) return;
            ClearPS(rainSplashParticles);
            rainSplashParticles.transform.SetParent(rainParticles.transform,false);
            rainSplashParticles.transform.localPosition=Vector3.zero;
            var splash=rainSplashParticles.main;
            splash.loop=false;
            splash.playOnAwake=false;
            splash.simulationSpace=ParticleSystemSimulationSpace.World;
            splash.startSpeed=0;
            splash.startLifetime=.15f;
            splash.startSize=new ParticleSystem.MinMaxCurve(.045f,.105f);
            splash.gravityModifier=1;
            var scatter=rainSplashParticles.shape;
            scatter.enabled=false;
            var lift=rainSplashParticles.velocityOverLifetime;
            lift.enabled=true;
            lift.space=ParticleSystemSimulationSpace.World;
            lift.x=new ParticleSystem.MinMaxCurve(-.38f,.38f);
            lift.y=new ParticleSystem.MinMaxCurve(.55f,1.07f);
            lift.z=new ParticleSystem.MinMaxCurve(-.38f,.38f);
            var spray=rainSplashParticles.emission;
            spray.enabled=true;
            spray.rateOverTime=0;
            spray.SetBursts(new[]{new ParticleSystem.Burst(0, (short)2)});
            var impacts=rainParticles.subEmitters;
            impacts.enabled=true;
            impacts.AddSubEmitter(rainSplashParticles,ParticleSystemSubEmitterType.Collision,
                ParticleSystemSubEmitterProperties.InheritNothing,.34f);
        }

        private void UpdateWeatherParticlesAndAudio(WorldSimulationCore core)
        {
            var cam = Camera.main;
            Vector3 followPos = cam != null ? cam.transform.position : Vector3.zero;
            float groundHeight = ExplorationSurface.GroundAt(explorationSurface, followPos);
            Vector3 weatherOrigin = new Vector3(
                Mathf.Clamp(followPos.x, -220f, 220f),
                Mathf.Max(followPos.y + 18f, groundHeight + 22f),
                Mathf.Clamp(followPos.z, -220f, 220f));

            float qMult = qualityManager != null ? qualityManager.ActiveParticleDensityMultiplier : 1.0f;
            float windRad = core.WindDirectionDeg * Mathf.Deg2Rad;
            Vector3 windVec = new Vector3(Mathf.Sin(windRad), 0f, Mathf.Cos(windRad)) * (core.WindStrength * 14f);

            if (localRain)
            {
                // Release upwind so drops reach the moving camera at eye level.
                var drift = windVec * .68f;
                var source = followPos + Vector3.up * RainHeight - drift * (RainHeight / DropSpeed);
                UpdatePrecipSystem(rainParticles, source, core.RainIntensity, 2400f * qMult, drift + Vector3.down * DropSpeed);
            }
            else UpdatePrecipSystem(rainParticles, weatherOrigin, core.RainIntensity, 1600f * qMult, windVec + Vector3.down * 24f);
            if (!localRain) UpdatePrecipSystem(rainSplashParticles, new Vector3(followPos.x, groundHeight + 0.4f, followPos.z), core.RainIntensity, 420f * qMult, Vector3.up * 1.4f);
            UpdatePrecipSystem(snowParticles, weatherOrigin, core.SnowIntensity, 950f * qMult, windVec * 0.7f + Vector3.down * 3.8f);
            UpdatePrecipSystem(hailParticles, weatherOrigin, core.HailIntensity, 700f * qMult, windVec * 0.85f + Vector3.down * 30f);
            UpdatePrecipSystem(dustParticles, new Vector3(followPos.x, groundHeight + 3.5f, followPos.z), core.DustLevel, 240f * qMult, windVec * 0.9f);

            // Stop generating impact particles below the visible flow threshold.
            UpdateImpactDrops(core,qMult,windVec);
            float turbulence = Mathf.InverseLerp(0.03f, 0.65f, core.WaterfallFlow);
            if (mistParticles != null)
            {
                var em = mistParticles.emission;
                em.rateOverTime = (14f + core.WaterfallFlow * 68f) * Mathf.Sqrt(turbulence) * qMult;
            }
            if (waterfallSprayParticles != null)
            {
                var em = waterfallSprayParticles.emission;
                em.rateOverTime = (14f + core.WaterfallFlow * 72f) * turbulence * qMult;
            }

            BlendLoopAudio(rainAudioSource, Mathf.Clamp01(core.RainIntensity * 0.75f + core.HailIntensity * 0.65f));
            BlendLoopAudio(waterAudioSource, Mathf.Clamp01(0.16f + core.WaterfallFlow * 0.48f) * (1f - core.SurfaceIceCoverage * 0.75f));
            BlendLoopAudio(windAudioSource, Mathf.Clamp01((core.WindStrength - 0.12f) * 0.72f));

            bool dayBirds = core.TimeOfDayHours > 5.8f && core.TimeOfDayHours < 19.8f
                            && core.RainIntensity < 0.25f && core.SnowIntensity < 0.25f && core.Season != SeasonType.Winter;
            BlendLoopAudio(birdsAudioSource, dayBirds ? 0.34f * (1f - core.WindStrength * 0.5f) : 0f);

            bool nightCrickets = (core.TimeOfDayHours < 6.2f || core.TimeOfDayHours > 18.8f)
                                 && core.RainIntensity < 0.25f && core.SnowIntensity < 0.25f && core.Season != SeasonType.Winter;
            BlendLoopAudio(cricketsAudioSource, nightCrickets ? 0.16f * (1f - core.WindStrength * 0.45f) : 0f);
        }

        private static void BlendLoopAudio(AudioSource src, float targetVol)
        {
            if (src == null || src.clip == null) return;
            if (targetVol > 0.02f && src.clip.loadState == AudioDataLoadState.Unloaded) src.clip.LoadAudioData();
            src.volume = Mathf.MoveTowards(src.volume, targetVol, Time.deltaTime * 1.4f);
            if (targetVol > 0.02f && !src.isPlaying) src.Play();
            else if (targetVol <= 0.01f && src.isPlaying && src.volume <= 0.015f) src.Pause();
        }

        private static void UpdatePrecipSystem(ParticleSystem ps, Vector3 origin, float intensity, float maxRate, Vector3 vel)
        {
            if (ps == null) return;
            ps.transform.position = origin;
            var em = ps.emission;
            em.rateOverTime = intensity > 0.02f ? intensity * maxRate : 0f;
            var v = ps.velocityOverLifetime;
            v.enabled = true;
            v.x = vel.x;
            v.y = vel.y;
            v.z = vel.z;
            if (intensity > 0.02f && !ps.isPlaying) ps.Play();
        }
    }
}
