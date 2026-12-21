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

        internal bool Neighbours(out string a,out string b)
        {
            a=b=null;
            float best=-1;
            var camera=Camera.main;
            bool Free(Resident p) => p.order==null && p.talkingTo==null && p.socialRest<=Time.time &&
                p.greeting<=0 && (!sheltered || (p.body.position-p.stall).sqrMagnitude<.4f);
            for(int i=0;i<people.Count;i++)
            {
                var p=people[i];
                if(!Free(p)) continue;
                for(int j=i+1;j<people.Count;j++)
                {
                    var q=people[j];
                    if(q.settlement!=p.settlement || !Free(q) ||
                        (p.body.position-q.body.position).sqrMagnitude>16) continue;
                    float score=p.Range(0,1);
                    if(camera && (camera.transform.position-p.body.position).sqrMagnitude<625) {
                        var view=camera.WorldToViewportPoint(p.body.position+Vector3.up);
                        score*=view.z>0 && view.x>0 && view.x<1 && view.y>0 && view.y<1 ? 12 : 3;
                    }
                    if(score<=best) continue;
                    best=score;
                    a=Ids[i]; b=Ids[j];
                    if(p.Range(0,1)<.5f) (a,b)=(b,a);
                }
            }
            return a!=null;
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
            "Compare plans for the evening."
        };

        void ReceiveTalk(JObject msg)
        {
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
            chats.Clear();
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

            if(chats.Count!=0 || Time.time<nextChat || core.TimeOfDayHours<6 || core.TimeOfDayHours>=21) return;
            nextChat=Time.time+3;
            if(!market.Neighbours(out var a,out var b)) return;
            var topic=Topics[social.Next(Topics.Length)];
            if(!villagers.Post(new {type="converse",npc_a=a,npc_b=b,
                @event="Casual chat between neighbours. "+topic+
                    " Reply naturally in one short sentence. Decide independently: stay, walk to square, work at stall or rest under awning. Use only those destinations.",
                weather=core.ActiveWeatherPreset.ToString(),hour=core.TimeOfDayHours,
                season=core.Season.ToString(),mood_score=mood,turns=social.Next(2,5)})) return;
            Spontaneous++;
            nextChat=Time.time+social.Next(17,41);
        }

        GUIStyle caption;
        void OnGUI()
        {
            if(Event.current.type!=EventType.Repaint || chats.Count==0 || !market) return;
            var cam=Camera.main;
            if(!cam) return;
            caption ??= new GUIStyle(GUI.skin.label) { alignment=TextAnchor.MiddleCenter,
                wordWrap=true,richText=false,fontStyle=FontStyle.Bold,normal={textColor=Color.white} };
            caption.fontSize=Mathf.Clamp(Screen.height/42,15,34);
            var old=GUI.color;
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

