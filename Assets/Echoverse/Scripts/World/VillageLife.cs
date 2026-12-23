using UnityEngine;
using System.Collections.Generic;

namespace Echoverse.World
{
    public sealed partial class VillageMarket
    {
        sealed class Life : ResidentInventory
        {
            public float hunger, fatigue, lastHour;
            public float thirst = 22f, health = 100f, stress = 12f, safety = 85f, social = 58f;
            public float happiness = 72f, financialNeed = 40f, warmth = 72f, sleepNeed = 15f, spoilageTimer;
            public Vector3 home, garden, fire, woods;
            public string activity;
            public float beat;
            public Transform prop, quarry;
            public Light homeLamp;
            public Transform homeDoor;
            public Resident opponent;
            public bool inside;
        }
        Material bark, iron, leaf, grain, copper, linen, slate;
        void BuildLife()
        {
            bark=Paint(0x66412b); iron=Paint(0x343235); leaf=Paint(0x57803b);
            grain=Paint(0xe5ac49); copper=Paint(0xb6582a);
            linen=Paint(0xd9c7a4); slate=Paint(0x59636b);
            var lime=Paint(0xddc89d);
            var soil=Paint(0x513825);
            for(int group=0;group<4;group++)
            {
                var anchor=people[group*3].stall;
                float x=anchor.x+(group%2==0?5:-5);
                float z=anchor.z-10;
                // Keep each household on its side of the market and look for open ground.
                float best=float.MaxValue;
                Vector3 home=default;
                for(int k=0;k<28;k++)
                {
                    float a=2*Mathf.PI*k/28;
                    var candidate=Ground(x+Mathf.Cos(a)*9,z+Mathf.Sin(a)*7);
                    if(candidate.z>anchor.z-5) continue;
                    float score=Vector3.Distance(anchor,candidate);
                    if(Physics.CheckBox(candidate+Vector3.up*1.6f,new(2.6f,1.1f,2.5f),Quaternion.identity,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) score+=80;
                    for(int s=-1;s<=1;s+=2)
                        score+=Mathf.Abs(Ground(candidate.x+s*2,candidate.z).y-candidate.y)*15;
                    if(score<best) {home=candidate;best=score;}
                }
                var hut=new GameObject("Market household "+group).transform;
                hut.SetParent(transform,false);
                hut.position=home;
                void Beam(Vector3 centre,Vector3 size,Material mat,bool solid=true)
                    => Part(hut,mat,centre,size,solid);
                Beam(new(0,1,-1.8f),new(4.6f,3.1f,.16f),lime);
                for(int sign=-1;sign<=1;sign+=2)
                {
                    Beam(new(sign*2.2f,1,0),new(.16f,3.1f,3.6f),lime);
                    Beam(new(sign*1.55f,1,1.8f),new(1.36f,3.1f,.15f),lime);
                    foreach(float u in new[]{.88f,2.21f})
                        Beam(new(sign*u,1,1.91f),new(.14f,3.1f,.16f),bark);
                    var roof=Part(hut,bark,new(sign*1.28f,3.06f,0),new(2.94f,.19f,4.42f),true);
                    roof.localRotation=Quaternion.Euler(0,0,-sign*24);
                    for(int r=0;r<9;r++)
                        Part(roof,copper,new(0,.52f,-.44f+r*.11f),new(1,.25f,.014f));
                    for(int r=0;r<6;r++)
                        Beam(new(sign*1.55f,.18f+r*.38f,1.89f),new(1.27f,.045f,.04f),bark,false);
                }
                Beam(new(0,2.45f,1.9f),new(4.75f,.24f,.17f),bark);
                Beam(new(1.6f,3,-1),new(.52f,2,.55f),iron);
                // Close front & back triangular gables under pitched roof (fixes open sky triangle in after_02_HouseholdInterior_Day.png)
                foreach(float gz in new[]{-1.8f, 1.8f})
                {
                    var gable = new GameObject("GableWall");
                    gable.transform.SetParent(hut, false);
                    gable.transform.localPosition = new(0f, 2.52f, gz);
                    var gm = new Mesh { name = "HouseholdGable" };
                    float hw = 2.26f, gh = 1.08f, gt = 0.08f;
                    gm.vertices = new[] {
                        new Vector3(-hw, 0, -gt), new Vector3(hw, 0, -gt), new Vector3(0, gh, -gt),
                        new Vector3(-hw, 0,  gt), new Vector3(hw, 0,  gt), new Vector3(0, gh,  gt),
                    };
                    gm.triangles = new[] { 0, 2, 1, 3, 4, 5, 0, 3, 5, 0, 5, 2, 1, 2, 5, 1, 5, 4 };
                    gm.RecalculateNormals();
                    gable.AddComponent<MeshFilter>().sharedMesh = gm;
                    gable.AddComponent<MeshRenderer>().sharedMaterial = lime;
                    // Decorative ridge timber post
                    Beam(new(0, 2.98f, gz + (gz > 0 ? .09f : -.09f)), new(.14f, .96f, .06f), bark, false);
                }
                // Real household interior: hinged door with iron handle, shuttered side windows, bed, table, chairs, pantry shelf, hearth & toggleable lamp
                var doorPivot = new GameObject("DoorPivot").transform;
                doorPivot.SetParent(hut, false);
                doorPivot.localPosition = new(-.82f, 1.05f, 1.84f);
                Part(doorPivot, bark, new(.82f, 0, 0), new(1.62f, 2.28f, .1f), false);
                Part(doorPivot, iron, new(1.38f, -.04f, .07f), new(.11f, .07f, .07f), false);
                // Timber cross-bracing and side shutters to break up flat prototype wall planes
                for (int ws = -1; ws <= 1; ws += 2)
                {
                    Part(hut, iron, new(ws * 2.29f, 1.55f, 0f), new(.06f, .86f, .86f), false);
                    Part(hut, copper, new(ws * 2.31f, 1.55f, 0f), new(.03f, .72f, .72f), false);
                    Part(hut, bark, new(ws * 2.33f, 1.55f, -.52f), new(.05f, .88f, .22f), false);
                    Part(hut, bark, new(ws * 2.33f, 1.55f,  .52f), new(.05f, .88f, .22f), false);
                    Part(hut, bark, new(ws * 2.33f, 1.08f, 0f), new(.10f, .09f, 1.12f), false);
                    // Vertical corner quoins
                    Part(hut, bark, new(ws * 2.24f, 1.05f, 1.84f), new(.18f, 3.15f, .18f), false);
                    Part(hut, bark, new(ws * 2.24f, 1.05f, -1.84f), new(.18f, 3.15f, .18f), false);
                }
                // Warm timber stone plinth foundation
                Part(hut, iron, new(0f, .14f, 0f), new(4.74f, .34f, 3.82f), false);
                // Bed
                Part(hut, bark, new(-1.35f, .32f, -.85f), new(1.1f, .36f, 1.85f), false);
                Part(hut, lime, new(-1.35f, .54f, -.85f), new(1.0f, .14f, 1.72f), false);
                Part(hut, copper, new(-1.35f, .64f, -1.42f), new(.86f, .12f, .42f), false);
                // Table & stools
                Part(hut, bark, new(.95f, .76f, .25f), new(1.18f, .1f, .86f), false);
                Part(hut, bark, new(.95f, .36f, .25f), new(.18f, .7f, .18f), false);
                Part(hut, bark, new(.95f, .44f, -.52f), new(.46f, .46f, .42f), false);
                // Pantry shelf
                Part(hut, bark, new(1.55f, 1.25f, -1.55f), new(1.1f, 1.7f, .35f), false);
                Part(hut, grain, new(1.35f, 1.6f, -1.48f), new(.28f, .26f, .26f), false, PrimitiveType.Sphere);
                Part(hut, copper, new(1.75f, 1.6f, -1.48f), new(.22f, .3f, .22f), false, PrimitiveType.Cylinder);
                // Interior warm hearth lamp (auto-toggles at dusk or when occupied)
                var lampGo = new GameObject("HomeLamp");
                lampGo.transform.SetParent(hut, false);
                lampGo.transform.localPosition = new(.95f, 1.75f, .25f);
                var homeLamp = lampGo.AddComponent<Light>();
                homeLamp.type = LightType.Point;
                homeLamp.color = new Color(1f, .78f, .44f);
                homeLamp.intensity = 1.6f;
                homeLamp.range = 6.8f;
                homeLamp.enabled = false;
                var garden=Ground(anchor.x-4,anchor.z+6);
                // Timber raised-bed edging around organic furrowed soil
                Part(transform, bark, garden+new Vector3(1.50f,.06f,-.30f), new(3.7f,.16f,.10f), true);
                Part(transform, bark, garden+new Vector3(1.50f,.06f,1.76f), new(3.7f,.16f,.10f), true);
                Part(transform, bark, garden+new Vector3(-.32f,.06f,.73f), new(.10f,.16f,2.14f), true);
                Part(transform, bark, garden+new Vector3(3.32f,.06f,.73f), new(.10f,.16f,2.14f), true);
                var cropRng = new System.Random(4200 + group * 97);
                for(int row=0;row<4;row++)
                {
                    var furrow = Ground(garden.x+1.50f, garden.z+row*.48f);
                    Part(transform, soil, furrow+Vector3.up*.04f, new(3.48f,.10f,.38f));
                    for(int i=0;i<8;i++)
                    {
                        var pos=Ground(garden.x+i*.43f,garden.z+row*.48f);
                        // Organic clustered wheat sheaf (replaces blocky cube/sphere stalks in after_01)
                        for(int s=0;s<4;s++)
                        {
                            float ox = ((float)cropRng.NextDouble()-.5f)*.16f;
                            float oz = ((float)cropRng.NextDouble()-.5f)*.14f;
                            float h = .44f + (float)cropRng.NextDouble()*.26f;
                            float tx = ((float)cropRng.NextDouble()-.5f)*18f;
                            float tz = ((float)cropRng.NextDouble()-.5f)*18f;
                            var stalk = Part(transform, leaf, pos+new Vector3(ox, h*.48f, oz), new(.018f, h, .018f), false);
                            stalk.rotation = Quaternion.Euler(tx, (float)cropRng.NextDouble()*360f, tz);
                            var head = Part(transform, grain, pos+new Vector3(ox, h*.94f, oz), new(.038f, .16f, .038f), false, PrimitiveType.Capsule);
                            head.rotation = Quaternion.Euler(tx*1.6f + 12f, (float)cropRng.NextDouble()*360f, tz*1.6f);
                        }
                    }
                }
                var fire=Ground(anchor.x+3,anchor.z+5);
                for(int k=0;k<10;k++)
                {
                    float a=k*.6283f;
                    Part(transform,iron,fire+new Vector3(Mathf.Sin(a)*.39f,.09f,Mathf.Cos(a)*.39f),Vector3.one*.24f,false,PrimitiveType.Sphere);
                }
                Part(transform,copper,fire+Vector3.up*.13f,new(.58f,.16f,.58f),false,PrimitiveType.Cylinder);
                Part(transform,iron,fire+Vector3.up*.39f,new(.61f,.2f,.61f),true,PrimitiveType.Cylinder);
                Part(transform,grain,fire+Vector3.up*.594f,new(.52f,.01f,.52f),false,PrimitiveType.Cylinder);
                for(int j=0;j<3;j++)
                {
                    var p=people[group*3+j];
                    p.life=new Life {hunger=p.Range(18,56),fatigue=p.Range(12,45),lastHour=core.TimeOfDayHours,
                        thirst=p.Range(12,38), social=p.Range(48,84), warmth=p.Range(64,82),
                        home=home,garden=garden+Vector3.right*(j+ .4f),fire=fire,
                        homeLamp=homeLamp, homeDoor=doorPivot,
                        woods=Ground(anchor.x+Mathf.Sign(anchor.x)*21,anchor.z+14+j*3)};
                }
            }
        }
        internal object Needs(string id)
        {
            var l=Lookup(id).life;
            return new {
                hunger=(int)l.hunger, thirst=(int)l.thirst, fatigue=(int)l.fatigue,
                stress=(int)l.stress, safety=(int)l.safety, social=(int)l.social,
                warmth=(int)l.warmth, health=(int)l.health, happiness=(int)l.happiness,
                raw=l.raw+l.fish+l.meat, food=l.meals+l.bread, bread_stock=Economy.breadStock, bread_price=Economy.breadPrice, grain_stock=Economy.wheatStock, flour_stock=Economy.flourStock, coins=l.coins, debt=l.debt,
                wheat=l.wheat, flour=l.flour, bread=l.bread, fish=l.fish, meat=l.meat, herbs=l.herbs, wood=l.wood, water=l.water,
                inside=l.inside, witness=Witness(Lookup(id))!=null
            };
        }
        Resident Witness(Resident p)
        {
            foreach(var q in people)
                if(q!=p && q.life.opponent!=null && q.life.opponent!=p &&
                   Vector3.Distance(q.body.position,p.body.position)<10) return q;
            return null;
        }
        void Day(Resident p,float dt)
        {
            var l=p.life;
            float hour=core.TimeOfDayHours;
            float hours=Mathf.Repeat(hour-l.lastHour,24);
            l.lastHour=hour;
            if(hours>3) hours=0;
            l.hunger=Mathf.Clamp(l.hunger+hours*2.2f,0,100);
            l.fatigue=Mathf.Clamp(l.fatigue+hours*(journeys.ContainsKey(p)?4.2f:2.0f),0,100);
            TickHumanNeeds(p, hours, dt);
            if(l.activity=="sleep" || p.order?.action=="rest")
                l.fatigue=Mathf.Max(0,l.fatigue-dt*(l.activity=="sleep"?4:1));
            if(l.homeLamp)
                l.homeLamp.enabled = l.inside || hour < 6.2f || hour > 19.5f;
            if(l.homeDoor)
            {
                float targetAngle = l.inside ? 0f : 58f;
                l.homeDoor.localRotation = Quaternion.Slerp(l.homeDoor.localRotation, Quaternion.Euler(0, targetAngle, 0), dt * 4f);
            }
        }
        internal bool Special(string id,string other,string act)
        {
            var p=Lookup(id);
            var q=Lookup(other);
            if (p?.life == null) return false;
            var l=p.life;
            if(act=="return")
            {
                if(journeys.TryGetValue(p,out var route)) route.returning=true;
                return true;
            }
            if(act=="eat" && !l.Eat()) return true;
            if(act=="eat") { l.hunger=Mathf.Max(0,l.hunger-53); brain?.ReportOutcome(id,"eat","completed","Ate a meal.",p.activeRequestId,null,"stay",0.5f,0.35f); return true; }
            if(act=="drink") { l.thirst=Mathf.Max(0,l.thirst-65); if(l.water>0) l.water--; brain?.ReportOutcome(id,"drink","completed","Drank fresh water.",p.activeRequestId,null,"stay",0.3f,0.25f); return true; }
            if(act=="share_food" && q?.life!=null && p!=q && Near(id,other) && l.Eat()) { q.life.meals++; l.social=Mathf.Min(100,l.social+20); brain?.Record(id,other,"share_food"); brain?.ReportOutcome(id,"share_food","completed",$"Shared food with {other}.",p.activeRequestId,other,"stay",0.7f,0.65f,GetWitnessesOf(id,p.body.position)); return true; }
            if(l.inside)
            {
                l.activity=act;
                p.socialRest=Time.time+12;
                return true;
            }
            if(VillageActivityCatalog.IsOuting(act))
            {
                if(journeys.ContainsKey(p)) return true;
                var dest=ActivityDestination(p,l,act);
                var trip=new Outing {job=act,rest=p.Range(10,19)};
                journeys.Add(p,trip);
                StartCoroutine(Plan(p,trip,Ground(dest.x,dest.z)));
                return true;
            }
            if(act=="avoid" || act=="intervene")
            {
                var foe=Witness(p);
                if(foe==null) return true;
                if(act=="avoid") { Depart(p,false);return true; }
                EndFight(foe);
                brain.Record(id,Ids[people.IndexOf(foe)],act);
                return false;
            }
            if(act!="trade" && act!="help" && act!="fight" && act!="befriend" && act!="gossip") return false;
            if(q==null || !Near(id,other) || journeys.ContainsKey(q) || q.life.inside) return true;
            if(act=="trade")
            {
                bool ok=Economy.Sell(p.activeRequestId,id,l,other,q.life,out string detail);
                brain?.ReportOutcome(id,act,ok?"completed":"failed",detail,p.activeRequestId,other,"stay",0.5f,0.35f);
                if(!ok) return true;
            }
            if(act=="help")
            {
                if(p==q || !l.Eat()) return true;
                q.life.meals++;
            }
            if(act=="fight") { l.opponent=q;q.life.opponent=p; }
            brain.Record(id,other,act);
            foreach(var actor in new[]{p,q})
            {
                bool first=actor==p;
                Direct(new ValleyOrder {npc_id=first?id:other,action=act,target_location="stay",
                    speed_mode="idle",look_at_npc_id=first?other:id,duration_sec=act=="fight"?12:6,
                    gesture=first?"wave":"nod"});
            }
            return true;
        }
        bool Household(Outing trip) => trip.job=="sleep" || trip.job=="home";

        void FinishJob(Resident p,Outing trip)
        {
            var l=p.life;
            if(l.prop) Destroy(l.prop.gameObject);
            if(l.quarry) Destroy(l.quarry.gameObject);
            l.prop=null; l.quarry=null;
            l.inside=false;
            l.activity=null;
            if(trip.rest>0 || trip.rewarded) return;
            trip.rewarded=true;
            int idx = people.IndexOf(p);
            string actorId = idx >= 0 && idx < Ids.Length ? Ids[idx] : p.body.name;
            string jobName = trip.fish ? "fish" : (trip.job ?? "work");
            ApplyJobReward(p, jobName, actorId);
        }

        void WorkAtSite(Resident p,Outing trip)
        {
            var l=p.life;
            if(l.activity!=null) return;
            l.activity=trip.job;
            if(Household(trip))
            {
                l.inside=true;
                p.socialRest=Time.time+12;
                return;
            }
            var target=ActivityWorkTarget(p,trip.job);
            p.facing=Vector3.ProjectOnPlane(target-p.body.position,Vector3.up).normalized;
            if(p.facing==Vector3.zero) p.facing=Vector3.forward;
            l.prop=new GameObject(trip.job+" tool").transform;
            l.prop.SetParent(transform,false);
            // Local origin (0,0,0) IS the hand grip center so the tool never floats off the palm (DF-975/DF-976 fix).
            if (BuildExpandedActivityProp(l.prop,p,trip.job,target)) return;
            switch(trip.job)
            {
                case "farm":
                    // Hoe shaft runs +0.18m behind palm to -0.84m down so the iron blade stays cleanly visible above soil
                    Part(l.prop,bark,new(0,-.33f,0),new(.032f,1.02f,.032f));
                    Part(l.prop,iron,new(0,-.84f,.095f),new(.21f,.055f,.20f));
                    Part(l.prop,iron,new(0,-.80f,.025f),new(.055f,.075f,.075f));
                    break;
                case "cook":
                    Part(l.prop,bark,new(0,-.26f,0),new(.026f,.68f,.026f));
                    Part(l.prop,bark,new(0,-.60f,.015f),new(.11f,.15f,.048f),false,PrimitiveType.Sphere);
                    break;
                case "woodcut":
                    Part(l.prop,bark,new(0,-.34f,0),new(.036f,.86f,.036f));
                    Part(l.prop,iron,new(0,-.72f,.08f),new(.045f,.17f,.22f));
                    break;
                case "carpentry":
                case "blacksmith":
                case "repair":
                    Part(l.prop,bark,new(0,-.18f,0),new(.032f,.48f,.032f));
                    Part(l.prop,iron,new(0,-.40f,.02f),new(.085f,.085f,.18f));
                    break;
                case "fetch_water":
                    Part(l.prop,bark,new(0,-.22f,0),new(.24f,.28f,.24f),false,PrimitiveType.Cylinder);
                    Part(l.prop,iron,new(0,-.08f,0),new(.26f,.02f,.02f));
                    break;
                case "hunt":
                    Part(l.prop,bark,new(0,.05f,0),new(.030f,1.62f,.030f));
                    Part(l.prop,iron,new(0,.90f,0),new(.060f,.24f,.030f),false,PrimitiveType.Sphere);
                    l.quarry=new GameObject("Hare").transform;
                    l.quarry.SetParent(transform,false);
                    l.quarry.position=Ground(target.x,target.z);
                    Part(l.quarry,bark,new(0,.21f,0),new(.34f,.34f,.55f),false,PrimitiveType.Sphere);
                    Part(l.quarry,bark,new(0,.39f,.23f),Vector3.one*.24f,false,PrimitiveType.Sphere);
                    foreach(int s in new[]{-1,1}) Part(l.quarry,bark,new(s*.06f,.56f,.2f),new(.068f,.27f,.055f),false,PrimitiveType.Sphere);
                    break;
                default:
                    Part(l.prop,bark,new(0,-.22f,0),new(.030f,.55f,.030f));
                    break;
            }
        }
        static void EndFight(Resident p)
        {
            var q=p.life.opponent;
            if(q!=null) {q.life.opponent=null; q.order=null;}
            p.life.opponent=null;
            p.order=null;
        }
        void ActivityPose(Resident p,float dt)
        {
            var l=p.life;
            string act=l.activity??p.order?.action;
            if(l.opponent!=null && (act!="fight" || p.remaining<.1f)) EndFight(p);
            if(!p.elbow || !p.wrist || !p.shoulder) return;
            l.beat+=dt;
            float phase=l.beat*4;
            if(act=="sleep" && p.head) p.head.localRotation*=Quaternion.Euler(18,0,14);
            float swing=Mathf.Sin(phase);
            var body=p.body;
            if(act=="fight" && l.opponent!=null)
            {
                var d=Vector3.ProjectOnPlane(l.opponent.body.position-body.position,Vector3.up);
                if(d.magnitude>1.05f)
                {
                    var pos=body.position+d.normalized*dt*1.45f;
                    if(!Physics.Raycast(body.position+Vector3.up,d.normalized,.6f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                        body.position=Ground(pos.x,pos.z);
                }
                swing=Mathf.Sin(phase*1.6f+(people.IndexOf(p)%2)*Mathf.PI);
            }
            Vector3 aim=act switch {
                "fight"=>new(-.2f,.25f,.65f+.48f*swing),
                "farm" or "tend_garden"=>new(-.12f,-.52f+.42f*swing,.82f),
                "pick_fruit"=>new(.08f,.46f+.28f*swing,.62f),
                "gather_mushrooms"=>new(-.10f,-.60f+.22f*swing,.56f),
                "tend_animals"=>new(.06f,-.32f+.18f*swing,.70f),
                "brew_tea"=>new(.26f*Mathf.Cos(phase),-.48f,.82f+.12f*swing),
                "weave_basket"=>new(.10f*swing,-.44f+.08f*swing,.74f),
                "sweep_square"=>new(-.16f+.28f*swing,-.42f,.78f),
                "carry_supplies"=>new(-.16f,-.26f+.06f*swing,.55f),
                "wash_laundry"=>new(-.12f+.30f*swing,-.46f+.10f*swing,.78f),
                "tell_story"=>new(-.28f+.30f*swing,.30f+.18f*swing,.55f),
                "skip_stones"=>new(.06f,-.10f+.48f*swing,.86f),
                "woodcut" or "carpentry" or "blacksmith" or "repair"=>new(-.08f,-.15f+.55f*swing,.84f),
                "cook"=>new(.26f*Mathf.Cos(phase),-.50f,.82f+.14f*swing),
                "eat" or "drink"=>new(.10f,.66f+.24f*swing,.22f),
                "hunt"=>new(-.12f,.10f,.96f),
                "fetch_water"=>new(-.18f,-.72f,.42f),
                "play_music"=>new(.08f,.05f+.08f*Mathf.Sin(phase*2f),.62f),
                "watch_sunset"=>new(-.18f,.78f,.38f),
                "sit_river"=>new(-.06f,-.58f,.48f),
                "fear" or "flee"=>new(-.22f,.48f,.42f+.18f*swing),
                "laugh"=>new(-.32f,.42f+.16f*Mathf.Abs(swing),.35f),
                "sad"=>new(-.08f,-.36f,.24f),
                "trade" or "help" or "befriend" or "share_food"=>new(-.12f,-.18f,.78f+.14f*swing),
                "sleep"=>new(.05f,.67f,.15f),
                _=>Vector3.zero };
            if(aim==Vector3.zero) return;
            if (p.head)
            {
                if (act == "laugh") p.head.localRotation *= Quaternion.Euler(-16f - 6f * Mathf.Abs(swing), 0f, 0f);
                else if (act == "sad" || act == "fear") p.head.localRotation *= Quaternion.Euler(22f, 0f, 8f * swing);
                else if (act == "watch_sunset" || act == "pick_fruit") p.head.localRotation *= Quaternion.Euler(-14f, 6f * swing, 0f);
                else if (act == "gather_mushrooms" || act == "wash_laundry") p.head.localRotation *= Quaternion.Euler(18f, 6f * swing, 0f);
                else if (act == "tell_story") p.head.localRotation *= Quaternion.Euler(-4f + 8f * Mathf.Sin(phase * .5f), 12f * swing, 4f * swing);
                else if (act == "skip_stones") p.head.localRotation *= Quaternion.Euler(-8f, 8f * swing, 0f);
            }
            var world=body.TransformDirection(aim);
            p.shoulder.rotation=Quaternion.FromToRotation(p.elbow.position-p.shoulder.position,
                world+Vector3.down*.48f)*p.shoulder.rotation;
            p.elbow.rotation=Quaternion.FromToRotation(p.wrist.position-p.elbow.position,world)*p.elbow.rotation;
            void GuideRightHandTo(Vector3 targetPoint)
            {
                if (!p.arm || !p.rightElbow || !p.hand) return;
                var toGrip = (targetPoint - p.arm.position).normalized;
                var upperDir = (toGrip + Vector3.down * 0.34f + body.right * 0.18f).normalized;
                p.arm.rotation = Quaternion.FromToRotation(p.rightElbow.position - p.arm.position, upperDir) * p.arm.rotation;
                var foreDir = (targetPoint - p.rightElbow.position).normalized;
                p.rightElbow.rotation = Quaternion.FromToRotation(p.hand.position - p.rightElbow.position, foreDir) * p.rightElbow.rotation;
            }
            if(l.quarry)
            {
                var spot=l.quarry.position;
                l.quarry.position=Ground(spot.x,spot.z)+Vector3.up*(.12f*Mathf.Abs(swing));
            }
            if(l.prop)
            {
                // Anchor tool origin precisely inside the left palm grip (tighter offset eliminates forward gap in DF-977)
                var forearmDir = (p.wrist.position - p.elbow.position).normalized;
                var palm = p.wrist.position + forearmDir * 0.032f + body.right * 0.008f;
                l.prop.position = palm;
                if (act == "hunt")
                {
                    l.prop.up = world.normalized;
                    GuideRightHandTo(palm + l.prop.up * 0.24f);
                }
                else if (act == "farm" || act == "tend_garden")
                {
                    // Fix Quaternion.LookRotation bug: previously passing body.forward as first arg forced the shaft upright.
                    // Compute shaftFwd perpendicular to both body.right and shaftUp so the hoe blade pitches ~32°-62° into the soil bed.
                    var shaftUp = (Vector3.up * (0.68f - 0.22f * swing) - body.forward * (0.72f + 0.16f * swing)).normalized;
                    var shaftFwd = Vector3.Cross(shaftUp, body.right).normalized;
                    l.prop.rotation = Quaternion.LookRotation(shaftFwd, shaftUp);
                    // World-space two-hand IK: guide RightArm -> RightForeArm -> RightHand onto the lower/mid shaft grip
                    GuideRightHandTo(palm - shaftUp * 0.26f);
                    // Track head softly down toward the working soil bed
                    if (p.head)
                        p.head.localRotation *= Quaternion.Euler(14f + 4f * swing, 0f, 0f);
                }
                else if (act == "sweep_square")
                {
                    var shaftUp = (Vector3.up * 0.58f + body.forward * (0.62f + 0.20f * swing) + body.right * (0.28f * swing)).normalized;
                    var shaftFwd = Vector3.Cross(shaftUp, body.right).normalized;
                    l.prop.rotation = Quaternion.LookRotation(shaftFwd, shaftUp);
                    GuideRightHandTo(palm - shaftUp * 0.22f);
                }
                else
                {
                    l.prop.up = Vector3.Lerp(Vector3.up, -world.normalized, 0.34f).normalized;
                    if (act == "woodcut" || act == "carpentry" || act == "blacksmith" || act == "repair" || act == "cook" || act == "fetch_water" || act == "tend_animals" || act == "brew_tea" || act == "weave_basket" || act == "carry_supplies" || act == "wash_laundry")
                        GuideRightHandTo(palm - l.prop.up * (act == "woodcut" ? 0.24f : 0.16f));
                    else if (act == "pick_fruit")
                        GuideRightHandTo(palm + Vector3.up * (0.34f + 0.16f * swing) + body.forward * 0.18f);
                    else if (act == "gather_mushrooms")
                        GuideRightHandTo(palm + body.forward * (0.10f + 0.12f * Mathf.Abs(swing)) - Vector3.up * 0.12f);
                    else if (act == "tell_story")
                        GuideRightHandTo(palm + body.forward * 0.20f + body.right * (0.18f * swing) + Vector3.up * (0.16f + 0.08f * swing));
                    else if (act == "skip_stones")
                        GuideRightHandTo(palm + body.forward * 0.16f + Vector3.up * 0.12f * Mathf.Abs(swing));
                }
            }
        }
    }

    public sealed partial class VillageMarket
    {
        public sealed class ResidentUiSummary
        {
            public string npcId, settlement, trade, activity, emotion, reason;
            public Vector3 position, destination;
            public bool inside, walking;
            public float hunger, thirst, fatigue, health, stress, social, warmth, happiness;
            public int coins, debt, meals, raw, wheat, flour, bread, fish, meat, herbs, wood, water;
            public List<string> planSteps = new();
        }

        internal void RecordIntentionMeta(string id, string requestId, string reason, Newtonsoft.Json.Linq.JArray steps)
        {
            var p = Lookup(id);
            if (p == null) return;
            p.activeRequestId = requestId;
            p.currentReason = reason ?? "";
            p.activePlanSteps.Clear();
            if (steps != null) foreach (var s in steps) p.activePlanSteps.Add((string)s);
        }

        public bool HasActiveTool(string npcId)
        {
            var p = Lookup(npcId);
            return p != null && p.life != null && p.life.prop != null;
        }

        public List<ResidentUiSummary> GetResidentSummaries()
        {
            var list = new List<ResidentUiSummary>(people.Count);
            for (int i = 0; i < people.Count; i++)
            {
                var p = people[i];
                var l = p.life;
                Vector3 dest = p.body.position;
                if (journeys.TryGetValue(p, out var tr) && tr.route.Count > 0)
                    dest = tr.route[tr.route.Count - 1];
                else if (p.order != null)
                    dest = p.destination;
                list.Add(new ResidentUiSummary
                {
                    npcId = i < Ids.Length ? Ids[i] : p.body.name,
                    settlement = p.settlement,
                    trade = p.trade.ToString(),
                    activity = l?.activity ?? p.order?.action ?? (journeys.ContainsKey(p) ? "walking" : "idle"),
                    emotion = p.lastEmotion ?? "calm",
                    reason = p.currentReason ?? "",
                    position = p.body.position,
                    destination = dest,
                    inside = l != null && l.inside,
                    walking = journeys.ContainsKey(p),
                    hunger = l?.hunger ?? 0f,
                    thirst = l?.thirst ?? 0f,
                    fatigue = l?.fatigue ?? 0f,
                    health = l?.health ?? 100f,
                    stress = l?.stress ?? 0f,
                    social = l?.social ?? 0f,
                    warmth = l?.warmth ?? 70f,
                    happiness = l?.happiness ?? 70f,
                    coins = l?.coins ?? 0,
                    debt = l?.debt ?? 0,
                    meals = l?.meals ?? 0,
                    raw = l?.raw ?? 0,
                    wheat = l?.wheat ?? 0,
                    flour = l?.flour ?? 0,
                    bread = l?.bread ?? 0,
                    fish = l?.fish ?? 0,
                    meat = l?.meat ?? 0,
                    herbs = l?.herbs ?? 0,
                    wood = l?.wood ?? 0,
                    water = l?.water ?? 0,
                    planSteps = new List<string>(p.activePlanSteps),
                });
            }
            return list;
        }

        internal List<ResidentSaveRecord> ExportResidentStates()
        {
            var outList = new List<ResidentSaveRecord>(people.Count);
            for (int i = 0; i < people.Count; i++)
            {
                var p = people[i];
                var l = p.life;
                if (l == null) continue;
                var pos = p.body.position;
                outList.Add(new ResidentSaveRecord
                {
                    npcId = i < Ids.Length ? Ids[i] : p.body.name,
                    position = new[] { pos.x, pos.y, pos.z },
                    yaw = p.body.eulerAngles.y,
                    hunger = l.hunger, thirst = l.thirst, fatigue = l.fatigue,
                    health = l.health, stress = l.stress, safety = l.safety,
                    social = l.social, happiness = l.happiness, financialNeed = l.financialNeed,
                    warmth = l.warmth, sleepNeed = l.sleepNeed,
                    raw = l.raw, meals = l.meals, coins = l.coins, debt = l.debt,
                    wheat = l.wheat, flour = l.flour, bread = l.bread, fish = l.fish,
                    meat = l.meat, herbs = l.herbs, wood = l.wood, water = l.water,
                    inside = l.inside, activity = l.activity ?? "",
                });
            }
            return outList;
        }

        internal void ImportResidentStates(VillageEconomyState econ, List<ResidentSaveRecord> records)
        {
            if (econ != null) Economy = econ;
            if (records == null) return;
            foreach (var r in records)
            {
                var p = Lookup(r.npcId);
                if (p?.life == null) continue;
                if (r.position != null && r.position.Length == 3)
                    p.body.SetPositionAndRotation(new Vector3(r.position[0], r.position[1], r.position[2]), Quaternion.Euler(0, r.yaw, 0));
                var l = p.life;
                l.hunger = r.hunger; l.thirst = r.thirst; l.fatigue = r.fatigue;
                l.health = r.health; l.stress = r.stress; l.safety = r.safety;
                l.social = r.social; l.happiness = r.happiness; l.financialNeed = r.financialNeed;
                l.warmth = r.warmth; l.sleepNeed = r.sleepNeed;
                l.raw = r.raw; l.meals = r.meals; l.coins = r.coins; l.debt = r.debt;
                l.wheat = r.wheat; l.flour = r.flour; l.bread = r.bread; l.fish = r.fish;
                l.meat = r.meat; l.herbs = r.herbs; l.wood = r.wood; l.water = r.water;
                l.inside = r.inside; l.activity = string.IsNullOrEmpty(r.activity) ? null : r.activity;
            }
        }
    }

    public sealed partial class ValleyAI
    {
        internal void Record(string who,string other,string action) =>
            villagers.Post(new { type="encounter",who,other,action });

        public void ReportOutcome(string npcId, string action, string status, string detail,
            string requestId = null, string partnerId = null, string location = "stay",
            float valence = 0f, float importance = 0.5f, List<string> witnesses = null)
        {
            if (villagers == null) return;
            villagers.Post(new
            {
                type = "action_outcome",
                payload = new
                {
                    npc_id = npcId,
                    request_id = requestId,
                    action,
                    status,
                    detail,
                    partner_id = partnerId,
                    location,
                    valence,
                    importance,
                    emotion = status == "failed" ? "annoyed" : (valence >= 0.2f ? "happy" : "calm"),
                    mood_delta = status == "completed" ? (valence >= 0.2f ? 3 : 0) : (status == "failed" ? -4 : 0),
                    witnesses = witnesses ?? new List<string>()
                }
            });
        }
    }
}
