using UnityEngine;
using System.Collections.Generic;

namespace Echoverse.World
{
    public sealed partial class VillageMarket
    {
        sealed class Life
        {
            public float hunger, fatigue, lastHour;
            public int raw=1, meals=1, coins=3;
            public Vector3 home, garden, fire, woods;
            public string activity;
            public float beat;
            public Transform prop, quarry;
            public Resident opponent;
            public bool inside;
        }
        Material bark, iron, leaf, grain, copper;
        void BuildLife()
        {
            bark=Paint(0x66412b); iron=Paint(0x343235); leaf=Paint(0x57803b);
            grain=Paint(0xe5ac49); copper=Paint(0xb6582a);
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
                var garden=Ground(anchor.x-4,anchor.z+6);
                for(int row=0;row<4;row++)
                for(int i=0;i<8;i++)
                {
                    var pos=Ground(garden.x+i*.43f,garden.z+row*.48f);
                    Part(transform,soil,pos,new(.44f,.15f,.36f));
                    var stem=Part(transform,leaf,pos+Vector3.up*.25f,new(.055f,.48f,.055f));
                    Part(transform,grain,pos+Vector3.up*.53f,new(.11f,.24f,.11f),false,PrimitiveType.Sphere);
                    for(int s=-1;s<=1;s+=2)
                        Part(transform,leaf,pos+new Vector3(s*.08f,.31f,0),new(.06f,.29f,.08f)).rotation=Quaternion.Euler(0,0,-s*38);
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
                    p.life=new Life {hunger=p.Range(18,83),fatigue=p.Range(12,59),lastHour=core.TimeOfDayHours,
                        home=home,garden=garden+Vector3.right*(j+ .4f),fire=fire,
                        woods=Ground(anchor.x+Mathf.Sign(anchor.x)*21,anchor.z+14+j*3)};
                }
            }
        }
        internal object Needs(string id)
        {
            var l=Lookup(id).life;
            return new { hunger=(int)l.hunger, fatigue=(int)l.fatigue, raw=l.raw, food=l.meals,
                coins=l.coins, inside=l.inside,witness=Witness(Lookup(id))!=null };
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
            l.hunger=Mathf.Clamp(l.hunger+hours*5,0,100);
            l.fatigue=Mathf.Clamp(l.fatigue+hours*(journeys.ContainsKey(p)?6:3),0,100);
            if(l.activity=="sleep" || p.order?.action=="rest")
                l.fatigue=Mathf.Max(0,l.fatigue-dt*(l.activity=="sleep"?4:1));
        }
        internal bool Special(string id,string other,string act)
        {
            var p=Lookup(id);
            var q=Lookup(other);
            var l=p.life;
            if(act=="return")
            {
                if(journeys.TryGetValue(p,out var route)) route.returning=true;
                return true;
            }
            if(act=="eat" && l.meals==0) return true;
            if(act=="eat" && l.meals>0) { l.meals--; l.hunger=Mathf.Max(0,l.hunger-53); }
            if(l.inside)
            {
                l.activity=act;
                p.socialRest=Time.time+12;
                return true;
            }
            if(act=="farm" || act=="cook" || act=="sleep" || act=="home" || act=="hunt")
            {
                if(journeys.ContainsKey(p)) return true;
                var dest=act switch { "farm"=>l.garden-Vector3.forward, "cook"=>l.fire-Vector3.forward,
                    "hunt"=>l.woods, _=>l.home+Vector3.forward*3.3f };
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
            if(act=="trade" || act=="help")
            {
                if(l.meals<1 || (act=="trade" && q.life.coins<1)) return true;
                l.meals--;q.life.meals++;
                if(act=="trade") {l.coins++;q.life.coins--;}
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
            l.inside=false;
            l.activity=null;
            if(trip.rest>0 || trip.rewarded) return;
            trip.rewarded=true;
            if(trip.fish || trip.job=="farm" || trip.job=="hunt") l.raw++;
            if(trip.job=="cook" && l.raw>0) { l.raw--;l.meals+=2; }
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
            var target=trip.job=="farm"?l.garden:trip.job=="cook"?l.fire:l.woods+Vector3.forward*3;
            p.facing=Vector3.ProjectOnPlane(target-p.body.position,Vector3.up).normalized;
            if(p.facing==Vector3.zero) p.facing=Vector3.forward;
            l.prop=new GameObject(trip.job+" tool").transform;
            l.prop.SetParent(transform,false);
            float length=trip.job=="cook"?.7f:1.55f;
            Part(l.prop,bark,new(0,-.24f,0),new(.034f,length,.034f));
            if(trip.job=="farm") Part(l.prop,iron,new(0,-.97f,.09f),new(.2f,.04f,.23f));
            if(trip.job=="cook") Part(l.prop,bark,new(0,-.59f,0),new(.12f,.17f,.056f),false,PrimitiveType.Sphere);
            if(trip.job=="hunt")
            {
                Part(l.prop,iron,new(0,.61f,0),new(.069f,.23f,.04f),false,PrimitiveType.Sphere);
                l.quarry=new GameObject("Hare").transform;
                l.quarry.SetParent(transform,false);
                l.quarry.position=Ground(target.x,target.z);
                Part(l.quarry,bark,new(0,.21f,0),new(.34f,.34f,.55f),false,PrimitiveType.Sphere);
                Part(l.quarry,bark,new(0,.39f,.23f),Vector3.one*.24f,false,PrimitiveType.Sphere);
                foreach(int s in new[]{-1,1}) Part(l.quarry,bark,new(s*.06f,.56f,.2f),new(.068f,.27f,.055f),false,PrimitiveType.Sphere);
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
                "farm"=>new(-.24f,-.7f+.67f*swing,.8f),
                "cook"=>new(.3f*Mathf.Cos(phase),-.54f,.82f+.18f*swing),
                "eat"=>new(.11f,.68f+.28f*swing,.24f),
                "hunt"=>new(-.15f,.13f,.96f),
                "trade" or "help" or "befriend"=>new(-.12f,-.18f,.78f+.14f*swing),
                "sleep"=>new(.05f,.67f,.15f),
                _=>Vector3.zero };
            if(aim==Vector3.zero) return;
            var world=body.TransformDirection(aim);
            p.shoulder.rotation=Quaternion.FromToRotation(p.elbow.position-p.shoulder.position,
                world+Vector3.down*.48f)*p.shoulder.rotation;
            p.elbow.rotation=Quaternion.FromToRotation(p.wrist.position-p.elbow.position,world)*p.elbow.rotation;
            if(l.quarry)
            {
                var spot=l.quarry.position;
                l.quarry.position=Ground(spot.x,spot.z)+Vector3.up*(.12f*Mathf.Abs(swing));
            }
            if(l.prop)
            {
                l.prop.position=p.wrist.position;
                l.prop.up=act=="hunt"?world.normalized:Vector3.Lerp(Vector3.up,-world.normalized,.48f).normalized;
            }
        }
    }

    public sealed partial class ValleyAI
    {
        internal void Record(string who,string other,string action) =>
            villagers.Post(new { type="encounter",who,other,action });
    }
}
