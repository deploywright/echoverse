using System;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;
using Echoverse.World;
using Echoverse.Exploration;
using Echoverse.Systems;
using Echoverse.Tools;

namespace AgentInspect
{
    public static class ProWorldShotHelper
    {
        public static string PrepareCanonicalShot(int index)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                var t = asm.GetType("Echoverse.EditorTools.ImmersiveVisualQACapture")
                     ?? asm.GetType("Echoverse.Tools.ImmersiveVisualQACapture");
                if (t == null)
                {
                    foreach (var cand in asm.GetTypes())
                        if (cand.Name == "ImmersiveVisualQACapture") { t = cand; break; }
                }
                if (t != null)
                {
                    var m = t.GetMethod("PrepareImmersiveShot", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                    if (m != null) return (string)m.Invoke(null, new object[] { index });
                }
            }
            return "not found";
        }

        public static string PrepareCustomShot(string shotName)
        {
            var cam = Camera.main;
            var dir = UnityEngine.Object.FindFirstObjectByType<ValleyCameraDirector>();
            var hub = WorldEngineHub.Instance;
            var mgr = ExperienceModeManager.Instance;
            var player = UnityEngine.Object.FindFirstObjectByType<PlayerCharacterController>();
            var horse = UnityEngine.Object.FindFirstObjectByType<HorseController>();
            var mountSys = UnityEngine.Object.FindFirstObjectByType<HorseMountSystem>();

            if (mgr != null && mgr.IsMapOpen) mgr.ToggleWorldMap();
            if (mgr != null) mgr.SetMode(ExperienceMode.ImmersiveExploration);
            if (dir != null) dir.enabled = false;
            var ucam = UnityEngine.Object.FindFirstObjectByType<UnifiedCameraSystem>();
            if (ucam != null) ucam.enabled = false;

            if (shotName == "HikerFrontCloseUp")
            {
                if (player != null)
                {
                    if (player.IsBoating) UnityEngine.Object.FindAnyObjectByType<BoatController>()?.ExitBoat();
                    if (player.IsMounted) mountSys?.Dismount();
                    Vector3 p = player.transform.position;
                    cam.transform.position = p + player.transform.forward * 2.4f + Vector3.up * 1.25f + player.transform.right * 0.45f;
                    cam.transform.LookAt(p + Vector3.up * 1.05f);
                }
                return $"HikerFrontCloseUp cam={cam.transform.position:F2}";
            }
            if (shotName == "InnAndHorseCloseUp")
            {
                cam.transform.position = new Vector3(95.5f, 16.2f, -49.5f);
                cam.transform.LookAt(new Vector3(84.5f, 15.2f, -61.5f));
                return "InnAndHorseCloseUp";
            }
            if (shotName == "HorseCloseUp")
            {
                if (horse != null)
                {
                    Vector3 hp = horse.transform.position;
                    cam.transform.position = hp + horse.transform.right * 3.4f + Vector3.up * 1.45f + horse.transform.forward * 1.2f;
                    cam.transform.LookAt(hp + Vector3.up * 1.05f);
                }
                return "HorseCloseUp";
            }
            if (shotName == "BoatRowing3P")
            {
                BoatController lakeBoat = null;
                foreach (var b in UnityEngine.Object.FindObjectsByType<BoatController>(FindObjectsSortMode.None))
                    if (b.isHighlandLakeBoat) lakeBoat = b;
                if (lakeBoat != null && player != null)
                {
                    if (player.IsMounted) mountSys?.Dismount();
                    Vector3 dockPos = new Vector3(WorldTopology.HighlandLakeDockEntryXZ.x, WorldTopology.SampleHeight(WorldTopology.HighlandLakeDockEntryXZ.x, WorldTopology.HighlandLakeDockEntryXZ.y) + 0.1f, WorldTopology.HighlandLakeDockEntryXZ.y);
                    var cc = player.GetComponent<CharacterController>();
                    if (cc != null) cc.enabled = false;
                    player.transform.position = dockPos;
                    if (cc != null) cc.enabled = true;
                    lakeBoat.Board(player);
                    lakeBoat.SetAutoControl(1f, 0.0f);
                    cam.transform.position = lakeBoat.transform.position + new Vector3(-4.5f, 2.3f, 4.2f);
                    cam.transform.LookAt(lakeBoat.transform.position + Vector3.up * 0.65f);
                }
                return $"BoatRowing3P cam={cam.transform.position:F2}";
            }
            if (shotName == "FrameBoatRowing3P")
            {
                BoatController lakeBoat = null;
                foreach (var b in UnityEngine.Object.FindObjectsByType<BoatController>(FindObjectsSortMode.None))
                    if (b.isHighlandLakeBoat) lakeBoat = b;
                if (lakeBoat != null)
                {
                    cam.transform.position = lakeBoat.transform.position + new Vector3(-4.2f, 2.0f, 3.5f);
                    cam.transform.LookAt(lakeBoat.transform.position + Vector3.up * 0.7f);
                }
                return "FrameBoatRowing3P";
            }
            if (shotName == "WaterfallGorgeWide")
            {
                cam.transform.position = new Vector3(-28f, 34f, 34f);
                cam.transform.LookAt(new Vector3(0f, 23f, 76f));
                return "WaterfallGorgeWide";
            }
            if (shotName == "ForestAndProFirCloseUp")
            {
                cam.transform.position = new Vector3(-62f, 26f, -18f);
                cam.transform.LookAt(new Vector3(-92f, 22f, 12f));
                return "ForestAndProFirCloseUp";
            }
            if (shotName == "NightCelebrationLit")
            {
                if (player != null)
                {
                    if (player.IsBoating) UnityEngine.Object.FindAnyObjectByType<BoatController>()?.ExitBoat();
                    if (player.IsMounted) mountSys?.Dismount();
                }
                hub?.ExecuteAction(new WorldActionRequest { CapabilityId = "scenario.start", Option = "S14_NightCelebration" });
                hub?.ExecuteAction(new WorldActionRequest { CapabilityId = "clock.set_hour", Value = 23.25f });
                var gz = GameObject.Find("Building_Gazebo");
                if (dir != null) dir.enabled = false;
                if (ucam != null) ucam.enabled = false;
                if (gz != null)
                {
                    Vector3 gp = gz.transform.position;
                    if (player != null)
                    {
                        var cc = player.GetComponent<CharacterController>();
                        if (cc != null) cc.enabled = false;
                        player.transform.position = gp + new Vector3(0f, 0.2f, -3.5f);
                        player.transform.LookAt(gp + Vector3.up * 1.4f);
                        if (cc != null) cc.enabled = true;
                    }
                    cam.transform.position = gp + new Vector3(-7.8f, 3.4f, -9.8f);
                    cam.transform.LookAt(gp + Vector3.up * 2.1f);
                }
                return "NightCelebrationLit";
            }
            return "unknown";
        }

        public static string ProbeHorseQuick()
        {
            var horse = UnityEngine.Object.FindFirstObjectByType<HorseController>();
            if (horse == null) return "no horse";
            return $"pos={horse.transform.position:F2} spd={horse.CurrentSpeedMetersPerSec:F2} alignF={horse.alignFrontHooves} alignH={horse.alignHindHooves}";
        }
    }
}
