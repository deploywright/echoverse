using System.Collections.Generic;
using Echoverse.Exploration;
using UnityEngine;

namespace Echoverse.World
{
    // Two merchant families share the square. All routes run along clear lanes beside the well.
    public sealed class VillageMarket : MonoBehaviour
    {
        sealed class Resident
        {
            public Transform body;
            public Animator animator;
            public Transform head, arm;
            public float phase;
            public Vector3 stall, stop, facing;
            public float wait, pace;
            public bool returning;
        }

        readonly List<Resident> people = new();
        readonly List<Material> materials = new();
        WorldSimulationCore core;
        bool sheltered;
        public bool SeekingShelter => sheltered;
        public int AtCover { get; private set; }

        void Start()
        {
            var player = FindFirstObjectByType<PlayerCharacterController>();
            if (!player || !player.visualRoot) return;
            core = WorldEngineHub.Instance.Core;
            var tailor = gameObject.AddComponent<ValleyTailor>();
            tailor.Fit(player.visualRoot,0,new Color32(48,85,87,255));
            Color32[] dyes = { new(44,153,142,255), new(232,160,52,255), new(164,51,32,255),
                new(100,144,187,255), new(179,97,128,255), new(130,154,73,255) };
            var timber = Paint(0x583522);
            var cream = Paint(0xF1DCAD);
            var apple = Paint(0xB33B21);
            var pear = Paint(0xC6A536);
            for (int side = 0; side < 2; side++)
            {
                float x = side == 0 ? 86 : 106;
                float sign = side == 0 ? 1 : -1;
                var booth = new GameObject(side == 0 ? "Orchard market" : "Harvest market").transform;
                booth.SetParent(transform, false);
                booth.position = Ground(x, -76);
                booth.rotation = Quaternion.Euler(0, sign * 90, 0);
                var canvas = Paint(side == 0 ? 0xA5472A : 0x256358);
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
                for(int i=0;i<18;i++)
                    for(int j=0;j<2;j++)
                        Part(booth,(i/6+side)%2==0 ? apple : pear,new(-1.8f+i*0.21f,0.98f,-1+j*0.22f),
                            new(0.18f,0.17f,0.18f),false,PrimitiveType.Sphere);

                for(int lane=0;lane<3;lane++)
                {
                    int id=side*3+lane;
                    float z=-76+(lane-1)*1.44f;
                    var stall=Ground(x+sign*0.2f,z);
                    var stop=Ground(x+sign*(lane==1?7.8f:6.6f),z+(lane-1)*0.52f);
                    var body=Instantiate(player.visualRoot,transform);
                    body.name="Resident_"+id;
                    body.gameObject.SetActive(true);
                    body.localScale *= 0.9f+0.022f*id;
                    body.SetPositionAndRotation(Vector3.Lerp(stall,stop,0.16f*id),Quaternion.LookRotation(stop-stall));
                    var animator=body.GetComponentInChildren<Animator>();
                    animator.applyRootMotion=false;
                    animator.SetBool("Grounded",true);
                    tailor.Fit(body,id+1,dyes[id]);
                    foreach(var r in body.GetComponentsInChildren<Renderer>(true))
                    {
                        r.enabled=true;
                        r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;

                    }
                    people.Add(new Resident {body=body, animator=animator,stall=stall,stop=stop,
                        head=System.Array.Find(body.GetComponentsInChildren<Transform>(),t=>t.name=="Head"),
                        arm=System.Array.Find(body.GetComponentsInChildren<Transform>(),t=>t.name=="RightArm"),
                        phase=id*1.57f, pace=1.05f+id*0.087f,wait=0.54f*id, facing=Vector3.right*sign});
                }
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

        void LateUpdate()
        {
            if(core==null) return;
            bool paused=core.LegacyEngine.Clock.IsPaused;
            float dt=paused ? 0 : Time.deltaTime;
            float rain=Mathf.Max(core.RainIntensity,Mathf.Max(core.HailIntensity,core.SnowIntensity));
            bool close=rain>(sheltered?0.08f:0.23f) || core.TimeOfDayHours<6 || core.TimeOfDayHours>=21;
            AtCover=0;
            foreach(var person in people)
            {
                if(close!=sheltered) { person.returning=close; person.wait=0; }
                var target=person.returning ? person.stall : person.stop;
                var body=person.body;
                var delta=target-body.position;
                delta.y=0;
                bool walking=delta.sqrMagnitude>0.0025f && person.wait<=0;
                person.animator.speed=paused?0:walking?(close?1.28f:0.88f):1;
                person.animator.SetFloat("Speed",walking?(close?0.57f:0.42f):0,0.12f,dt);
                if(paused) { if(close && delta.sqrMagnitude<=0.0025f) AtCover++; continue; }
                if(walking)
                {
                    var p=Vector3.MoveTowards(body.position,target,dt*(close?2.65f:person.pace));
                    body.position=Ground(p.x,p.z);
                    person.facing=delta.normalized;
                }
                else if(person.wait>0) person.wait-=dt;
                else if(close) { AtCover++; person.facing=(person.stop-person.stall).normalized; }
                else
                {
                    // Inspect produce at the counter, then chat across the well.
                    person.facing=person.returning ? (person.stall-person.stop).normalized : new Vector3(96,body.position.y,-76)-body.position;
                    person.returning=!person.returning;
                    person.wait=(person.returning ? 2.7f : 4.1f)+person.phase*0.44f;
                }
                body.rotation=Quaternion.RotateTowards(body.rotation,Quaternion.LookRotation(person.facing),dt*320);
                if(!walking && !close && person.arm && person.wait>0)
                {
                    float gesture=Mathf.SmoothStep(0,1,Mathf.PingPong(person.wait,1));
                    person.arm.localRotation*=Quaternion.Euler(0,0,-24*gesture);
                }
                if(!walking && person.head)
                    person.head.localRotation*=Quaternion.Euler(0,Mathf.Sin(Time.time*1.4f+person.pace*12)*19,0);
            }
            sheltered=close;
        }

        void OnDestroy()
        {
            foreach(var m in materials) Destroy(m);
        }
    }
}
