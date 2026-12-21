using UnityEngine;
using System.Collections.Generic;

namespace Echoverse.World
{
    public sealed partial class VillageMarket
    {
        sealed class Outing
        {
            public List<Vector3> route=new List<Vector3>();
            public int step;
            public bool returning,ready,fish,rewarded;
            public string job;
            public float rest,blocked;
            public Transform rod;
        }
        readonly Dictionary<Resident,Outing> journeys=new Dictionary<Resident,Outing>();
        public int Outings => journeys.Count;
        public int Fishing {get;private set;}
        public int RouteFailures {get;private set;}
        void Depart(Resident p,bool fish)
        {
            if(journeys.ContainsKey(p) || sheltered) return;
            var trip=new Outing {fish=fish,rest=p.Range(12,30)};
            journeys.Add(p,trip);
            float z=p.settlement=="Mill Hill" ? -122 : p.settlement=="Orchard End" ? -121 : -75;
            z+=p.Range(-3,3);
            float side=Mathf.Sign(p.stall.x);
            float x=fish ? WorldTopology.GetRiverCenterX(z)+side*(WorldTopology.GetRiverHalfWidth(z)+1.6f)
                : side*p.Range(44,63);
            StartCoroutine(Plan(p,trip,Ground(x,z)));
        }

        // Incremental search on the actual terrain. Prefer roads but never walk through a wall.
        System.Collections.IEnumerator Plan(Resident p,Outing trip,Vector3 goal)
        {
            var start=p.body.position;
            var open=new SortedSet<(float,int,int)>();
            var cost=new Dictionary<Vector2Int,float>();
            var back=new Dictionary<Vector2Int,Vector2Int>();
            var seen=new HashSet<Vector2Int>();
            var positions=new Dictionary<Vector2Int,Vector3>();
            var zero=Vector2Int.zero;
            open.Add((0,0,0)); cost[zero]=0; positions[zero]=start;
            int budget=0;
            while(open.Count>0 && seen.Count<2400)
            {
                if(++budget>=10)
                {
                    budget=0;
                    yield return null;
                    if(!journeys.TryGetValue(p,out var active) || active!=trip) yield break;
                }
                var item=open.Min;
                open.Remove(item);
                var here=new Vector2Int(item.Item2,item.Item3);
                if(!seen.Add(here)) continue;
                var from=positions[here];
                if((from-goal).sqrMagnitude<(trip.job!=null?1.25f:5f))
                {
                    for(var k=here;k!=zero;k=back[k]) trip.route.Add(positions[k]);
                    trip.route.Add(start);
                    trip.route.Reverse();
                    if(Household(trip))
                    {
                        var home=p.life.home;
                        trip.route.Add(Ground(home.x,home.z+2.6f));
                        trip.route.Add(Ground(home.x,home.z+1.2f));
                        trip.route.Add(Ground(home.x+(people.IndexOf(p)%3-1)*1.1f,home.z));
                    }
                    trip.ready=true;
                    yield break;
                }
                for(int i=-1;i<=1;i++) for(int j=-1;j<=1;j++)
                {
                    var key=here+new Vector2Int(i,j);
                    if(seen.Contains(key)) continue;
                    if(!positions.TryGetValue(key,out var to))
                        positions[key]=to=Ground(start.x+key.x*1.5f,start.z+key.y*1.5f);
                    var delta=to-from;
                    if(Mathf.Abs(delta.y)>1.05f || WorldTopology.IsInRiverOrLakeWater(to.x,to.z,out _)) continue;
                    float price=cost[here]+delta.magnitude*(WorldTopology.GetRoadDistance(to.x,to.z)<3 ? 1 : 1.24f);
                    if(cost.TryGetValue(key,out float old) && old<=price) continue;
                    if(Physics.CapsuleCast(from+Vector3.up*.48f,from+Vector3.up*1.42f,.28f,
                        delta.normalized,delta.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
                    cost[key]=price;
                    back[key]=here;
                    open.Add((price+1.4f*Vector3.Distance(to,goal),key.x,key.y));
                }
            }
            RouteFailures++;
            int failIdx = people.IndexOf(p);
            if (failIdx >= 0 && failIdx < Ids.Length)
                brain?.ReportOutcome(Ids[failIdx], trip.job ?? (trip.fish ? "fish" : "walk"), "blocked", "Path was blocked or too steep to reach destination.", p.activeRequestId, null, "stay", -0.25f, 0.5f);
            journeys.Remove(p);
        }

        bool Travel(Resident p,bool close,float dt,ref Vector3 target,ref float pace)
        {
            if(!journeys.TryGetValue(p,out var trip)) return false;
            target=p.body.position;
            if(!trip.ready)
            {
                if(close && !Household(trip)) journeys.Remove(p);
                return !close || Household(trip);
            }
            if((close && !Household(trip)) || trip.blocked>6) trip.returning=true;
            if(trip.returning) FinishJob(p,trip);
            if(trip.returning && trip.rod)
            {
                Destroy(trip.rod.gameObject);
                trip.rod=null;
            }
            if(!trip.returning && (p.talkingTo!=null || p.order?.action=="wait")) return true;
            if(trip.returning && trip.step>=trip.route.Count) trip.step=trip.route.Count-1;
            if(trip.step<0)
            {
                journeys.Remove(p);
                p.order=null;
                return false;
            }
            if(trip.step<trip.route.Count)
            {
                target=trip.route[trip.step];
                pace=close?2.6f:1.65f;
                trip.blocked+=dt;
                if((target-p.body.position).sqrMagnitude<.18f)
                {
                    trip.step+=trip.returning?-1:1;
                    trip.blocked=0;
                    target=p.body.position;
                }
                return true;
            }
            if(trip.job!=null) WorkAtSite(p,trip);
            if(Household(trip)) return true;
            trip.rest-=dt;
            if(trip.rest<=0) trip.returning=true;
            if(trip.fish)
            {
                Fishing++;
                p.facing=Vector3.right*Mathf.Sign(WorldTopology.GetRiverCenterX(target.z)-target.x);
                if(!trip.rod)
                {
                    trip.rod=GameObject.CreatePrimitive(PrimitiveType.Cylinder).transform;
                    trip.rod.name="Willow fishing pole";
                    trip.rod.SetParent(transform,true);
                    var hit=trip.rod.GetComponent<Collider>();
                    hit.enabled=false;
                    Destroy(hit);
                    trip.rod.localScale=new(.031f,1.74f,.031f);
                    trip.rod.GetComponent<Renderer>().sharedMaterial=p.body.GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterial;
                }
            }
            return true;
        }
        void CastLine(Resident p)
        {
            if(!journeys.TryGetValue(p,out var trip) || !trip.rod || !p.wrist) return;
            var direction=(p.facing+Vector3.up*(.24f+.09f*Mathf.Sin(Time.time*2))).normalized;
            if(p.elbow) p.elbow.rotation=Quaternion.FromToRotation(p.wrist.position-p.elbow.position,direction)*p.elbow.rotation;
            trip.rod.up=direction;
            trip.rod.position=p.wrist.position+direction*1.55f;
        }
    }
}
