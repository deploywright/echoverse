using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;
using Echoverse.World;
using Echoverse.Tools;

namespace AgentInspect
{
    /// <summary>
    /// Live Play Mode verification probe for the expanded NPC activities.
    /// Not part of gameplay; compiled on demand via 'unity command script run'.
    /// </summary>
    public static class ActivityProbe
    {
        const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        const BindingFlags StaticFlags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        static T Find<T>() where T : UnityEngine.Object => UnityEngine.Object.FindFirstObjectByType<T>();

        static IList People(VillageMarket market) =>
            market?.GetType().GetField("people", Flags)?.GetValue(market) as IList;

        static string[] Ids(VillageMarket market) =>
            market?.GetType().GetField("Ids", StaticFlags)?.GetValue(null) as string[];

        static IDictionary Journeys(VillageMarket market) =>
            market?.GetType().GetField("journeys", Flags)?.GetValue(market) as IDictionary;

        public static string Status(string filter = "")
        {
            var sb = new StringBuilder();
            var ai = Find<ValleyAI>();
            var market = Find<VillageMarket>();
            if (market == null) return "no VillageMarket in scene (are you in Play Mode?)";
            var people = People(market);
            var ids = Ids(market);
            var journeys = Journeys(market);
            if (people == null || ids == null) return "reflection failed: people/Ids missing";

            sb.AppendLine($"editorPlaying={Application.isPlaying} scene={UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}");
            if (ai != null)
                sb.AppendLine($"AI residentsOnline={ai.ResidentsOnline} audioOnline={ai.AudioOnline} spontaneous={ai.Spontaneous} decisions={ai.Decisions} plans={ai.Plans} applied={ai.Applied} lines={ai.Lines} fallbacks={ai.Fallbacks} lastChoice={ai.LastChoice}");
            sb.AppendLine($"market outings={market.Outings} fishing={market.Fishing} vendorsWorking={market.VendorsWorking} routeFailures={market.RouteFailures}");

            for (int i = 0; i < people.Count && i < ids.Length; i++)
            {
                if (!string.IsNullOrEmpty(filter) && ids[i].IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                var p = people[i];
                var pt = p.GetType();
                var life = pt.GetField("life", Flags)?.GetValue(p);
                var body = pt.GetField("body", Flags)?.GetValue(p) as Transform;
                var order = pt.GetField("order", Flags)?.GetValue(p);
                var talking = pt.GetField("talkingTo", Flags)?.GetValue(p) as string;
                var settlement = pt.GetField("settlement", Flags)?.GetValue(p) as string;
                string activity = life?.GetType().GetField("activity", Flags)?.GetValue(life) as string;
                bool inside = life != null && (bool)(life.GetType().GetField("inside", Flags)?.GetValue(life) ?? false);
                var prop = life?.GetType().GetField("prop", Flags)?.GetValue(life) as Transform;
                string orderText = order != null ? order.GetType().GetField("action", Flags)?.GetValue(order) as string : "-";
                string tripText = "-";
                if (journeys != null && journeys.Contains(p))
                {
                    var tr = journeys[p];
                    var tt = tr.GetType();
                    string job = tt.GetField("job", Flags)?.GetValue(tr) as string;
                    bool ready = (bool)(tt.GetField("ready", Flags)?.GetValue(tr) ?? false);
                    bool returning = (bool)(tt.GetField("returning", Flags)?.GetValue(tr) ?? false);
                    int step = (int)(tt.GetField("step", Flags)?.GetValue(tr) ?? 0);
                    var route = tt.GetField("route", Flags)?.GetValue(tr) as IList;
                    float rest = (float)(tt.GetField("rest", Flags)?.GetValue(tr) ?? 0f);
                    tripText = $"job={job ?? "-"} ready={ready} step={step}/{route?.Count ?? 0} rest={rest:F1} returning={returning}";
                }
                string posText = body ? body.position.ToString("F1") : "null";
                sb.AppendLine($"[{i}] {ids[i]} settlement={settlement} pos={posText} activity={activity ?? "-"} inside={inside} prop={(prop ? prop.name : "-")} trip={tripText} order={orderText ?? "-"} talking={talking ?? "-"}");
            }
            return sb.ToString();
        }

        public static string Trigger(string id, string action, string partner = null)
        {
            var market = Find<VillageMarket>();
            if (market == null) return "no VillageMarket";
            bool ok = market.TriggerActivity(id, action, partner);
            return $"trigger id={id} action={action} partner={partner ?? "-"} ok={ok}";
        }

        public static string TriggerFree(string action, string settlement = "")
        {
            var market = Find<VillageMarket>();
            if (market == null) return "no VillageMarket";
            var people = People(market);
            var ids = Ids(market);
            var journeys = Journeys(market);
            if (people == null || ids == null) return "reflection failed";
            string lastSkip = "";
            for (int i = 0; i < people.Count && i < ids.Length; i++)
            {
                var p = people[i];
                var pt = p.GetType();
                var life = pt.GetField("life", Flags)?.GetValue(p);
                var order = pt.GetField("order", Flags)?.GetValue(p);
                var talking = pt.GetField("talkingTo", Flags)?.GetValue(p) as string;
                var settlementName = pt.GetField("settlement", Flags)?.GetValue(p) as string ?? "";
                bool inside = life != null && (bool)(life.GetType().GetField("inside", Flags)?.GetValue(life) ?? false);
                bool inTrip = journeys != null && journeys.Contains(p);
                if (!string.IsNullOrEmpty(settlement) && settlementName != settlement) continue;
                if (inside || inTrip || order != null || talking != null) { lastSkip = ids[i]; continue; }
                bool ok = market.TriggerActivity(ids[i], action, null);
                return $"triggerFree action={action} id={ids[i]} settlement={settlementName} ok={ok}";
            }
            return $"no free resident for action={action} settlement={settlement} (lastSkip={lastSkip})";
        }

        public static string Snap(string id)
        {
            var market = Find<VillageMarket>();
            if (market == null) return "no VillageMarket";
            bool ok = market.QaSnapActivityToWork(id);
            return $"snap id={id} ok={ok}";
        }

        public static string Finish(string id)
        {
            var market = Find<VillageMarket>();
            if (market == null) return "no VillageMarket";
            bool ok = market.QaFinishActivityNow(id);
            return $"finish id={id} ok={ok}";
        }

        static void DisableCameraControl()
        {
            foreach (var c in UnityEngine.Object.FindObjectsByType<Echoverse.Systems.ValleyCameraDirector>(FindObjectsSortMode.None)) c.enabled = false;
            foreach (var c in UnityEngine.Object.FindObjectsByType<Echoverse.Systems.SmartDirector>(FindObjectsSortMode.None)) c.enabled = false;
            foreach (var c in UnityEngine.Object.FindObjectsByType<Echoverse.Exploration.UnifiedCameraSystem>(FindObjectsSortMode.None)) c.enabled = false;
            foreach (var c in UnityEngine.Object.FindObjectsByType<Echoverse.Environment.EchoverseCameraController>(FindObjectsSortMode.None)) c.enabled = false;
        }

        public static string Env()
        {
            var hub = WorldEngineHub.Instance;
            var market = Find<VillageMarket>();
            if (hub?.Core == null) return "no WorldEngineHub";
            var c = hub.Core;
            return $"time={c.TimeOfDayHours:F2} weather={c.ActiveWeatherPreset} rain={c.RainIntensity:F2} snow={c.SnowIntensity:F2} hail={c.HailIntensity:F2} wind={c.WindStrength:F2} fog={c.FogDensity:F2} marketSheltered={(market != null && market.SeekingShelter)}";
        }

        public static string SetWorldUI(bool visible)
        {
            var ai = Find<ValleyAI>();
            int n = 0;
            foreach (var a in UnityEngine.Object.FindObjectsByType<ValleyAI>(FindObjectsSortMode.None))
            {
                a.HideAllWorldUI = !visible;
                n++;
            }
            return $"worldUI visible={visible} ai={n}";
        }

        public static string ResetCameraControl()
        {
            int n = 0;
            foreach (var c in UnityEngine.Object.FindObjectsByType<Echoverse.Systems.ValleyCameraDirector>(FindObjectsSortMode.None)) { c.enabled = false; n++; }
            foreach (var c in UnityEngine.Object.FindObjectsByType<Echoverse.Systems.SmartDirector>(FindObjectsSortMode.None)) { c.enabled = false; n++; }
            foreach (var c in UnityEngine.Object.FindObjectsByType<Echoverse.Exploration.UnifiedCameraSystem>(FindObjectsSortMode.None)) { c.enabled = false; n++; }
            foreach (var c in UnityEngine.Object.FindObjectsByType<Echoverse.Environment.EchoverseCameraController>(FindObjectsSortMode.None)) { c.enabled = false; n++; }
            return $"camera control disabled ({n} components)";
        }

        public static string SetTime(float hour)
        {
            var hub = WorldEngineHub.Instance;
            if (hub == null) return "no WorldEngineHub";
            var r = hub.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_hour", Value = hour });
            return $"setTime hour={hour} ok={r?.Success} detail={r?.Message}";
        }

        public static string SetWeather(string preset)
        {
            var hub = WorldEngineHub.Instance;
            if (hub == null) return "no WorldEngineHub";
            var r = hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = preset, Flag = false });
            return $"setWeather preset={preset} ok={r?.Success} detail={r?.Message}";
        }

        public static string SetOverlays(bool visible)
        {
            int docs = 0, canvases = 0;
            foreach (var d in UnityEngine.Object.FindObjectsByType<UnityEngine.UIElements.UIDocument>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (d.rootVisualElement == null) continue;
                d.rootVisualElement.style.display = visible ? UnityEngine.UIElements.DisplayStyle.Flex : UnityEngine.UIElements.DisplayStyle.None;
                docs++;
            }
            foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (c.rootCanvas != c) continue;
                c.enabled = visible;
                canvases++;
            }
            return $"overlays visible={visible} docs={docs} canvases={canvases}";
        }

        static Transform BodyOf(string id, out string settlement)
        {
            settlement = "";
            var market = Find<VillageMarket>();
            if (market == null) return null;
            var people = People(market);
            var ids = Ids(market);
            if (people == null || ids == null) return null;
            for (int i = 0; i < people.Count && i < ids.Length; i++)
            {
                if (ids[i] != id) continue;
                var p = people[i];
                settlement = p.GetType().GetField("settlement", Flags)?.GetValue(p) as string ?? "";
                return p.GetType().GetField("body", Flags)?.GetValue(p) as Transform;
            }
            return null;
        }

        public static string Frame(string id, float side = 2.2f, float dist = 3.6f, float height = 1.75f, float lookHeight = 1.05f)
        {
            var cam = Camera.main;
            if (cam == null) return "no Camera.main";
            var body = BodyOf(id, out _);
            if (body == null) return $"body not found for {id}";
            Vector3 pos = body.position;
            Vector3 fwd = Vector3.ProjectOnPlane(body.forward, Vector3.up);
            if (fwd.sqrMagnitude < 0.0001f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            cam.transform.position = pos + right * side + fwd * dist + Vector3.up * height;
            cam.transform.LookAt(pos + Vector3.up * lookHeight);
            return $"framed {id} cam={cam.transform.position:F2} target={pos:F2} fwd={fwd:F2}";
        }

        public static string FrameWorld(float x, float y, float z, float lx, float ly, float lz)
        {
            var cam = Camera.main;
            if (cam == null) return "no Camera.main";
            cam.transform.position = new Vector3(x, y, z);
            cam.transform.LookAt(new Vector3(lx, ly, lz));
            return $"framed world cam={cam.transform.position:F2} look={lx:F2},{ly:F2},{lz:F2}";
        }

        public static string Prop(string id)
        {
            var market = Find<VillageMarket>();
            if (market == null) return "no VillageMarket";
            var people = People(market);
            var ids = Ids(market);
            for (int i = 0; i < people.Count && i < ids.Length; i++)
            {
                if (ids[i] != id) continue;
                var p = people[i];
                var life = p.GetType().GetField("life", Flags)?.GetValue(p);
                var prop = life?.GetType().GetField("prop", Flags)?.GetValue(life) as Transform;
                if (prop == null) return $"{id} prop=null";
                int children = prop.childCount;
                var renderer = prop.GetComponentInChildren<Renderer>();
                return $"{id} prop={prop.name} children={children} pos={prop.position:F2} active={prop.gameObject.activeInHierarchy} hasRenderer={renderer != null}";
            }
            return $"id {id} not found";
        }

        public static string StartRecording(string desc)
        {
            var rec = DevFootageRecorder.EnsureInstance();
            if (rec.IsContinuousRecording) return $"already recording {rec.LastSavedPath}";
            string dir = rec.ToggleContinuousRecording("BTS", desc);
            return $"recording started dir={dir}";
        }

        public static string StopRecording(string desc)
        {
            var rec = DevFootageRecorder.EnsureInstance();
            if (!rec.IsContinuousRecording) return "not recording";
            string path = rec.ToggleContinuousRecording("BTS", desc);
            return $"recording stopped path={path} audio={rec.LastAudioStatus} pending={rec.HasPendingEncodes}";
        }

        public static string RecordingState()
        {
            var rec = DevFootageRecorder.EnsureInstance();
            return $"continuous={rec.IsContinuousRecording} pending={rec.HasPendingEncodes} lastSaved={rec.LastSavedPath} audio={rec.LastAudioStatus}";
        }

        public static string WaitEncodes(int timeoutMs = 180000)
        {
            var rec = DevFootageRecorder.EnsureInstance();
            bool done = rec.WaitForPendingEncodes(timeoutMs);
            return $"encodesDone={done} pending={rec.HasPendingEncodes} lastSaved={rec.LastSavedPath} audio={rec.LastAudioStatus}";
        }

        public static string Screenshot(string shortDesc, string description)
        {
            var rec = DevFootageRecorder.EnsureInstance();
            string path = rec.CaptureInstantScreenshot("06_BehindTheScenes", "BTS", shortDesc, description);
            return $"screenshot={path}";
        }

        public static string Preview(string path)
        {
            ScreenCapture.CaptureScreenshot(path);
            return $"preview requested -> {path}";
        }

        static readonly (string action, string preferred)[] ShowcasePlan = new[]
        {
            ("tend_garden", "bell_vendor_1"),
            ("pick_fruit", "orchard_vendor_1"),
            ("gather_mushrooms", "mill_vendor_1"),
            ("tend_animals", "bell_porter_1"),
            ("brew_tea", "orchard_porter_1"),
            ("weave_basket", "mill_porter_1"),
            ("sweep_square", "bell_buyer_1"),
            ("carry_supplies", "orchard_buyer_1"),
            ("wash_laundry", "mill_buyer_1"),
            ("tell_story", "bell_vendor_2"),
            ("skip_stones", "bell_vendor_1"),
        };

        static string _showcaseStatus = "idle";
        public static string ShowcaseStatus() => _showcaseStatus;

        static string ChooseFreeInternal(VillageMarket market, string preferred)
        {
            var people = People(market);
            var ids = market != null ? Ids(market) : null;
            var journeys = market != null ? Journeys(market) : null;
            if (people == null || ids == null) return null;
            int preferredIdx = -1;
            for (int pass = 0; pass < 2 && preferredIdx < 0; pass++)
            {
                for (int i = 0; i < people.Count && i < ids.Length; i++)
                {
                    if (pass == 0 && !string.IsNullOrEmpty(preferred) && ids[i] != preferred) continue;
                    var p = people[i];
                    var pt = p.GetType();
                    var life = pt.GetField("life", Flags)?.GetValue(p);
                    if (life == null) continue;
                    bool inside = (bool)(life.GetType().GetField("inside", Flags)?.GetValue(life) ?? false);
                    if (inside || (journeys != null && journeys.Contains(p))) continue;
                    if (pt.GetField("order", Flags)?.GetValue(p) != null) continue;
                    if (pt.GetField("talkingTo", Flags)?.GetValue(p) != null) continue;
                    preferredIdx = i;
                    break;
                }
            }
            return preferredIdx >= 0 ? ids[preferredIdx] : null;
        }

        static void FrameInternal(string id, float side, float dist, float height, float lookHeight)
        {
            var cam = Camera.main;
            var body = BodyOf(id, out _);
            if (cam == null || body == null) return;
            Vector3 pos = body.position;
            Vector3 fwd = Vector3.ProjectOnPlane(body.forward, Vector3.up);
            if (fwd.sqrMagnitude < 0.0001f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            cam.transform.position = pos + right * side + fwd * dist + Vector3.up * height;
            cam.transform.LookAt(pos + Vector3.up * lookHeight);
        }

        static void FrameFor(string id, string action)
        {
            switch (action)
            {
                case "gather_mushrooms": FrameInternal(id, 2.0f, 3.2f, 1.45f, 0.72f); break;
                case "brew_tea": FrameInternal(id, 2.0f, 3.6f, 1.55f, 0.85f); break;
                case "tend_animals": FrameInternal(id, 2.4f, 4.1f, 1.75f, 0.95f); break;
                case "weave_basket": FrameInternal(id, 2.4f, 3.8f, 1.7f, 0.85f); break;
                case "wash_laundry": FrameInternal(id, 2.2f, 3.8f, 1.7f, 0.95f); break;
                case "skip_stones": FrameInternal(id, 2.2f, 4.0f, 1.7f, 0.95f); break;
                case "tell_story": FrameInternal(id, 2.2f, 4.0f, 1.75f, 1.05f); break;
                case "carry_supplies": FrameInternal(id, 2.2f, 3.8f, 1.7f, 0.95f); break;
                case "pick_fruit": FrameInternal(id, 2.2f, 4.0f, 1.8f, 1.1f); break;
                default: FrameInternal(id, 2.2f, 3.9f, 1.8f, 1.0f); break;
            }
        }

        public static string DryShowcase()
        {
            var market = Find<VillageMarket>();
            if (market == null) return "no VillageMarket";
            if (Application.isPlaying == false) return "not playing";
            market.StartCoroutine(ShowcaseRoutine("dryrun", 2.0f, false, true));
            return "dry showcase started";
        }

        public static string Showcase(string desc = "ExpandedActivitiesAll11", float dwell = 3.0f, bool stills = true)
        {
            var market = Find<VillageMarket>();
            if (market == null) return "no VillageMarket";
            if (Application.isPlaying == false) return "not playing";
            var rec = DevFootageRecorder.EnsureInstance();
            if (rec.IsContinuousRecording) return "already recording";
            market.StartCoroutine(ShowcaseRoutine(desc, dwell, true, stills));
            return $"showcase started desc={desc} dwell={dwell} stills={stills}";
        }

        public static string CaptureSingleActivity(string action, string preferred = "", string shortDesc = "")
        {
            var market = Find<VillageMarket>();
            if (market == null) return "no VillageMarket";
            if (!Application.isPlaying) return "not playing";
            market.StartCoroutine(CaptureSingleActivityRoutine(action, preferred, shortDesc));
            return $"single capture started action={action} preferred={preferred}";
        }

        static IEnumerator CaptureSingleActivityRoutine(string action, string preferred, string shortDesc)
        {
            var sb = new StringBuilder();
            var market = Find<VillageMarket>();
            var hub = WorldEngineHub.Instance;
            var core = hub?.Core;
            var ai = Find<ValleyAI>();
            bool aiWasEnabled = ai != null && ai.enabled;
            bool prevAutoTime = core != null && core.AutoProgressTimeOfDay;
            string id = null;
            bool snapped = false;
            bool hasTool = false;
            string shotPath = "";
            try
            {
                _showcaseStatus = $"preparing {action}";
                if (aiWasEnabled) ai.enabled = false;
                DisableCameraControl();
                SetOverlays(false);
                SetWorldUI(false);
                if (hub != null && core != null)
                {
                    core.AutoProgressTimeOfDay = false;
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Clear", Flag = false });
                    core.SetTimeOfDay(10.5f);
                }

                float shelterDeadline = Time.time + 3.0f;
                while (market != null && market.SeekingShelter && Time.time < shelterDeadline)
                    yield return null;
                yield return new WaitForSeconds(0.5f);

                id = ChooseFreeInternal(market, preferred);
                if (id == null)
                {
                    sb.AppendLine($"skip {action}: no free resident");
                }
                else if (!market.TriggerActivity(id, action, null))
                {
                    sb.AppendLine($"fail trigger {action} id={id}");
                }
                else
                {
                    float deadline = Time.time + 8f;
                    while (Time.time < deadline)
                    {
                        if (market.QaSnapActivityToWork(id)) { snapped = true; break; }
                        yield return null;
                    }
                    if (!snapped)
                    {
                        sb.AppendLine($"fail snap {action} id={id} sheltered={market.SeekingShelter} hour={core?.TimeOfDayHours:F2}");
                    }
                    else
                    {
                        for (int i = 0; i < 3; i++)
                        {
                            yield return null;
                            FrameFor(id, action);
                        }
                        var rec = DevFootageRecorder.EnsureInstance();
                        string descTag = string.IsNullOrEmpty(shortDesc) ? $"Activity_{action}" : shortDesc;
                        shotPath = rec.CaptureInstantScreenshot(
                            "06_BehindTheScenes",
                            "BTS",
                            descTag,
                            $"Live PlayMode verification still of expanded NPC activity '{action}' ({id}) at its worksite with visible tool prop.");
                        float until = Time.time + 1.0f;
                        while (Time.time < until)
                        {
                            FrameFor(id, action);
                            yield return null;
                        }
                        hasTool = market.HasActiveTool(id);
                        sb.AppendLine($"still {action} id={id} -> {shotPath}");
                        sb.AppendLine($"step {action} id={id} hasTool={hasTool} outings={market.Outings} sheltered={market.SeekingShelter} hour={core?.TimeOfDayHours:F2}");
                        market.QaFinishActivityNow(id);
                    }
                }
            }
            finally
            {
                if (core != null) core.AutoProgressTimeOfDay = prevAutoTime;
                if (aiWasEnabled && ai != null) ai.enabled = true;
                SetOverlays(true);
                SetWorldUI(true);
                sb.AppendLine($"single capture complete action={action} snapped={snapped} hasTool={hasTool}");
                _showcaseStatus = "done\n" + sb;
                Debug.Log("[ActivityProbe] CaptureSingleActivity\n" + sb);
            }
        }

        static IEnumerator ShowcaseRoutine(string desc, float dwell, bool record, bool stills)
        {
            var sb = new StringBuilder();
            var market = Find<VillageMarket>();
            var hub = WorldEngineHub.Instance;
            var core = hub?.Core;
            var ai = Find<ValleyAI>();
            bool aiWasEnabled = ai != null && ai.enabled;
            bool prevAutoTime = core != null && core.AutoProgressTimeOfDay;
            try
            {
                if (aiWasEnabled) ai.enabled = false;
                DisableCameraControl();
                SetOverlays(false);
                SetWorldUI(false);
                if (hub != null && core != null)
                {
                    core.AutoProgressTimeOfDay = false;
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Clear", Flag = false });
                    core.SetTimeOfDay(10.5f);
                }
                _showcaseStatus = "preparing";
                yield return new WaitForSeconds(1.8f);

                var rec = DevFootageRecorder.EnsureInstance();
                string mp4Path = "";
                if (record)
                {
                    rec.ToggleContinuousRecording("BTS", desc);
                    yield return new WaitForSeconds(0.6f);
                }
                int made = 0;
                foreach (var step in ShowcasePlan)
                {
                    if (core != null)
                        core.SetTimeOfDay(10.5f);
                    string id = ChooseFreeInternal(market, step.preferred);
                    if (id == null) { sb.AppendLine($"skip {step.action}: no free resident"); continue; }
                    if (!market.TriggerActivity(id, step.action, null)) { sb.AppendLine($"fail trigger {step.action} id={id}"); continue; }
                    bool snapped = false;
                    float deadline = Time.time + 8f;
                    while (Time.time < deadline)
                    {
                        if (market.QaSnapActivityToWork(id)) { snapped = true; break; }
                        yield return null;
                    }
                    _showcaseStatus = $"step {step.action} id={id} snapped={snapped}";
                    if (!snapped) { sb.AppendLine($"fail snap {step.action} id={id}"); continue; }
                    yield return null;
                    yield return null;
                    FrameFor(id, step.action);
                    yield return null;
                    FrameFor(id, step.action);
                    yield return null;

                    if (stills)
                    {
                        string shotPath = record
                            ? rec.CaptureInstantScreenshot("06_BehindTheScenes", "BTS", $"Activity_{step.action}",
                                $"Live PlayMode verification still of expanded NPC activity '{step.action}' ({id}) at its worksite with visible tool prop.")
                            : Path.Combine(Path.GetTempPath(), $"echoverse_act_preview_{step.action}.png");
                        if (!record) ScreenCapture.CaptureScreenshot(shotPath);
                        sb.AppendLine($"still {step.action} id={id} -> {shotPath}");
                    }

                    float until = Time.time + dwell;
                    while (Time.time < until)
                    {
                        FrameFor(id, step.action);
                        yield return null;
                    }
                    bool hasTool = market.HasActiveTool(id);
                    sb.AppendLine($"step {step.action} id={id} hasTool={hasTool} outings={market.Outings}");
                    made++;
                    market.QaFinishActivityNow(id);
                    yield return new WaitForSeconds(0.15f);
                    yield return null;
                }

                if (record)
                {
                    mp4Path = rec.ToggleContinuousRecording("BTS", desc);
                    sb.AppendLine($"recording stopped path={mp4Path} audio={rec.LastAudioStatus} pending={rec.HasPendingEncodes}");
                    bool done = rec.WaitForPendingEncodes(240000);
                    sb.AppendLine($"encodeDone={done} pending={rec.HasPendingEncodes}");
                }
                sb.AppendLine($"showcase complete made={made}/{ShowcasePlan.Length}");
                try
                {
                    File.WriteAllText(Path.Combine(Path.GetTempPath(), $"echoverse_showcase_{desc}.log"), sb.ToString());
                }
                catch (Exception) { }
                Debug.Log("[ActivityProbe] Showcase\n" + sb);
                _showcaseStatus = "done\n" + sb;
            }
            finally
            {
                if (core != null) core.AutoProgressTimeOfDay = prevAutoTime;
                if (aiWasEnabled && ai != null) ai.enabled = true;
                if (!record) { SetOverlays(true); SetWorldUI(true); }
            }
        }
    }
}
