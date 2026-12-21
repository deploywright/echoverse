using System.Collections.Generic;
using UnityEngine;

namespace Echoverse.World
{
    public sealed partial class VillageMarket
    {
        public sealed class PerceptionData
        {
            public List<string> visible_npcs = new();
            public Dictionary<string, string> visible_npc_activities = new();
            public List<string> heard_sounds = new();
            public List<string> obstacles = new();
            public List<string> hazards = new();
            public string weather = "Clear";
            public bool weather_changed;
            public List<string> usable_resources = new();
            public bool player_visible;
            public float player_distance = -1f;
            public bool echo_visible;
            public float echo_distance = -1f;
            public List<string> witnessed_fight_between = new();
            public bool is_indoor;
            public float temperature_c = 14f;
        }

        const float VisionRange = 26f;
        const float VisionHalfAngleCos = -0.34f; // ~140 deg cone (cos(110))
        const float HearingRange = 20f;
        readonly Dictionary<string, string> _lastPerceivedWeather = new();

        internal bool CanSeePoint(Resident viewer, Vector3 target, float maxRange = VisionRange)
        {
            var eye = viewer.head ? viewer.head.position : viewer.body.position + Vector3.up * 1.55f;
            var to = target - eye;
            float dist = to.magnitude;
            if (dist > maxRange) return false;
            if (dist > 2.2f)
            {
                var flatFwd = Vector3.ProjectOnPlane(viewer.body.forward, Vector3.up).normalized;
                var flatDir = Vector3.ProjectOnPlane(to, Vector3.up).normalized;
                if (Vector3.Dot(flatFwd, flatDir) < VisionHalfAngleCos) return false;
            }
            return !Physics.Linecast(eye, target, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        internal List<string> GetWitnessesOf(string actorId, Vector3 eventPos, float hearRadius = HearingRange)
        {
            var witnesses = new List<string>();
            for (int i = 0; i < people.Count; i++)
            {
                var other = people[i];
                string oid = Ids[i];
                if (oid == actorId || other.life == null) continue;
                float dist = Vector3.Distance(other.body.position, eventPos);
                if (dist <= hearRadius && (dist <= 9f || CanSeePoint(other, eventPos + Vector3.up * 1.1f, hearRadius)))
                    witnesses.Add(oid);
            }
            return witnesses;
        }

        internal PerceptionData BuildPerception(string id)
        {
            var p = Lookup(id);
            var data = new PerceptionData();
            if (p == null || p.life == null || core == null) return data;

            string weatherName = core.ActiveWeatherPreset.ToString();
            data.weather = weatherName;
            data.temperature_c = core.AmbientTempC;
            if (_lastPerceivedWeather.TryGetValue(id, out var prevW) && prevW != weatherName)
                data.weather_changed = true;
            _lastPerceivedWeather[id] = weatherName;
            data.is_indoor = p.life.inside;

            var pos = p.body.position;
            // Detect nearby actors via true FoV + line-of-sight
            for (int i = 0; i < people.Count; i++)
            {
                var other = people[i];
                if (other == p) continue;
                float dist = Vector3.Distance(pos, other.body.position);
                if (dist > VisionRange) continue;
                var otherEye = other.head ? other.head.position : other.body.position + Vector3.up * 1.4f;
                if (!CanSeePoint(p, otherEye, VisionRange)) continue;
                string otherId = Ids[i];
                data.visible_npcs.Add(otherId);
                string act = other.life?.activity ?? other.order?.action ?? (journeys.ContainsKey(other) ? "walking" : "idle");
                data.visible_npc_activities[otherId] = act;
                if (other.life?.opponent != null && data.witnessed_fight_between.Count == 0)
                {
                    int oppIdx = people.IndexOf(other.life.opponent);
                    if (oppIdx >= 0)
                    {
                        data.witnessed_fight_between.Add(otherId);
                        data.witnessed_fight_between.Add(Ids[oppIdx]);
                        data.heard_sounds.Add("shouting and fighting nearby");
                    }
                }
            }

            // Player perception
            if (explorer)
            {
                float pd = Vector3.Distance(pos, explorer.transform.position);
                if (pd <= VisionRange && CanSeePoint(p, explorer.transform.position + Vector3.up * 1.4f, VisionRange))
                {
                    data.player_visible = true;
                    data.player_distance = Mathf.Round(pd * 10f) / 10f;
                }
            }

            // Echo / Little Listener perception
            var echo = GetComponent<LittleListener>();
            if (echo && echo.WorldAnchor != Vector3.zero)
            {
                float ed = Vector3.Distance(pos, echo.WorldAnchor);
                if (ed <= 14f)
                {
                    data.echo_visible = true;
                    data.echo_distance = Mathf.Round(ed * 10f) / 10f;
                }
            }

            // Hazards (only perceived if outdoors or severe!)
            if (core.RainIntensity > 0.35f) data.hazards.Add("heavy_rain");
            if (core.HailIntensity > 0.25f) data.hazards.Add("hailstorm");
            if (core.WindStrength > 0.72f) data.hazards.Add("high_wind");
            if (core.LightningFlash > 0.15f)
            {
                data.hazards.Add("lightning");
                data.heard_sounds.Add("thunderclap");
            }
            if (core.ExposedCampfireLit && !p.life.inside && Vector3.Distance(pos, new Vector3(0, pos.y, 0)) < 65f)
                data.hazards.Add("fire");
            if (data.witnessed_fight_between.Count > 0) data.hazards.Add("brawl");

            // Environmental & audio cue perception
            if (brain && brain.AudioOnline && !string.IsNullOrEmpty(brain.LastSound) && Time.unscaledTime - brain.LastSoundTime < 12f)
                data.heard_sounds.Add("strange_sound:" + brain.LastSound);

            // Usable resources near this NPC
            if (Vector3.Distance(pos, p.life.garden) < 28f) data.usable_resources.Add("wheat_garden");
            if (Vector3.Distance(pos, p.life.fire) < 25f) data.usable_resources.Add("cooking_fire");
            if (Vector3.Distance(pos, p.life.woods) < 40f) data.usable_resources.Add("woods_game_firewood");
            if (p.life.meals > 0) data.usable_resources.Add("meal_in_pack");
            if (p.life.raw > 0 || p.life.wheat > 0) data.usable_resources.Add("raw_ingredients");
            if (p.life.flour > 0) data.usable_resources.Add("flour");
            if (p.settlement == "Bell Square") data.usable_resources.Add("well_water");
            data.usable_resources.Add("river_fish");

            return data;
        }
    }
}
