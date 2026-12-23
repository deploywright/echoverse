using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace AgentInspect
{
    public static class SocialProbe
    {
        const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        public static string Check()
        {
            var sb = new StringBuilder();
            var ai = UnityEngine.Object.FindFirstObjectByType<Echoverse.World.ValleyAI>();
            var market = UnityEngine.Object.FindFirstObjectByType<Echoverse.World.VillageMarket>();
            if (!ai || !market)
            {
                return $"Missing components ai={ai != null} market={market != null}";
            }
            var at = ai.GetType();
            var mt = market.GetType();
            sb.AppendLine($"AI online={ai.ResidentsOnline} spontaneous={ai.Spontaneous} decisions={ai.Decisions} lastChoice={ai.LastChoice} activeChats={ai.ActiveChatCount} lines={ai.Lines} fallbacks={ai.Fallbacks} directed={ai.Directed}");
            var pending = at.GetField("pendingIdeas", Flags)?.GetValue(ai) as IDictionary;
            if (pending != null)
            {
                sb.AppendLine($"pendingIdeas={pending.Count}");
                foreach (DictionaryEntry e in pending) sb.AppendLine($"  pending {e.Key} -> {e.Value}");
            }
            var chats = at.GetField("chats", Flags)?.GetValue(ai) as IDictionary;
            if (chats != null)
            {
                sb.AppendLine($"chats={chats.Count}");
                foreach (DictionaryEntry e in chats) sb.AppendLine($"  chat {e.Key}");
            }
            var people = mt.GetField("people", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(market) as IList;
            var ids = mt.GetField("Ids", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null) as string[];
            if (people == null || ids == null)
            {
                sb.AppendLine("Reflection failed: people/ids missing");
                return sb.ToString();
            }
            var readyM = mt.GetMethod("Ready", Flags);
            var nearM = mt.GetMethod("Near", Flags);
            var percM = mt.GetMethod("BuildPerception", Flags);
            var crownM = mt.GetMethod("Crown", Flags);
            for (int i = 0; i < people.Count && i < ids.Length; i++)
            {
                var p = people[i];
                var pt = p.GetType();
                var body = pt.GetField("body", Flags)?.GetValue(p) as Transform;
                var life = pt.GetField("life", Flags)?.GetValue(p);
                var order = pt.GetField("order", Flags)?.GetValue(p);
                var talking = pt.GetField("talkingTo", Flags)?.GetValue(p);
                var pending2 = at.GetField("pendingIdeas", Flags)?.GetValue(ai) as IDictionary;
                bool ready = (bool)readyM.Invoke(market, new object[] { ids[i] });
                var crown = (Vector3)crownM.Invoke(market, new object[] { ids[i] });
                var perc = percM.Invoke(market, new object[] { ids[i] });
                var visField = perc.GetType().GetField("visible_npcs");
                var vis = visField?.GetValue(perc) as List<string>;
                string activity = life != null ? life.GetType().GetField("activity")?.GetValue(life) as string : null;
                bool inside = life != null && (bool)(life.GetType().GetField("inside")?.GetValue(life) ?? false);
                string orderText = order != null ? order.GetType().GetField("action")?.GetValue(order) as string : "-";
                var peerCandidates = new List<string>();
                if (vis != null)
                {
                    foreach (var other in vis)
                    {
                        if (other == ids[i]) continue;
                        if (pending2 != null && pending2.Contains(ids[i])) continue;
                        if ((bool)nearM.Invoke(market, new object[] { ids[i], other })) peerCandidates.Add(other);
                    }
                }
                sb.AppendLine($"[{i}] {ids[i]} ready={ready} pos={(body ? body.position.ToString("F1") : "null")} activity={activity ?? "-"} inside={inside} order={orderText ?? "-"} talking={talking ?? "-"} pending={pending2?.Contains(ids[i])} visible=[{(vis != null ? string.Join(",", vis) : "null")}] eligiblePeer=[{string.Join(",", peerCandidates)}]");
            }
            return sb.ToString();
        }
    }
}
