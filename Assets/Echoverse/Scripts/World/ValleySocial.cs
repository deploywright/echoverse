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

        internal bool RequestTravel(object request) => ResidentsOnline && villagers.Post(request);

        void ReceiveTalk(JObject msg)
        {
            if((string)msg["type"]=="travel_choice")
            {
                GetComponent<ValleyTravelers>()?.Accept(msg);
                return;
            }
            if((string)msg["type"]=="considered")
            {
                string who=(string)msg["npc_id"];
                if(pendingIdeas.TryGetValue(who,out var key) && key==(string)msg["request"])
                { pendingIdeas.Remove(who); expires.Remove(who); }
                return;
            }
            if((string)msg["type"]=="intention") { Intent(msg); return; }
            if((string)msg["type"]=="player_reply") { ResidentMessage(msg); return; }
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

        internal void InterruptNpcChats(string npcId)
        {
            if (string.IsNullOrEmpty(npcId)) return;
            var remove = new List<string>();
            foreach (var entry in chats)
            {
                var c = entry.Value;
                if (c.a == npcId || c.b == npcId)
                    remove.Add(entry.Key);
            }
            foreach (string key in remove)
                if (chats.Remove(key, out var c)) Release(c);
            pendingIdeas.Remove(npcId);
            expires.Remove(npcId);
        }

        void ResetTalk()
        {
            if (chats.Count > 0) ValleyAcoustics.Instance?.InterruptSpeech();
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
                if(c.words != null && Time.time < c.deadline &&
                   ValleyAcoustics.Instance && ValleyAcoustics.Instance.HasSpeech(c.speaker)) continue;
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
                    ValleyAcoustics.Instance?.EnqueueNpcLine(c.speaker, c.words, (string)msg["emotion"] ?? "calm");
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
                // Autonomous & camera-independent: every resident decides regardless of camera distance!
                float score=(float)social.NextDouble();
                if(score>best) {a=id;best=score;}
            }
            if(a==null) return;
            var perception = market.BuildPerception(a);
            foreach(var id in perception.visible_npcs)
                if(id!=a && !pendingIdeas.ContainsKey(id) && market.Near(a,id)) { b=id; break; }
            string request=System.Guid.NewGuid().ToString("N");
            if(!villagers.Post(new {
                type="consider", npc_id=a, peer=b, request,
                needs=market.Needs(a), perception,
                current_activity="", allow_abort=true,
                walking=market.Walking(a),
                hour=core.TimeOfDayHours, weather=core.ActiveWeatherPreset.ToString(),
                temperature_c=core.AmbientTempC, sheltered=market.SeekingShelter
            })) return;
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
            if(!market.Ready(a) && !(bool)(msg["abort_current"] ?? false)) return;
            market.RecordIntentionMeta(a, (string)msg["request"], (string)msg["reason"], msg["plan_steps"] as JArray);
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
        public bool ShowBubbleExtras = true;
        public bool HideAllWorldUI;
        public int ActiveChatCount => chats.Count;
        readonly List<Rect> _drawnBubbles = new();
        GUIStyle caption, captionMeta;
        void OnGUI()
        {
            if(HideAllWorldUI || (Echoverse.UI.ValleyStudioUI.Instance != null && Echoverse.UI.ValleyStudioUI.Instance.IsAnyPanelOpen) || Event.current.type!=EventType.Repaint || (chats.Count==0 && pendingIdeas.Count==0 && !VoiceRoutingUiVisible) || !market) return;
            var cam=Camera.main;
            if(!cam) return;
            caption ??= new GUIStyle(GUI.skin.label) { alignment=TextAnchor.MiddleCenter,
                wordWrap=true,richText=false,fontStyle=FontStyle.Bold,normal={textColor=Color.white} };
            captionMeta ??= new GUIStyle(GUI.skin.label) { alignment=TextAnchor.MiddleCenter,
                wordWrap=false,richText=false,fontStyle=FontStyle.Normal,normal={textColor=new Color(.96f,.85f,.58f)} };
            caption.fontSize=Mathf.Clamp(Screen.height/42,14,30);
            captionMeta.fontSize=Mathf.Clamp(Screen.height/76,10,15);
            _drawnBubbles.Clear();
            var old=GUI.color;
            foreach(var id in pendingIdeas.Keys)
            {
                var spot=market.Crown(id);
                var point=cam.WorldToScreenPoint(spot);
                if(point.z<=0 || point.z>20 || Physics.Linecast(cam.transform.position,spot,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
                GUI.color=new Color(.08f,.12f,.15f,.82f);
                var r=new Rect(point.x-24,Screen.height-point.y-28,48,26);
                GUI.Box(r,new string('.',1+(int)(Time.time*3)%3));
                _drawnBubbles.Add(r);
            }
            foreach(var chat in chats.Values)
            {
                bool thinking=chat.words==null;
                string speakerId=thinking ? (chat.speaker==chat.a ? chat.b : chat.a) : chat.speaker;
                var point=market.Crown(speakerId);
                var screen=cam.WorldToScreenPoint(point);
                float distance=Vector3.Distance(cam.transform.position,point);
                if(screen.z<=0 || screen.x<0 || screen.x>Screen.width || distance>26 ||
                    Physics.Linecast(cam.transform.position,point,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
                string line=thinking ? new string('.',1+(int)(Time.time*3)%3) : chat.words;
                float width=thinking?60:Mathf.Min(Screen.width*.52f,caption.fontSize*18);
                var content=new GUIContent(line);
                float headerH=(ShowBubbleExtras && !thinking) ? captionMeta.fontSize+6 : 0;
                float height=caption.CalcHeight(content,width-24)+14+headerH;
                var rect=new Rect(Mathf.Clamp(screen.x-width/2,6,Screen.width-width-6),
                    Screen.height-screen.y-height,width,height);
                // Anti-overlap shift upward if another bubble collides
                for(int k=0;k<4;k++)
                {
                    bool hit=false;
                    foreach(var other in _drawnBubbles)
                        if(rect.Overlaps(other)) { rect.y=other.y-height-6; hit=true; }
                    if(!hit) break;
                }
                if(rect.y<0 || rect.yMax>Screen.height) continue;
                _drawnBubbles.Add(rect);
                float alpha=Mathf.Clamp01((26-distance)/6);
                GUI.color=new Color(.05f,.08f,.105f,.92f*alpha);
                GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,GUI.color,0,10);
                GUI.color=new Color(.99f,.84f,.55f,alpha);
                GUI.DrawTexture(new Rect(screen.x-7,rect.yMax-2,14,3),Texture2D.whiteTexture);
                if(ShowBubbleExtras && !thinking)
                {
                    GUI.color=new Color(.99f,.86f,.58f,alpha);
                    GUI.Label(new Rect(rect.x+8,rect.y+3,rect.width-16,headerH),speakerId.Replace('_',' ').ToUpperInvariant(),captionMeta);
                }
                GUI.color=new Color(1,.98f,.92f,alpha);
                GUI.Label(new Rect(rect.x+12,rect.y+headerH,rect.width-24,height-headerH),content,caption);
            }
            DrawVoiceRoutingUI(cam);
            GUI.color=old;
        }

        public bool StartGroupChat(List<string> participants, string topic)
        {
            if(villagers==null || participants==null || participants.Count<2) return false;
            var c=WorldEngineHub.Instance.Core;
            return villagers.Post(new {
                type="converse_group", npc_a=participants[0], npc_b=participants[1],
                participants, @event=topic,
                weather=c.ActiveWeatherPreset.ToString(), hour=c.TimeOfDayHours,
                season=c.Season.ToString(), mood_score=mood, turns=participants.Count
            });
        }
    }
}

