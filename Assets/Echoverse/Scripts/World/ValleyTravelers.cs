using System.Collections.Generic;
using UnityEngine;

namespace Echoverse.World
{
    /// <summary>
    /// Section 7.2 Population Scaling (> 12 residents):
    ///   Spawns 4 ambient alpine travelers / peddlers patrolling trails between Bell Square,
    ///   Orchard End, Mill Hill, and the South Bridge with off-camera LOD ticking (> 75m cheap step).
    ///   Independent trail decisions share the resident inference budget. This keeps core Ids[0..11] untouched while bringing total living population to 16.
    /// </summary>
    public sealed class ValleyTravelers : MonoBehaviour
    {
        public int TravelerCount => _agents.Count;

        sealed class Traveler
        {
            public Transform body;
            public Animator anim;
            public Vector3[] route;
            public int waypoint;
            public float speed;
            public float waitUntil, expires, fatigue;
            public int direction=1, legs;
            public string request, previous;
            public bool arrived=true;
        }

        readonly List<Traveler> _agents = new();
        float _lodTimer;
        Material _packLeather;
        Material _packCloth;

        void AttachTravelerPack(Transform body, int index)
        {
            if (!_packLeather)
            {
                _packLeather = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                _packLeather.color = new Color32(94, 58, 34, 255);
                _packLeather.SetFloat("_Smoothness", 0.25f);
            }
            if (!_packCloth)
            {
                _packCloth = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                _packCloth.color = new Color32(158, 146, 118, 255);
                _packCloth.SetFloat("_Smoothness", 0.14f);
            }

            Transform anchor = null;
            foreach (var t in body.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Spine2") { anchor = t; break; }
                if (t.name == "Spine1" && anchor == null) anchor = t;
            }
            if (!anchor) anchor = body;

            var pack = new GameObject("TravelerPack").transform;
            pack.SetParent(anchor, false);
            pack.localPosition = anchor == body ? new Vector3(0f, 1.18f, -0.20f) : new Vector3(0f, 0.04f, -0.18f);
            pack.localRotation = Quaternion.identity;

            void AddPiece(string name, PrimitiveType shape, Material mat, Vector3 localPos, Vector3 localScale, Vector3 localEuler)
            {
                var go = GameObject.CreatePrimitive(shape);
                go.name = name;
                Destroy(go.GetComponent<Collider>());
                go.GetComponent<Renderer>().sharedMaterial = mat;
                go.transform.SetParent(pack, false);
                go.transform.localPosition = localPos;
                go.transform.localScale = localScale;
                go.transform.localRotation = Quaternion.Euler(localEuler);
            }

            AddPiece("Satchel", PrimitiveType.Cube, _packLeather, new Vector3(0f, -0.02f, -0.02f), new Vector3(0.28f, 0.32f, 0.14f), Vector3.zero);
            AddPiece("Bedroll", PrimitiveType.Cylinder, _packCloth, new Vector3(0f, 0.18f, -0.02f), new Vector3(0.11f, 0.16f, 0.11f), new Vector3(0f, 0f, 90f));
            AddPiece("StrapL", PrimitiveType.Cube, _packLeather, new Vector3(-0.09f, 0.04f, 0.055f), new Vector3(0.032f, 0.30f, 0.022f), Vector3.zero);
            AddPiece("StrapR", PrimitiveType.Cube, _packLeather, new Vector3(0.09f, 0.04f, 0.055f), new Vector3(0.032f, 0.30f, 0.022f), Vector3.zero);
        }

        public void Populate(GameObject template, ValleyTailor tailor)
        {
            if (!template || !tailor || _agents.Count > 0) return;

            var routes = new[]
            {
                new[] { new Vector3(88f, 0f, -72f), new Vector3(48f, 0f, -84f), new Vector3(12f, 0f, -110f), new Vector3(58f, 0f, -96f) },
                new[] { new Vector3(106f, 0f, -118f), new Vector3(92f, 0f, -90f), new Vector3(86f, 0f, -76f), new Vector3(104f, 0f, -98f) },
                new[] { new Vector3(-116f, 0f, -152f), new Vector3(-68f, 0f, -138f), new Vector3(-22f, 0f, -124f), new Vector3(-78f, 0f, -148f) },
                new[] { new Vector3(68f, 0f, -64f), new Vector3(34f, 0f, -38f), new Vector3(18f, 0f, -18f), new Vector3(50f, 0f, -46f) },
            };
            Color[] cloaks =
            {
                new Color32(84, 108, 92, 255),   // Alpine sage
                new Color32(138, 86, 54, 255),   // Russet leather
                new Color32(72, 84, 112, 255),   // Slate indigo
                new Color32(158, 126, 62, 255),  // Ochre wool
            };
            float[] heights = { 0.96f, 1.05f, 0.92f, 1.02f };

            for (int i = 0; i < routes.Length; i++)
            {
                var body = Instantiate(template, transform).transform;
                body.name = $"Traveler_{i}_Peddler";
                body.gameObject.SetActive(true);
                float h = heights[i];
                body.localScale = new Vector3(body.localScale.x * (h * (i % 2 == 0 ? 1.03f : 0.97f)), body.localScale.y * h, body.localScale.z * h);

                var pts = routes[i];
                for (int w = 0; w < pts.Length; w++)
                    pts[w].y = WorldTopology.SampleHeight(pts[w].x, pts[w].z);

                body.SetPositionAndRotation(pts[0], Quaternion.LookRotation((pts[1] - pts[0]).normalized));
                var anim = body.GetComponentInChildren<Animator>();
                if (anim) { anim.applyRootMotion = false; anim.SetBool("Grounded", true); }
                tailor.Fit(body, 13 + i, cloaks[i]);

                foreach (var r in body.GetComponentsInChildren<Renderer>(true))
                {
                    r.enabled = true;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                }
                AttachTravelerPack(body, i);

                _agents.Add(new Traveler
                {
                    body = body,
                    anim = anim,
                    route = pts,
                    waypoint = 0,
                    speed = 1.25f + i * 0.14f,
                });
            }
        }

        public int ModelChoices { get; private set; }
        public int OfflineLegs { get; private set; }
        public string LatestChoice { get; private set; }
        float nextRequest;
        ValleyAI link;

        internal void Accept(Newtonsoft.Json.Linq.JObject message)
        {
            for(int i=0;i<_agents.Count;i++)
            {
                var a=_agents[i];
                if((string)message["npc_id"]!="road_"+i || a.request==null ||
                    (string)message["request"]!=a.request || Time.time>=a.expires) continue;
                string choice=(string)message["action"];
                if(choice=="retry") { a.request=null; a.waitUntil=Time.time+4+i; return; }
                if(choice!="stroll" && choice!="return" && choice!="rest") return;
                a.request=null;
                a.previous=choice;
                LatestChoice="road_"+i+" "+choice;
                ModelChoices++;
                if(choice=="rest")
                {
                    a.waitUntil=Time.time+12;
                    a.fatigue=Mathf.Max(0,a.fatigue-35);
                    return;
                }
                if(choice=="return") a.direction*=-1;
                Advance(a);
                return;
            }
        }

        static void Advance(Traveler a)
        {
            a.waypoint=(a.waypoint+a.direction+a.route.Length)%a.route.Length;
            a.arrived=false;
        }

        void Update()
        {
            if (_agents.Count == 0) return;
            var core=WorldEngineHub.Instance?.Core;
            if(core==null) return;
            if(core.LegacyEngine.Clock.IsPaused)
            {
                foreach(var traveler in _agents) if(traveler.anim) traveler.anim.speed=0;
                return;
            }
            if(!link) link=GetComponent<ValleyAI>();
            var cam = Camera.main;
            Vector3 camPos = cam ? cam.transform.position : Vector3.zero;
            bool cheapTick = (_lodTimer += Time.deltaTime) >= 0.35f;
            if (cheapTick) _lodTimer = 0f;

            for (int i = 0; i < _agents.Count; i++)
            {
                var a = _agents[i];
                if (!a.body) continue;
                if(a.anim && (a.arrived || a.anim.speed==0)) a.anim.speed=1;
                float dist = cam ? Vector3.Distance(a.body.position, camPos) : 10f;
                bool far = dist > 75f;
                if (far && !cheapTick) continue;

                float dt = far ? 0.35f : Time.deltaTime;
                if (Time.time < a.waitUntil)
                {
                    if (a.anim) a.anim.SetFloat("Speed", 0f);
                    continue;
                }

                if(a.arrived)
                {
                    if(a.anim) a.anim.SetFloat("Speed",0);
                    if(a.request!=null && Time.time<a.expires) continue;
                    if(!link || !link.ResidentsOnline || a.request!=null)
                    {
                        a.request=null;
                        OfflineLegs++;
                        Advance(a);
                    }
                    else if(Time.time>=nextRequest)
                    {
                        var request=System.Guid.NewGuid().ToString("N");
                        if(link.RequestTravel(new {type="travel_decision",npc_id="road_"+i,request,
                            waypoint=a.waypoint,legs=a.legs,previous=a.previous,fatigue=a.fatigue,
                            hour=core.TimeOfDayHours,weather=core.ActiveWeatherPreset.ToString()}))
                        {
                            nextRequest=Time.time+3;
                            a.request=request;
                            a.expires=Time.time+95;
                        }
                    }
                    continue;
                }
                Vector3 target = a.route[a.waypoint];
                Vector3 delta = Vector3.ProjectOnPlane(target - a.body.position, Vector3.up);
                if (delta.magnitude < 1.1f)
                {
                    a.arrived=true;
                    a.legs++;
                    a.fatigue=Mathf.Min(100,a.fatigue+15);
                    a.waitUntil = Time.time + 2.0f + (i % 3) * 1.4f;
                    if (a.anim) a.anim.SetFloat("Speed", 0f);
                    continue;
                }

                Vector3 step = delta.normalized * (a.speed * dt);
                Vector3 next = a.body.position + step;
                next.y = WorldTopology.SampleHeight(next.x, next.z);
                a.body.position = next;
                a.body.rotation = Quaternion.Slerp(a.body.rotation, Quaternion.LookRotation(delta.normalized), dt * 4.5f);
                if (a.anim)
                {
                    a.anim.speed=a.speed/1.43f;
                    a.anim.SetFloat("Speed",.42f,.12f,dt);
                }
            }
        }

        void OnDestroy()
        {
            if (_packLeather) Destroy(_packLeather);
            if (_packCloth) Destroy(_packCloth);
        }
    }
}
