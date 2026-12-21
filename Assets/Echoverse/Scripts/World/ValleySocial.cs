using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Echoverse.World
{
    public sealed partial class VillageMarket
    {
        internal Vector3 Crown(string id)
        {
            var p=Lookup(id);
            if(p==null) return Vector3.zero;
            return p.head ? p.head.position+Vector3.up*.39f : p.body.position+Vector3.up*2.1f;
        }

        internal void Chat(string id,string peer)
        {
            var p=Lookup(id);
            if(p==null) return;
            p.talkingTo=peer;
            if(peer==null) p.socialRest=Time.time+p.Range(22,55);
        }

        internal static IEnumerable<string> Citizens=>Ids;
        internal bool Walking(string id) => Lookup(id) is Resident p && journeys.ContainsKey(p);
        internal bool Ready(string id)
        {
            var p=Lookup(id);
            return p!=null && p.life!=null && (p.life.activity==null || p.life.inside) && p.order==null && p.talkingTo==null &&
                p.socialRest<=Time.time && p.greeting<=0;
        }
        internal bool Near(string a,string b) => Ready(b) && (Crown(a)-Crown(b)).sqrMagnitude<16;

        internal void Perform(string id,string peer,string action)
        {
            string place=action switch {
                "browse" or "work"=>"stall", "shelter"=>"awning",
                "visit_well"=>"well","gather"=>"square", _=>"stay" };
            string pose=action switch {
                "watch"=>"look_sky","survey"=>"point","stretch"=>"shrug",
                "wave"=>"wave","browse"=>"nod","gather"=>"wave", _=>"none" };
            Direct(new ValleyOrder {npc_id=id,action=action,gesture=pose,target_location=place,
                speed_mode=place=="stay"?"idle":"walk",duration_sec=Lookup(id).Range(10,26),
                look_at_npc_id=peer});
        }
    }

    public sealed partial class ValleyAI
    {
        sealed class Exchange
        {
            public string a,b,speaker,words;
            public float until,deadline;
            public readonly Queue<JObject> pending=new Queue<JObject>();
        }

        readonly Dictionary<string,Exchange> chats=new Dictionary<string,Exchange>();
        readonly List<string> finished=new List<string>();
        readonly System.Random social=new System.Random();
        float nextChat;
        void Start() => nextChat=Time.time+4;
        public int Spontaneous { get; private set; }
        static readonly string[] Topics={
            "Ask about a small detail of today's work.",
            "Share a local rumour or joke.",
            "Suggest walking together or staying outside.",
            "Discuss a break in the shade or staying here.",
            "Ask about a neighbour or a favourite meal.",
            "Discuss going fishing by the river.",
            "An old disagreement comes up. Decide whether to argue or leave.",
            "Compare plans for the evening."
        };

        void ReceiveTalk(JObject msg)
        {
            if((string)msg["type"]=="considered")
            {
                string who=(string)msg["npc_id"];
                if(pendingIdeas.TryGetValue(who,out var key) && key==(string)msg["request"])
                { pendingIdeas.Remove(who); expires.Remove(who); }
                return;
            }
            if((string)msg["type"]=="intention") { Intent(msg); return; }
            var id=(string)msg["conversation_id"];
            if(id==null || !market) { ResidentMessage(msg); return; }
            if((string)msg["type"]=="conversation_started" && msg["participants"] is JArray ids && ids.Count==2)
            {
                var c=new Exchange { a=(string)ids[0], b=(string)ids[1],deadline=Time.time+110 };
                chats[id]=c;
                market.Chat(c.a,c.b);
                market.Chat(c.b,c.a);
                return;
            }
            if(chats.TryGetValue(id,out var chat)) chat.pending.Enqueue(msg);
            else ResidentMessage(msg);
        }

        void Release(Exchange c)
        {
            if(!market) return;
            market.Chat(c.a,null);
            market.Chat(c.b,null);
        }

        void ResetTalk()
        {
            foreach(var c in chats.Values) Release(c);
            chats.Clear(); pendingIdeas.Clear(); expires.Clear();
            nextChat=Time.time+4;
        }

        void SocialTick(WorldSimulationCore core)
        {
            if(!ResidentsOnline || !market) { ResetTalk(); return; }
            if(core.LegacyEngine.Clock.IsPaused) return;
            finished.Clear();
            foreach(var entry in chats)
            {
                var c=entry.Value;
                if(Time.time<c.until) continue;
                c.words=null;
                while(c.pending.Count>0)
                {
                    var msg=c.pending.Dequeue();
                    string kind=(string)msg["type"];
                    if(kind=="conversation_ended") { finished.Add(entry.Key); break; }
                    ResidentMessage(msg);
                    if(kind!="npc_line") continue;
                    c.words=(string)msg["say"] ?? "";
                    c.speaker=(string)msg["npc_id"];
                    c.until=Time.time+Mathf.Clamp(1.5f+c.words.Length*.048f,3,8);
                    c.deadline=c.until+110;
                    break;
                }
                if(Time.time>c.deadline) finished.Add(entry.Key);
            }
            foreach(string key in finished)
                if(chats.Remove(key,out var c)) Release(c);

            if(Time.time>=nextChat) Decide(core);
        }
        readonly Dictionary<string,string> pendingIdeas=new Dictionary<string,string>();
        readonly Dictionary<string,float> expires=new Dictionary<string,float>();
        public int Decisions { get; private set; }
        public string LastChoice { get; private set; }

        void Decide(WorldSimulationCore core)
        {
            nextChat=Time.time+2;
            foreach(var id in VillageMarket.Citizens)
                if(expires.TryGetValue(id,out float end) && Time.time>end)
                {
                    expires.Remove(id);
                    pendingIdeas.Remove(id);
                }
            if(pendingIdeas.Count>=2) return;
            string a=null,b=null;
            float best=-1;
            foreach(var id in VillageMarket.Citizens)
            {
                if(pendingIdeas.ContainsKey(id) || !market.Ready(id)) continue;
                float score=(float)social.NextDouble();
                var cam=Camera.main;
                if(cam && (cam.transform.position-market.Crown(id)).sqrMagnitude<625) score*=2;
                if(score>best) {a=id;best=score;}
            }
            if(a==null) return;
            foreach(var id in VillageMarket.Citizens)
                if(id!=a && !pendingIdeas.ContainsKey(id) && market.Near(a,id)) { b=id; break; }
            string request=System.Guid.NewGuid().ToString("N");
            if(!villagers.Post(new {type="consider",npc_id=a,peer=b,request,needs=market.Needs(a),walking=market.Walking(a),
                hour=core.TimeOfDayHours,weather=core.ActiveWeatherPreset.ToString(),sheltered=market.SeekingShelter})) return;
            pendingIdeas[a]=request;
            expires[a]=Time.time+95;
            nextChat=Time.time+social.Next(1,4);
        }

        void Intent(JObject msg)
        {
            string a=(string)msg["npc_id"], b=(string)msg["peer"], act=(string)msg["action"];
            if(a==null || !pendingIdeas.TryGetValue(a,out var token) || token!=(string)msg["request"]) return;
            pendingIdeas.Remove(a);
            expires.Remove(a);
            if(!market.Ready(a)) return;
            var core=WorldEngineHub.Instance.Core;
            if(market.Special(a,b,act)) { Decisions++; LastChoice=a+" "+act; return; }
            Decisions++;
            LastChoice=a+" "+act;
            if(act=="talk" || act=="argue")
            {
                if(b==null || pendingIdeas.ContainsKey(b) || !market.Near(a,b)) return;
                if(act=="argue") Record(a,b,act);
                string topic=act=="argue" ? "Voice your disagreement without violence." :
                    ((string)msg["reason"] ?? Topics[social.Next(Topics.Length)]);
                if(villagers.Post(new {type="converse",npc_a=a,npc_b=b,
                    @event=topic+" Use your memories. You can end this conversation by choosing leave.",
                    weather=core.ActiveWeatherPreset.ToString(),hour=core.TimeOfDayHours,
                    season=core.Season.ToString(),mood_score=mood,turns=social.Next(2,5)})) Spontaneous++;
                return;
            }
            market.Perform(a,b,act);
        }
        GUIStyle caption;
        void OnGUI()
        {
            if(Event.current.type!=EventType.Repaint || (chats.Count==0 && pendingIdeas.Count==0) || !market) return;
            var cam=Camera.main;
            if(!cam) return;
            caption ??= new GUIStyle(GUI.skin.label) { alignment=TextAnchor.MiddleCenter,
                wordWrap=true,richText=false,fontStyle=FontStyle.Bold,normal={textColor=Color.white} };
            caption.fontSize=Mathf.Clamp(Screen.height/42,15,34);
            var old=GUI.color;
            foreach(var id in pendingIdeas.Keys)
            {
                var spot=market.Crown(id);
                var point=cam.WorldToScreenPoint(spot);
                if(point.z<=0 || point.z>20 || Physics.Linecast(cam.transform.position,spot,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
                GUI.Box(new Rect(point.x-24,Screen.height-point.y-28,48,27),new string('.',1+(int)(Time.time*3)%3));
            }
            foreach(var chat in chats.Values)
            {
                bool thinking=chat.words==null;
                var point=market.Crown(thinking ? (chat.speaker==chat.a ? chat.b : chat.a) : chat.speaker);
                var screen=cam.WorldToScreenPoint(point);
                float distance=Vector3.Distance(cam.transform.position,point);
                if(screen.z<=0 || screen.x<0 || screen.x>Screen.width || distance>23 ||
                    Physics.Linecast(cam.transform.position,point,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
                string line=thinking ? new string('.',1+(int)(Time.time*3)%3) : chat.words;
                float width=thinking?56:Mathf.Min(Screen.width*.63f,caption.fontSize*19);
                var content=new GUIContent(line);
                float height=caption.CalcHeight(content,width-24)+14;
                var rect=new Rect(Mathf.Clamp(screen.x-width/2,6,Screen.width-width-6),
                    Screen.height-screen.y-height,width,height);
                if(rect.y<0 || rect.yMax>Screen.height) continue;
                float alpha=Mathf.Clamp01((23-distance)/5);
                GUI.color=new Color(.055f,.09f,.105f,.91f*alpha);
                GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,GUI.color,0,13);
                GUI.color=new Color(.99f,.84f,.55f,alpha);
                GUI.DrawTexture(new Rect(screen.x-7,rect.yMax-2,14,3),Texture2D.whiteTexture);
                GUI.color=new Color(1,.98f,.91f,alpha);
                GUI.Label(new Rect(rect.x+12,rect.y,rect.width-24,height),content,caption);
            }
            GUI.color=old;
        }
    }
}

