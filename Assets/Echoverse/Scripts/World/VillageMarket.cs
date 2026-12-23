using System.Collections.Generic;
using Echoverse.Exploration;
using UnityEngine;

namespace Echoverse.World
{
    // Two merchant families share the square. All routes run along clear lanes beside the well.
    public sealed partial class VillageMarket : MonoBehaviour
    {
        // Sample the source skeleton once. Directions in actor space transfer
        // across different bind rotations without copying scales or root motion.
        sealed class ArmTrack
        {
            readonly Vector3[] upper, lower;
            public readonly float duration;
            public ArmTrack(GameObject rig, AnimationClip clip)
            {
                duration=clip.length;
                int frames=Mathf.CeilToInt(duration*30);
                upper=new Vector3[frames+1];
                lower=new Vector3[frames+1];
                var bones=rig.GetComponentsInChildren<Transform>(true);
                Transform Bone(string name)=>System.Array.Find(bones,b=>b.name==name);
                var shoulder=Bone("upperarm_l");
                var elbow=Bone("lowerarm_l");
                var wrist=Bone("hand_l");
                for(int i=0;i<=frames;i++)
                {
                    clip.SampleAnimation(rig,duration*i/frames);
                    upper[i]=(elbow.position-shoulder.position).normalized;
                    lower[i]=(wrist.position-elbow.position).normalized;
                }
            }

            public void Pose(Resident person,float time,float weight)
            {
                if(weight<=0 || !person.shoulder || !person.elbow || !person.wrist) return;
                float t=Mathf.Clamp01(time/duration)*(upper.Length-1);
                int i=Mathf.Min((int)t,upper.Length-2);
                Align(person.shoulder,person.elbow,upper);
                Align(person.elbow,person.wrist,lower);
                void Align(Transform joint,Transform child,Vector3[] samples)
                {
                    var goal=person.body.TransformDirection(Vector3.Lerp(samples[i],samples[i+1],t-i));
                    var delta=Quaternion.FromToRotation(child.position-joint.position,goal);
                    joint.rotation=Quaternion.Slerp(Quaternion.identity,delta,weight)*joint.rotation;
                }
            }
        }

        ArmTrack reach,rest;
        public int VendorsWorking {get;private set;}
        public bool HasWorkMotion => reach!=null && rest!=null;

        enum Trade { Vendor, Porter, Buyer }

        sealed class Resident
        {
            public Life life;
            public Transform body;
            public Animator animator;
            public string activeRequestId, currentReason, lastEmotion = "calm";
            public List<string> activePlanSteps = new();
            public Transform head, arm, rightElbow, hand, basket, shoulder, elbow, wrist;
            public float restBlend,workClock,cycle,lookDown;
            public Vector3 counterDirection, fruitHome;
            public Transform fruit;
            public float grip;
            public Trade trade;
            public string talkingTo;
            public float socialRest;
            public ValleyOrder order;
            public Vector3 destination;
            public float remaining, orderTime;
            public float phase, glance, glanceTimer, glanceGoal, routeFraction=1;
            public System.Random choices;
            public float Range(float low,float high) => Mathf.Lerp(low,high,(float)choices.NextDouble());
            public Vector3 stall, stop, facing, focus;
            public string settlement;
            public float wait, pace;
            public bool returning;
            public Resident partner;
            public bool speaking;
            public float turn, duration, cooldown;
            public System.Random social, reactions;
            public bool acknowledged, wave;
            public float greeting, greetingLength, shield, rainThreshold, brace, delay, tuck;
        }

        readonly List<Mesh> produceMeshes = new();
        readonly List<Resident> people = new();
        readonly List<Material> materials = new();
        WorldSimulationCore core;
        ValleyAI brain;
        PlayerCharacterController explorer;
        bool sheltered;
        public bool SeekingShelter => sheltered;
        public int AtCover { get; private set; }
        public int Population => people.Count;
        public int ShelteredIn(string place) => people.FindAll(p => p.settlement==place &&
            (p.body.position-p.stall).sqrMagnitude<0.01f).Count;

        void Start()
        {
            var player = FindFirstObjectByType<PlayerCharacterController>();
            if (!player || !player.visualRoot) return;
            explorer=player;
            brain=gameObject.AddComponent<ValleyAI>();
            gameObject.AddComponent<LittleListener>();
            if(!GetComponent<VillagePersistence>()) gameObject.AddComponent<VillagePersistence>();
            if(!GetComponent<Echoverse.UI.ValleyStudioUI>()) gameObject.AddComponent<Echoverse.UI.ValleyStudioUI>();
            if(!GetComponent<Echoverse.Systems.SmartDirector>()) gameObject.AddComponent<Echoverse.Systems.SmartDirector>();
            if(!GetComponent<ValleyAcoustics>()) gameObject.AddComponent<ValleyAcoustics>();
            core = WorldEngineHub.Instance.Core;
            var tailor = gameObject.AddComponent<ValleyTailor>();
            tailor.Fit(player.visualRoot,0,new Color32(48,85,87,255));
            Color32[] dyes = {
                new(62,90,80,255), new(153,110,56,255), new(121,56,41,255), new(69,88,107,255),
                new(117,83,71,255), new(102,103,67,255), new(88,68,94,255), new(138,118,52,255),
                new(58,72,96,255), new(126,74,62,255), new(78,94,68,255), new(104,92,84,255)
            };
            var timber = Paint(0x583522);
            var cream = Paint(0xF1DCAD);
            var apple = Paint(0xB33B21);
            var pear = Paint(0xB29B40);
            var appleMesh=FruitShape(false);
            var pearMesh=FruitShape(true);
            var valley=GetComponent<LivingValley>();
            if(valley.motionRig && valley.reachMotion && valley.restMotion)
            {
                var source=Instantiate(valley.motionRig);
                try
                {
                    reach=new ArmTrack(source,valley.reachMotion);
                    rest=new ArmTrack(source,valley.restMotion);
                }
                finally { Destroy(source); }
            }
            var sites = new[] {new Vector2(96,-76),new Vector2(96,-76),new Vector2(109,-124),new Vector2(-122,-159)};
            string[] names={"Bell Square","Bell Square","Orchard End","Mill Hill"};
            BuildHamlet(valley,sites[2],names[2],false,timber);
            BuildHamlet(valley,sites[3],names[3],true,timber);
            gameObject.AddComponent<CottageWorkshop>().Dress(valley);
            for (int side = 0; side < sites.Length; side++)
            {
                var site=sites[side];
                float sign = side%2 == 0 ? 1 : -1;
                float x=site.x-sign*(side<2?10:4.7f);
                var booth = new GameObject(side == 0 ? "Orchard market" : "Harvest market").transform;
                booth.SetParent(transform, false);
                booth.position = Ground(x, site.y);
                booth.rotation = Quaternion.Euler(0, sign * 90, 0);
                var canvas = Paint(new[]{0x914329,0x365A50,0x87703D,0x675344}[side]);
                foreach (float u in new[] {-2.1f,2.1f})
                    foreach (float v in new[] {-1.1f,1.1f})
                        Part(booth,timber,new(u,1.26f,v),new(0.11f,2.72f,0.11f),true);
                for (int i=0; i<13; i++)
                {
                    var stripe = i%2==0 ? canvas : cream;
                    float u = (i-6)*0.38f;
                    for (int j=-1; j<=1; j+=2)
                    {
                        Part(booth,stripe,new(u,2.81f,j*0.75f),new(0.382f,0.055f,1.61f)).localRotation=Quaternion.Euler(20*j,0,0);
                        Part(booth,stripe,new(u,2.43f,j*1.49f),new(0.382f,0.26f,0.05f));
                    }
                }
                Part(booth,timber,new(0,2.55f,0),new(4.5f,0.15f,0.14f));
                Part(booth,timber,new(0,0.42f,-0.89f),new(4.1f,0.86f,0.62f),true);
                Part(booth,cream,new(0,0.86f,-0.89f),new(4.2f,0.06f,0.7f));
                var fruit=Stock(booth,side,timber,apple,pear,appleMesh,pearMesh);

                for(int lane=0;lane<3;lane++)
                {
                    int id=side*3+lane;
                    float z=site.y+(lane-1)*1.44f;
                    var stall=Ground(x+sign*(lane==0?-.235f:.2f),z);
                    var stop=Ground(x+sign*(lane==0?2.8f+side*.35f:lane==1?7.8f:6.6f),z+(lane-1)*(lane==2?1.25f:.52f));
                    var body=Instantiate(player.visualRoot,transform);
                    body.name="Resident_"+id+"_"+names[side].Replace(" ","");
                    body.gameObject.SetActive(true);
                    float hScale = 0.90f + 0.032f * (id % 6);
                    float wScale = hScale * (id % 3 == 0 ? 1.045f : id % 3 == 1 ? 0.965f : 1.0f);
                    body.localScale = new Vector3(body.localScale.x * wScale, body.localScale.y * hScale, body.localScale.z * wScale);
                    var spawn=Vector3.Lerp(stall,stop,0.16f*(id%6));
                    body.SetPositionAndRotation(Ground(spawn.x,spawn.z),Quaternion.LookRotation(stop-stall));
                    var animator=body.GetComponentInChildren<Animator>();
                    animator.applyRootMotion=false;
                    animator.SetBool("Grounded",true);
                    tailor.Fit(body,id+1,dyes[id % dyes.Length]);
                    foreach(var r in body.GetComponentsInChildren<Renderer>(true))
                    {
                        r.enabled=true;
                        r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;

                    }
                    Transform basket=null;
                    if(lane==1)
                    {
                        basket=new GameObject("Produce pail").transform;
                        basket.SetParent(transform,false);
                        Part(basket,timber,new(0,-.25f,0),new(.24f,.108f,.24f),false,PrimitiveType.Cylinder);
                        for(int j=-1;j<=1;j+=2)
                            Part(basket,timber,new(j*.11f,-.09f,0),new(.014f,.18f,.014f));
                        Part(basket,timber,Vector3.zero,new(.24f,.018f,.018f));
                        for(int j=0;j<5;j++)
                            Part(basket,j%2==0?apple:pear,new(.07f*Mathf.Cos(j*1.26f),-.136f,.07f*Mathf.Sin(j*1.26f)),Vector3.one*.083f,false,PrimitiveType.Sphere);
                    }
                    people.Add(new Resident {body=body, animator=animator,stall=stall,stop=stop,
                        counterDirection=-sign*Vector3.right,
                        fruit=lane==0?fruit:null,fruitHome=fruit.position,
                        shoulder=System.Array.Find(body.GetComponentsInChildren<Transform>(),t=>t.name=="LeftArm"),
                        elbow=System.Array.Find(body.GetComponentsInChildren<Transform>(),t=>t.name=="LeftForeArm"),
                        wrist=System.Array.Find(body.GetComponentsInChildren<Transform>(),t=>t.name=="LeftHand"),
                        basket=basket, hand=System.Array.Find(body.GetComponentsInChildren<Transform>(),t=>t.name=="RightHand"),
                        head=System.Array.Find(body.GetComponentsInChildren<Transform>(),t=>t.name=="Head"),
                        arm=System.Array.Find(body.GetComponentsInChildren<Transform>(),t=>t.name=="RightArm"),
                        rightElbow=System.Array.Find(body.GetComponentsInChildren<Transform>(),t=>t.name=="RightForeArm"),
                        reactions=new System.Random(743+id*173), rainThreshold=.34f+.065f*(id%6),
                        social=new System.Random(5039+id*97), choices=new System.Random(1811+id*7919), trade=(Trade)lane, settlement=names[side],focus=new Vector3(site.x,0,site.y+2),
                        phase=(id%6)*1.57f, pace=1.05f+(id%6)*0.087f,wait=0.54f*(id%6), facing=Vector3.right*sign});
                }
            }
            BuildLife();
            var travelers = gameObject.GetComponent<ValleyTravelers>() ?? gameObject.AddComponent<ValleyTravelers>();
            travelers.Populate(player.visualRoot.gameObject, tailor);
        }

        // A dimpled apple and a tapered pear, including a short tilted stalk.
        Mesh FruitShape(bool pear)
        {
            var v=new List<Vector3>();
            var indices=new List<int>();
            const int sides=12;
            void Ring(float radius,float y,float lean=0)
            {
                int start=v.Count;
                for(int i=0;i<sides;i++)
                {
                    float a=i*2*Mathf.PI/sides;
                    float r=radius*(1+.037f*Mathf.Cos(5*a));
                    v.Add(new Vector3(r*Mathf.Sin(a)+lean,y,r*Mathf.Cos(a)));
                    if(start==0) continue;
                    int a0=start+i,b0=start+(i+1)%sides;
                    indices.AddRange(new[]{a0-sides,b0-sides,a0,a0,b0-sides,b0});
                }
            }
            Ring(0,.004f);Ring(.025f,0);Ring(.042f,.018f);Ring(.048f,.041f);
            Ring(pear?.034f:.046f,.065f);Ring(pear?.022f:.033f,.079f);
            if(pear) Ring(.016f,.108f,.004f);
            float top=pear?.105f:.074f;
            Ring(.003f,top);Ring(.002f,top+.019f,.006f);Ring(0,top+.02f,.006f);
            var mesh=new Mesh{name=pear?"Pear":"Apple"};
            mesh.SetVertices(v);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();
            produceMeshes.Add(mesh);
            return mesh;
        }

        Transform Stock(Transform booth,int side,Material oak,Material apple,Material pear,Mesh appleMesh,Mesh pearMesh)
        {
            var rng=new System.Random(side+1842);
            Transform Display(Mesh mesh,Material material)
            {
                var o=new GameObject(mesh.name);
                o.transform.SetParent(booth,false);
                o.AddComponent<MeshFilter>().sharedMesh=mesh;
                o.AddComponent<MeshRenderer>().sharedMaterial=material;
                return o.transform;
            }
            for(int bin=0;bin<3;bin++)
            {
                var center=new Vector3((bin-1)*1.29f,.9f,-.94f);
                Part(booth,oak,center,new(1.24f,.035f,.52f));
                for(int s=-1;s<=1;s+=2)
                {
                    Part(booth,oak,center+new Vector3(.61f*s,.053f,0),new(.024f,.12f,.53f));
                    Part(booth,oak,center+new Vector3(0,.025f,.255f*s),new(1.23f,.07f,.019f));
                }
                bool green=(bin+side)%2==1;
                var items=new List<CombineInstance>();
                for(int i=0;i<10;i++)
                for(int j=0;j<4;j++)
                {
                    if(rng.Next(10)==0) continue;
                    var pos=center+new Vector3((i-4.5f)*.115f+rng.Next(-6,7)*.001f,.018f,
                        (j-1.5f)*.113f+rng.Next(-6,7)*.001f);
                    var rotation=Quaternion.Euler(rng.Next(-9,10),rng.Next(360),rng.Next(-8,9));
                    float size=.78f+.31f*(float)rng.NextDouble();
                    items.Add(new CombineInstance{mesh=green?pearMesh:appleMesh,
                        transform=Matrix4x4.TRS(pos,rotation,Vector3.one*size)});
                }
                var stock=new Mesh{name="Harvest tray"};
                stock.CombineMeshes(items.ToArray());
                produceMeshes.Add(stock);
                Display(stock,green?pear:apple);
            }
            var sample=Display(appleMesh,apple);
            sample.name="Inspection apple";
            sample.localPosition=new Vector3(side%2==0?1.62f:-1.26f,.89f,-.62f);
            return sample;
        }

        void BuildHamlet(LivingValley v,Vector2 site,string name,bool hill,Material oak)
        {
            var root=new GameObject(name).transform;
            root.SetParent(transform,false);
            root.position=Ground(site.x,site.y);
            Transform Put(GameObject asset,float x,float z,float yaw,float scale=1)
            {
                var item=Instantiate(asset,root).transform;
                item.position=Ground(site.x+x,site.y+z)-Vector3.up*.07f;
                item.rotation=Quaternion.Euler(0,yaw,0);
                item.localScale*=scale;
                return item;
            }
            Put(hill?v.millHouse:v.cottage,-7,8,168,.86f);
            Put(hill?v.cottage:v.farmhouse,7,8,204,.87f);
            Put(v.farmhouse,hill?12:-13,-3,hill?-83:85,.84f);
            Put(v.cart,hill?-7:7,-3,hill?115:42);
            Put(v.bench,0,4,174);
            Put(v.lantern,hill?2:-2,3,0);
            var staves=Paint(0xFFFFFF);
            staves.mainTexture=v.caskColour;
            staves.SetTexture("_BumpMap",v.caskNormal);
            staves.EnableKeyword("_NORMALMAP");
            for(int i=0;i<2;i++)
            {
                var cask=Put(v.cooperedCask,-9.42f-i*.73f,5.2f+i*.29f,42+i*76,1-i*.13f);
                cask.position+=Vector3.up*.063f;
                foreach(var r in cask.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial=staves;
                var solid=cask.gameObject.AddComponent<CapsuleCollider>();
                solid.center=Vector3.up*.44f;
                solid.radius=.35f;
                solid.height=.88f;
            }
            Put(v.sacks,-9.83f,4.46f,14,.94f);
            for(int i=0;i<4;i++)
            {
                Put(v.fence,(hill?-1:1)*(6+i*2.4f),-6,0);
                Put(v.fern,8.14f+i*.51f,4.05f+i*.17f,i*55);
            }
            // Kitchen beds on the far side of the lane from the cart.
            var soil=Paint(0x493323);
            for(int row=0;row<2;row++)
            {
                var centre=new Vector3(hill?5:-5,.055f,-5.4f-row*1.15f);
                Part(root,soil,centre,new(3.6f,.16f,.92f));
                for(int s=-1;s<=1;s+=2)
                {
                    Part(root,oak,centre+Vector3.forward*s*.47f,new(3.7f,.29f,.07f));
                    Part(root,oak,centre+Vector3.right*s*1.82f,new(.07f,.29f,.91f));
                }
                for(int j=0;j<6;j++)
                    Put(v.fern,centre.x+(j-2.5f)*.56f,centre.z+.08f*Mathf.Sin(j),j*137,.34f+.06f*((j+row)%3)).position+=Vector3.up*.17f;
            }
            // Split firewood stacked on alternating courses beside the houses.
            for(int row=0;row<4;row++)
                for(int i=0;i<7-row;i++)
                {
                    float x=8.48f+.17f*i+.085f*row;
                    var local=Ground(site.x+x,site.y+5.62f)-root.position;
                    var log=Part(root,v.joinery,local+Vector3.up*(.08f+.145f*row),new(.17f,.34f,.17f),false,PrimitiveType.Cylinder);
                    log.localRotation=Quaternion.Euler(90,0,0);
                }
        }

        static Vector3 Ground(float x,float z) => new(x,WorldTopology.SampleHeight(x,z),z);

        Material Paint(int rgb)
        {
            var mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.color=new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
            mat.SetFloat("_Smoothness",0.2f);
            materials.Add(mat);
            return mat;
        }

        static Transform Part(Transform parent, Material material, Vector3 p, Vector3 size,
            bool solid=false, PrimitiveType shape=PrimitiveType.Cube)
        {
            var part=GameObject.CreatePrimitive(shape);
            if(!solid) Destroy(part.GetComponent<Collider>());
            part.GetComponent<Renderer>().sharedMaterial=material;
            part.transform.SetParent(parent,false);
            part.transform.localPosition=p;
            part.transform.localScale=size;
            return part.transform;
        }

        // Steer around the nearest occupied space on the remaining route. The tangent
        // leads past the obstacle without replacing the resident's actual destination.
        Vector3 Passage(Resident person, Vector3 delta)
        {
            var origin=person.body.position;
            float distance=delta.magnitude;
            var forward=delta/distance;
            var right=Vector3.Cross(Vector3.up,forward);
            float nearest=3.2f;
            Vector3 course=forward;
            void Avoid(Vector3 center,float radius)
            {
                var relative=center-origin;
                if(Mathf.Abs(relative.y)>2.2f) return;
                relative.y=0;
                float along=Vector3.Dot(relative,forward);
                float lateral=Vector3.Dot(relative,right);
                if(along<=0 || along>=nearest || Mathf.Abs(lateral)>=radius) return;
                if((relative-delta).sqrMagnitude<radius*radius)
                {
                    // A person is standing at the destination. Wait for room without
                    // starting a trade or counting this resident as already sheltered.
                    if(relative.sqrMagnitude<Mathf.Pow(radius+.23f,2))
                    {
                        course=Vector3.zero;
                        nearest=along;
                    }
                    return;
                }
                if(along>distance) return;
                nearest=along;
                float d=relative.magnitude;
                var towards=relative/d;
                float side=lateral>0?-1:1;
                float sine=Mathf.Min(1,radius/d);
                course=towards*Mathf.Sqrt(1-sine*sine)
                    +Vector3.Cross(Vector3.up,towards)*(side*sine);
                if(d<radius) course=(course-towards*(radius-d)*2).normalized;
            }
            if(explorer && !explorer.IsBoating)
                Avoid(explorer.transform.position,explorer.IsMounted?1.65f:1.04f);
            foreach(var other in people)
                if(other!=person && other.settlement==person.settlement)
                    Avoid(other.body.position,.82f);
            return course;
        }

        public int Conversing { get; private set; }

        // Only pair neighbours already under the same awning. Keep the social
        // random stream independent from route selection and weather reaction time.
        void ShelterTalk(float dt,bool active)
        {
            Conversing=0;
            foreach(var p in people)
            {
                p.cooldown=Mathf.Max(0,p.cooldown-dt);
                if(p.partner==null) continue;
                p.turn+=dt;
                if(active && p.turn<p.duration) continue;
                p.partner=null;
                p.cooldown=1.2f+3*(float)p.social.NextDouble();
            }
            if(!active) return;
            bool Ready(Resident p)=>p.partner==null && p.cooldown<=0 && p.returning &&
                p.wait<=0 && (p.body.position-p.stall).sqrMagnitude<=.003f;
            foreach(var p in people)
            {
                if(!Ready(p)) continue;
                Resident neighbour=null;
                foreach(var other in people)
                    if(other!=p && other.settlement==p.settlement && Ready(other) &&
                       (other.stall-p.stall).sqrMagnitude<3.24f &&
                       (neighbour==null || p.social.NextDouble()<.5)) neighbour=other;
                if(neighbour==null) continue;
                p.partner=neighbour;
                neighbour.partner=p;
                p.speaking=p.social.NextDouble()<.5;
                neighbour.speaking=!p.speaking;
                p.turn=neighbour.turn=0;
                p.duration=neighbour.duration=3.5f+3*(float)p.social.NextDouble();
            }
            foreach(var p in people) if(p.partner!=null) Conversing++;
        }

        static readonly string[] Ids = {
            "bell_vendor_1","bell_porter_1","bell_buyer_1","bell_vendor_2","bell_porter_2","bell_buyer_2",
            "orchard_vendor_1","orchard_porter_1","orchard_buyer_1","mill_vendor_1","mill_porter_1","mill_buyer_1"
        };

        Resident Lookup(string id)
        {
            int i=System.Array.IndexOf(Ids,id);
            return i>=0 && i<people.Count ? people[i] : null;
        }

        // Keep per-resident approach positions so two people never fight for the same point.
        public bool Direct(ValleyOrder order)
        {
            var p=Lookup(order?.npc_id);
            if(p==null || !float.IsFinite(order.duration_sec)) return false;
            if(order.action=="fish" || order.action=="stroll" || order.action=="leave")
            {
                if(order.action=="leave") p.talkingTo=null;
                Depart(p,order.action=="fish");
            }
            if(order.action=="argue") { order.gesture="point"; order.speed_mode="idle"; }
            if(order.action=="watch") order.gesture="look_sky";
            if(order.action=="wave") order.gesture="wave";
            if(order.action=="stretch") order.gesture="shrug";
            if(order.action=="survey") order.gesture="point";
            p.order=order;
            p.remaining=Mathf.Clamp(order.duration_sec,1,45);
            p.orderTime=0;
            p.destination=order.target_location switch
            {
                "awning" or "stall" => p.stall,
                "square" => p.stop,
                "well" when p.settlement=="Bell Square" => p.stop,
                _ => p.body.position
            };
            if(order.action=="shelter" || order.action=="flee") p.destination=p.stall;
            if(!sheltered) p.wait=0;
            return true;
        }

        bool Navigate(Resident p, float dt, bool close, ref Vector3 target, ref float pace)
        {
            if(p.order==null) return false;
            p.remaining-=dt;
            p.orderTime+=dt;
            if(p.remaining<=0)
            {
                p.order=null;
                return false;
            }
            // Weather takes priority over a delayed response from a clear-weather conversation.
            if(close) return false;
            var order=p.order;
            target=p.destination;
            var leader=Lookup(order.follow_npc_id);
            if(leader!=null && leader!=p && leader.settlement==p.settlement &&
                leader.order!=null && string.IsNullOrEmpty(leader.order.follow_npc_id) &&
                (leader.stall-p.stall).sqrMagnitude<25 && order.action!="shelter" && order.action!="flee")
            {
                // Match progress along adjacent lanes, preserving lateral separation.
                var lane=leader.stop-leader.stall;
                float u=Vector3.Dot(leader.body.position-leader.stall,lane)/Mathf.Max(.01f,lane.sqrMagnitude);
                target=Vector3.Lerp(p.stall,p.stop,u);
            }
            pace*=order.speed_mode switch { "run"=>1.8f, "hurry"=>1.38f, _=>1f };
            if(order.speed_mode=="idle" && order.action!="flee" && order.action!="shelter") target=p.body.position;
            return true;
        }

        float Gesture(Resident p)
        {
            if(p.order==null || p.orderTime>2 || p.partner!=null) return 0;
            float u=p.orderTime*.5f;
            float w=Mathf.SmoothStep(0,1,Mathf.Min(u,1-u)*4);
            var g=p.order.gesture;
            if(g=="nod") return 15*w*Mathf.Pow(Mathf.Sin(u*6.28f),2);
            if(g=="look_sky") return -28*w;
            if(g=="shield_face" && p.shield>.05f) return 0;
            if(!p.shoulder || !p.elbow || !p.wrist) return 0;
            Vector3 upper,lower;
            switch(g)
            {
                case "point": upper=new(-.23f,-.15f,1); lower=new(.15f,.32f,1); break;
                case "wave": upper=new(-.63f,-.58f,.5f); lower=new(.28f*Mathf.Sin(14*u),1,.21f); break;
                case "shield_face": upper=new(-.2f,-.13f,.94f); lower=new(.57f,.82f,.07f); break;
                case "shrug": upper=new(-.45f,-1,.1f); lower=new(-.7f,.33f,.75f); break;
                default: return 0;
            }
            Aim(p.shoulder,p.elbow,upper);
            Aim(p.elbow,p.wrist,lower);
            return 0;
            void Aim(Transform joint, Transform end, Vector3 local)
            {
                var turn=Quaternion.FromToRotation(end.position-joint.position,p.body.TransformDirection(local));
                joint.rotation=Quaternion.Slerp(Quaternion.identity,turn,w)*joint.rotation;
            }
        }


        float nextGreeting;
        public int GreetingCount { get; private set; }
        public int ShieldingCount { get; private set; }

        // Pose only the free left arm after the locomotion and trade tracks.
        // A visitor must leave the square before the same resident greets again.
        float React(Resident p, float dt, bool close, bool walking, float rain)
        {
            var body=p.body;
            var offset=explorer ? explorer.transform.position-body.position : Vector3.zero;
            float range=offset.magnitude;
            if(range>7 || !explorer || explorer.IsBoating) p.acknowledged=false;
            bool visible=explorer && !explorer.IsBoating && range>.8f && range<5.4f &&
                Mathf.Abs(offset.y)<2 && Vector3.Dot(body.forward,offset)>.42f*range;
            bool available=p.order==null && !close && visible && !walking && p.partner==null && p.lookDown<.08f &&
                (p.trade!=Trade.Vendor || p.returning);
            if(available && !p.acknowledged && nextGreeting<=0 && p.wait>.85f)
            {
                p.acknowledged=true;
                p.wave=p.reactions.NextDouble()<(explorer.IsMounted?.8:.61);
                p.greeting=Mathf.Min(p.wait,p.wave?1.74f:1.02f);
                p.greetingLength=p.greeting;
                nextGreeting=2.4f+(float)p.reactions.NextDouble()*2;
                GreetingCount++;
            }
            p.greeting=Mathf.Max(0,p.greeting-dt);
            if(!available) p.greeting=0;
            float u=p.greeting>0 ? 1-p.greeting/p.greetingLength : 0;
            float envelope=Mathf.SmoothStep(0,1,Mathf.Min(u,1-u)*4);
            // Some travellers steady a hat in gusts, others tuck their chin
            // or shield their eyes. Keep the response consistent for this trip.
            bool gust=core.WindStrength>.78f;
            bool exposed=walking && close && (rain>p.rainThreshold || gust) &&
                (p.stall-body.position).sqrMagnitude>.65f;
            if(exposed) p.delay-=dt;
            bool wet=exposed && p.delay<=0 && (p.brace>.19f || gust);
            p.shield=Mathf.MoveTowards(p.shield,wet?1:0,dt*3.5f);
            if(p.shield>.45f) ShieldingCount++;
            float wave=p.wave?envelope:0;
            float weight=Mathf.Max(p.shield,wave);
            if(weight>0 && p.shoulder && p.elbow && p.wrist && p.partner==null)
            {
                float brim=gust?1:Mathf.SmoothStep(0,1,Mathf.InverseLerp(.42f,.79f,p.brace));
                var upper=Vector3.Lerp(new Vector3(-.21f,-.13f,.94f),new Vector3(-.55f,.16f,.80f),brim);
                var lower=Vector3.Lerp(new Vector3(.57f,.82f,.07f),new Vector3(.61f,.76f,-.36f),brim);
                var outArm=Vector3.Lerp(new Vector3(-.68f,-.57f,.52f),upper,p.shield);
                var forearm=Vector3.Lerp(new Vector3(.17f+.29f*Mathf.Sin(u*14),.94f,.16f),lower,p.shield);
                Aim(p.shoulder,p.elbow,outArm);
                Aim(p.elbow,p.wrist,forearm);
                void Aim(Transform joint,Transform end,Vector3 local)
                {
                    var turn=Quaternion.FromToRotation(end.position-joint.position,body.TransformDirection(local));
                    joint.rotation=Quaternion.Slerp(Quaternion.identity,turn,weight)*joint.rotation;
                }
            }
            p.tuck=Mathf.MoveTowards(p.tuck,exposed && !wet?13:0,dt*52);
            return (p.wave?4:14)*envelope+p.tuck+(13-8*p.brace)*p.shield;
        }

        void LateUpdate()
        {
            if(core==null) return;
            bool paused=core.LegacyEngine.Clock.IsPaused;
            float dt=paused ? 0 : Time.deltaTime;
            float rain=Mathf.Max(core.RainIntensity,Mathf.Max(core.HailIntensity,core.SnowIntensity));
            bool gale=core.WindStrength>(sheltered?.72f:.86f);
            float caution=Mathf.Max(core.FogDensity,core.SurfaceIceCoverage,core.DustLevel);
            bool close=gale || rain>(sheltered?0.08f:0.23f) || core.TimeOfDayHours<6 || core.TimeOfDayHours>=21;
            if(!paused) UpdateEconomy(dt);
            if(!paused) ShelterTalk(dt,close && sheltered && core.TimeOfDayHours>=6 &&
                core.TimeOfDayHours<21 && core.LightningFlash<.1f);
            nextGreeting=Mathf.Max(0,nextGreeting-dt);
            ShieldingCount=0;
            AtCover=0;
            Fishing=0;
            VendorsWorking=0;
            foreach(var person in people)
            {
                if(close!=sheltered)
                {
                    person.returning=close;
                    if(close)
                    {
                        person.brace=(float)person.reactions.NextDouble();
                        person.delay=.06f+.32f*(float)person.reactions.NextDouble();
                    }
                    person.wait=person.Range(0,close?.85f:.38f);
                }
                var target=person.returning ? person.stall : Vector3.Lerp(person.stall,person.stop,person.routeFraction);
                var body=person.body;
                float pace=(close?2.12f+person.pace*.36f:person.pace)*(1-.31f*caution);
                bool directed=Navigate(person,dt,close,ref target,ref pace);
                Day(person,dt);
                bool away=Travel(person,close,dt,ref target,ref pace);
                directed|=away;
                bool free=brain && brain.ResidentsOnline && !directed && !close;
                if(free) target=body.position;
                var peerTalking=Lookup(person.talkingTo);
                if(peerTalking!=null && !close && person.order==null) target=body.position;
                var delta=target-body.position;
                delta.y=0;
                bool walking=delta.sqrMagnitude>0.0025f && person.wait<=0;
                var course=walking && !paused ? Passage(person,delta) : Vector3.zero;
                bool waiting=walking && !paused && course==Vector3.zero;
                walking &= !waiting;
                person.animator.speed=paused?0:walking?pace/(close?2.05f:1.43f):1;
                person.animator.SetFloat("Speed",walking?(close?0.57f:0.42f):0,0.12f,dt);
                if(paused) { if(close && !away && delta.sqrMagnitude<=0.0025f) AtCover++; continue; }
                if(walking)
                {
                    var p=body.position+course*Mathf.Min(dt*pace,delta.magnitude);
                    body.position=Ground(p.x,p.z);
                    person.facing=course;
                }
                else if(waiting) person.facing=delta.normalized;
                else if(peerTalking!=null && (!close || delta.sqrMagnitude<=.0025f))
                {
                    var direction=Vector3.ProjectOnPlane(peerTalking.body.position-body.position,Vector3.up);
                    if(direction.sqrMagnitude>.01f) person.facing=direction.normalized;
                    if(close && !away) AtCover++;
                }
                else if(person.wait>0) person.wait-=dt;
                else if(away || free) { }
                else if(close) { AtCover++; person.facing=(person.stop-person.stall).normalized; }
                else if(directed && person.order != null)
                {
                    var peer=Lookup(person.order.look_at_npc_id);
                    if(peer!=null && peer!=person && peer.settlement==person.settlement)
                    {
                        var toward=Vector3.ProjectOnPlane(peer.body.position-body.position,Vector3.up);
                        if(toward.sqrMagnitude>.01f) person.facing=toward.normalized;
                    }
                }
                else
                {
                    // Inspect produce at the counter, then chat across the well.
                    person.facing=person.returning ? person.counterDirection : Vector3.ProjectOnPlane(person.focus-body.position,Vector3.up).normalized;
                    person.returning=!person.returning;
                    bool atCounter=!person.returning;
                    switch(person.trade)
                    {
                        case Trade.Vendor:
                            person.wait=atCounter?10f:1.6f;
                            person.workClock=-person.Range(.42f,1.43f);
                            person.cycle=person.Range(3.1f,4.6f);
                            break;
                        case Trade.Porter:
                            person.wait=atCounter?1.5f:2.3f;
                            break;
                        default:
                            person.wait=atCounter?3f:7f;
                            break;
                    }
                    person.wait=person.wait*person.Range(.68f,1.45f)+person.phase*.12f;
                    if(atCounter)
                        person.routeFraction=person.Range(person.trade==Trade.Porter?.86f:.56f,1);
                }
                if(person.partner!=null)
                {
                    var toward=Vector3.ProjectOnPlane(person.partner.body.position-body.position,Vector3.up);
                    person.facing=(toward.normalized+.28f*person.facing).normalized;
                }
                body.rotation=Quaternion.RotateTowards(body.rotation,Quaternion.LookRotation(person.facing),dt*320);
                if(!walking && !close && person.arm && person.wait>0)
                {
                    float gesture=Mathf.SmoothStep(0,1,Mathf.PingPong(person.wait,1));
                    if(person.trade==Trade.Buyer && person.returning && person.wait<2)
                        person.arm.localRotation*=Quaternion.Euler(0,0,-38*gesture);
                }
                if(HasWorkMotion)
                {
                    person.restBlend=Mathf.MoveTowards(person.restBlend,walking?0:.58f,dt*3);
                    rest.Pose(person,Mathf.Repeat(Time.time+person.phase,rest.duration),person.restBlend);
                    float work=0,grip=0;
                    bool atWork=person.order?.action=="work" && (body.position-person.stall).sqrMagnitude<.1f;
                    if(!walking && !close && (atWork || (!free && !away && !person.returning)) && person.trade==Trade.Vendor && person.cycle>0)
                    {
                        person.workClock+=dt;
                        float t=Mathf.Max(0,person.workClock);
                        if(t>person.cycle)
                        {
                            person.workClock=t=0;
                            person.cycle=person.Range(3.1f,4.6f);
                        }
                        work=Mathf.SmoothStep(0,1,Mathf.Min(t,Mathf.Min(atWork?person.remaining:person.wait,reach.duration-t))*4);
                        reach.Pose(person,t,work);
                        float phase=t/reach.duration;
                        grip=work*Mathf.SmoothStep(0,1,(phase-.18f)*10)*Mathf.SmoothStep(0,1,(.76f-phase)*9);
                        if(work>.8f) VendorsWorking++;
                    }
                    if(person.fruit)
                    {
                        person.grip=Mathf.MoveTowards(person.grip,grip,dt*7);
                        var palm=person.wrist.position+(person.wrist.position-person.elbow.position).normalized*.078f;
                        // Fruit origin is at the stem-opposite base. Nest the center
                        // against the inside of the left palm rather than under the wrist.
                        var held=palm+body.right*.043f-Vector3.up*.039f;
                        held.y=Mathf.Max(held.y,person.fruitHome.y);
                        person.fruit.position=Vector3.Lerp(person.fruitHome,held,person.grip);
                    }
                    person.lookDown=Mathf.MoveTowards(person.lookDown,work,dt*3);
                }
                float nod=React(person,dt,close,walking,rain);
                nod+=Gesture(person);
                CastLine(person);
                ActivityPose(person,dt);
                if(person.partner!=null)
                {
                    float stage=person.turn/person.duration;
                    float beat=Mathf.Repeat(stage*2,1);
                    bool speaker=person.speaking==(stage<.5f);
                    float pulse=Mathf.Sin(Mathf.PI*beat);
                    if(speaker && person.elbow && person.wrist)
                    {
                        Vector3 from=person.wrist.position-person.elbow.position;
                        var to=body.forward+body.up*(.18f+.24f*Mathf.Sin(beat*9))-body.right*.18f;
                        var raise=Quaternion.FromToRotation(from,to);
                        person.elbow.rotation=Quaternion.Slerp(Quaternion.identity,raise,.74f*pulse)*person.elbow.rotation;
                    }
                    else if(!speaker) nod=12*pulse*Mathf.Pow(Mathf.Sin(beat*6.28f),2);
                }
                if(person.basket)
                {
                    Vector3 handle=person.hand ? person.hand.position : body.TransformPoint(new Vector3(.34f,.87f,.1f));
                    person.basket.SetPositionAndRotation(handle+body.right*.05f,body.rotation);
                }
                if(person.head)
                {
                    person.glanceTimer-=dt;
                    if(person.glanceTimer<=0)
                    {
                        person.glanceTimer=person.Range(.9f,3.8f);
                        person.glanceGoal=person.Range(-31,31);
                    }
                    float look=person.partner!=null ? person.glanceGoal*.12f : walking ? person.glanceGoal*.22f : person.glanceGoal;
                    if(explorer && !close)
                    {
                        var offset=explorer.transform.position-body.position;
                        if(offset.sqrMagnitude<(person.greeting>0?30:7) && Vector3.Dot(offset,body.forward)>0)
                            look=Mathf.Clamp(Vector3.SignedAngle(body.forward,
                                Vector3.ProjectOnPlane(offset,Vector3.up),Vector3.up),-46,46);
                    }
                    person.glance=Mathf.MoveTowards(person.glance,look,dt*74);
                    float duck=Mathf.Max(core.LightningFlash,walking?Mathf.Max(core.HailIntensity,core.WindStrength-.42f):0);
                    person.head.localRotation*=Quaternion.Euler(nod+duck*19+person.lookDown*18,person.glance*(1-person.lookDown),0);
                }
            }
            sheltered=close;
        }

        void OnDestroy()
        {
            foreach(var m in materials) Destroy(m);
            foreach(var mesh in produceMeshes) Destroy(mesh);
        }
    }
}
