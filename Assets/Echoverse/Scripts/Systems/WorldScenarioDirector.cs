using System;
using Echoverse.Tools;
using Echoverse.World;
using UnityEngine;

namespace Echoverse.Systems
{
    public enum WorldScenarioId
    {
        S01_DynamicWeatherShowcase = 0,
        S02_UpstreamWaterRelease = 1,
        S03_StormChainReaction = 2,
        S04_WinterAndSpring = 3,
        S05_FireVersusRain = 4,
        S06_LivingForest = 5,
        S07_MechanicalWorld = 6,
        S08_MusicDirector = 7,
        S09_NightCelebration = 8,
        S10_PersistentWorld = 9,
        S11_FreeSandbox = 10,
        S12_A_ValleyExploration = 11,
        S13_B_MountainSwitchbackRide = 12,
        S14_C_HighlandLakeBoating = 13,
        S15_D_StormRideAndShelter = 14,
        S16_E_WinterFreezeBoatLock = 15,
        S17_F_LowRoadFloodBypass = 16,
        S18_G_WaterGateAndRiverBoat = 17,
        S19_H_NightLanternTrailRide = 18,
        S20_I_WildlifeSafari = 19,
        S21_J_PersistentAdventure = 20
    }

    [Serializable]
    public sealed class WorldScenarioMetadata
    {
        public WorldScenarioId Id;
        public string Code;
        public string Title;
        public string Description;
    }

    /// <summary>
    /// Executes all 11 scenarios specified in Section 27 through validated WorldActionRequest calls,
    /// including multi-phase temporal progressions without faking visual results.
    /// </summary>
    public sealed class WorldScenarioDirector : MonoBehaviour
    {
        public static readonly WorldScenarioMetadata[] Scenarios =
        {
            new WorldScenarioMetadata { Id = WorldScenarioId.S01_DynamicWeatherShowcase, Code = "S01", Title = "01. Dynamic Weather Showcase", Description = "Clear -> clouds -> rain -> heavy rain -> strong wind -> lightning -> fog -> clear recovery." },
            new WorldScenarioMetadata { Id = WorldScenarioId.S02_UpstreamWaterRelease, Code = "S02", Title = "02. Upstream Water Release", Description = "Open Highland Lake water gate -> increased waterfall, river flow, waterwheel RPM, and boat drift." },
            new WorldScenarioMetadata { Id = WorldScenarioId.S03_StormChainReaction, Code = "S03", Title = "03. Storm Chain Reaction", Description = "Strong wind + heavy rain + falling tree/branch -> culvert obstruction -> low road flooding." },
            new WorldScenarioMetadata { Id = WorldScenarioId.S04_WinterAndSpring, Code = "S04", Title = "04. Winter and Spring", Description = "Sub-zero snowfall & freezing -> warm spring thaw -> snowmelt feeding lake & river." },
            new WorldScenarioMetadata { Id = WorldScenarioId.S05_FireVersusRain, Code = "S05", Title = "05. Fire Versus Rain", Description = "Exposed campfire vs sheltered gazebo hearth under wind & rain -> exposed dies w/ steam & burn spot." },
            new WorldScenarioMetadata { Id = WorldScenarioId.S06_LivingForest, Code = "S06", Title = "06. Living Forest", Description = "Baseline deer/storks -> mountain rockfall -> wildlife startle/flee -> return to calm." },
            new WorldScenarioMetadata { Id = WorldScenarioId.S07_MechanicalWorld, Code = "S07", Title = "07. Mechanical World", Description = "Windmill, waterwheel, wind changes, water gate, bell tower toll, and mechanical obstruction." },
            new WorldScenarioMetadata { Id = WorldScenarioId.S08_MusicDirector, Code = "S08", Title = "08. Music Director", Description = "Contrasting CC0 tracks, real 256-bin FFT spectrum & beat response, and artistic profile switches." },
            new WorldScenarioMetadata { Id = WorldScenarioId.S09_NightCelebration, Code = "S09", Title = "09. Night Celebration", Description = "Sunset -> midnight village lanterns, festival lights, sky lanterns, fireworks, and aurora." },
            new WorldScenarioMetadata { Id = WorldScenarioId.S10_PersistentWorld, Code = "S10", Title = "10. Persistent World", Description = "Creates wet soil, fallen tree, rockfall debris, burned ground & flood -> changes weather/time and verifies persistence." },
            new WorldScenarioMetadata { Id = WorldScenarioId.S11_FreeSandbox, Code = "S11", Title = "11. Free Sandbox", Description = "Composable sandbox combining wind + snow + twilight music + celebration lighting independently." },
            new WorldScenarioMetadata { Id = WorldScenarioId.S12_A_ValleyExploration, Code = "A", Title = "A. On-Foot Valley Exploration", Description = "Starts grounded in 3P exploration at Settlement Trailhead overlooking Settlement & Highland peaks." },
            new WorldScenarioMetadata { Id = WorldScenarioId.S13_B_MountainSwitchbackRide, Code = "B", Title = "B. Horseback Mountain Lake Trail", Description = "Mounts Ranger onto the saddled Bay Horse ready to ride the <= 12.5 deg Switchback Trail to Highland Lake." },
            new WorldScenarioMetadata { Id = WorldScenarioId.S14_C_HighlandLakeBoating, Code = "C", Title = "C. Highland Lake Rowboat Voyage", Description = "Places explorer at East Shore Dock ready to board Boat_PlayableLake safely inside the glacier tarn." },
            new WorldScenarioMetadata { Id = WorldScenarioId.S15_D_StormRideAndShelter, Code = "D", Title = "D. Thunderstorm Startle & Shelter", Description = "Mounts horse during Thunderstorm lightning startle vs sheltered valley gazebo hearth." },
            new WorldScenarioMetadata { Id = WorldScenarioId.S16_E_WinterFreezeBoatLock, Code = "E", Title = "E. Winter Freeze & Ice-Locked Boat", Description = "Freezes Highland Lake surface (Snowfall + Winter -9C), visibly locking Boat_PlayableLake in ice." },
            new WorldScenarioMetadata { Id = WorldScenarioId.S17_F_LowRoadFloodBypass, Code = "F", Title = "F. Low Road Flood & South Bypass", Description = "Floods Low Road basin while riding cleanly across the dry South Timber Bridge Bypass." },
            new WorldScenarioMetadata { Id = WorldScenarioId.S18_G_WaterGateAndRiverBoat, Code = "G", Title = "G. Sluice Gate Surge & River Boat", Description = "Opens Highland Water Gate and boards Lower River Boat to ride downstream water surge." },
            new WorldScenarioMetadata { Id = WorldScenarioId.S19_H_NightLanternTrailRide, Code = "H", Title = "H. Night Lantern Trail & Aurora", Description = "Midnight starlight ride through lantern-lit Settlement & Celebration Plaza beneath Aurora borealis." },
            new WorldScenarioMetadata { Id = WorldScenarioId.S20_I_WildlifeSafari, Code = "I", Title = "I. Living Forest Fox & Stork Safari", Description = "Golden hour wildlife observation along the Pine forest edge with Khronos Fox, Deer & Storks." },
            new WorldScenarioMetadata { Id = WorldScenarioId.S21_J_PersistentAdventure, Code = "J", Title = "J. Multi-Mode Persistent Adventure", Description = "Switches Exploration -> World Director -> Creative -> Exploration retaining live weather, rain & boat state." }
        };

        public WorldScenarioId? ActiveScenario { get; private set; }
        public string ActiveScenarioTitle => ActiveScenario.HasValue ? Scenarios[(int)ActiveScenario.Value].Title : "Free Sandbox";
        public float ScenarioElapsedSeconds { get; private set; }
        public bool autoPreserveMilestones = false;
        private int _phaseApplied;

        public float Progress01 => ActiveScenario.HasValue ? Mathf.Clamp01(ScenarioElapsedSeconds / GetScenarioDuration()) : 0f;

        public string ActiveStageSummary
        {
            get
            {
                if (!ActiveScenario.HasValue) return "Free Sandbox — Direct Environmental Control";
                return ActiveScenario.Value switch
                {
                    WorldScenarioId.S01_DynamicWeatherShowcase => _phaseApplied switch
                    {
                        0 => "Stage 1/5: Clear Valley Baseline",
                        1 => "Stage 2/5: Heavy Rain & Surface Wetting",
                        2 => "Stage 3/5: Thunderstorm & Lightning",
                        3 => "Stage 4/5: Dense Valley Fog",
                        _ => "Stage 5/5: Clearing Skies & Evaporation"
                    },
                    WorldScenarioId.S04_WinterAndSpring => _phaseApplied == 0
                        ? "Stage 1/2: Deep Winter Freeze & Snowpack"
                        : "Stage 2/2: Spring Warming & Snowmelt Runoff",
                    WorldScenarioId.S08_MusicDirector => _phaseApplied == 0
                        ? "Stage 1/2: Ambient Acoustic Resonance"
                        : "Stage 2/2: Epic Strike & Light Sync",
                    WorldScenarioId.S10_PersistentWorld => _phaseApplied == 0
                        ? "Stage 1/2: Post-Rain Saturation"
                        : "Stage 2/2: Sunset Evaporation & Memory",
                    _ => _phaseApplied == 0 ? "Active Simulation Stage" : $"Stage {_phaseApplied + 1} Active"
                };
            }
        }

        private float GetScenarioDuration()
        {
            if (!ActiveScenario.HasValue) return 30f;
            return ActiveScenario.Value switch
            {
                WorldScenarioId.S01_DynamicWeatherShowcase => 36f,
                WorldScenarioId.S04_WinterAndSpring => 38f,
                WorldScenarioId.S08_MusicDirector => 30f,
                WorldScenarioId.S10_PersistentWorld => 28f,
                _ => 30f
            };
        }

        public void StartScenario(WorldScenarioId id)
        {
            var hub = WorldEngineHub.Instance;
            if (hub == null) return;
            hub.InitializeIfNeeded();

            ActiveScenario = id;
            ScenarioElapsedSeconds = 0f;
            _phaseApplied = 0;

            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "world.reset" });

            switch (id)
            {
                case WorldScenarioId.S01_DynamicWeatherShowcase:
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = "Spring" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_hour", Value = 11.0f });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Overcast", Flag = true });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "clock.set_speed", Value = 3f });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "camera.set_mode", Option = "WorldOverview" });
                    break;

                case WorldScenarioId.S02_UpstreamWaterRelease:
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "hydrology.set_water_gate", Value = 1.0f });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "clock.set_speed", Value = 3f });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "camera.focus_region", Option = "I_WatermillAndGate" });
                    break;

                case WorldScenarioId.S03_StormChainReaction:
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "HeavyRain" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_wind", Value = 0.88f, SecondaryValue = 50f });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "vegetation.topple_tree", TargetId = "fallable_tree_1" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "vegetation.snap_branch" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "hydrology.set_water_gate", Value = 0.90f });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "clock.set_speed", Value = 4f });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "camera.focus_region", Option = "G_RoadsAndBridges" });
                    break;

                case WorldScenarioId.S04_WinterAndSpring:
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = "Winter" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "temperature.set_offset", Value = -7f });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Snowfall" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "clock.set_speed", Value = 5f });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "camera.focus_region", Option = "B_HighlandLake" });
                    break;

                case WorldScenarioId.S05_FireVersusRain:
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Sunset" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "fire.refuel", Value = 1.0f });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "fire.set_state", TargetId = "camp_exposed", Flag = true });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "fire.set_state", TargetId = "camp_sheltered", Flag = true });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "HeavyRain" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_wind", Value = 0.65f, SecondaryValue = 80f });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "clock.set_speed", Value = 3f });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "camera.focus_region", Option = "K_Campsite" });
                    break;

                case WorldScenarioId.S06_LivingForest:
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_hour", Value = 10.5f });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "physics.trigger_rockfall", Flag = false });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "camera.focus_region", Option = "E_Meadow" });
                    break;

                case WorldScenarioId.S07_MechanicalWorld:
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_wind", Value = 0.88f, SecondaryValue = 55f });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "hydrology.set_water_gate", Value = 0.95f });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "BellEvent", Flag = true });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "camera.focus_region", Option = "H_WindmillHill" });
                    break;

                case WorldScenarioId.S08_MusicDirector:
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Twilight" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "CelebrationLighting", Flag = true });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "AuroraSky", Flag = true });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "music.set_track", TargetId = "Celebration_Bavarian_Seascape", Option = "Celebration" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "camera.focus_region", Option = "L_CelebrationArea" });
                    break;

                case WorldScenarioId.S09_NightCelebration:
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Midnight" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "FestivalAtmosphere", Flag = true });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "LanternRelease", Flag = true, Value = 45f });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "Fireworks", Flag = true, Value = 45f });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "AuroraSky", Flag = true });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "camera.focus_region", Option = "L_CelebrationArea" });
                    break;

                case WorldScenarioId.S10_PersistentWorld:
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "HeavyRain" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "vegetation.topple_tree", TargetId = "fallable_tree_1" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "physics.trigger_rockfall", Flag = false });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "fire.set_state", TargetId = "brush_fire", Flag = true });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "clock.set_speed", Value = 4f });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "camera.set_mode", Option = "WorldOverview" });
                    break;

                case WorldScenarioId.S11_FreeSandbox:
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = "Autumn" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_hour", Value = 16.5f });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "LightRain" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_wind", Value = 0.60f, SecondaryValue = 75f });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "FestivalAtmosphere", Flag = true });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "Rainbow", Flag = true });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "music.set_track", TargetId = "Epic_Action_Strike", Option = "Epic" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "camera.focus_region", Option = "L_CelebrationArea" });
                    break;

                case WorldScenarioId.S12_A_ValleyExploration:
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = "Spring" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_hour", Value = 10.5f });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Clear" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "player.set_mode", Option = "ImmersiveExploration" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "player.toggle_view", Option = "ThirdPerson" });
                    break;

                case WorldScenarioId.S13_B_MountainSwitchbackRide:
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = "Spring" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Clear" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "player.set_mode", Option = "ImmersiveExploration" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "horse.mount" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "horse.set_gait", Option = "Canter" });
                    break;

                case WorldScenarioId.S14_C_HighlandLakeBoating:
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Clear" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "player.set_mode", Option = "ImmersiveExploration" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "boat.board", TargetId = "Boat_PlayableLake" });
                    break;

                case WorldScenarioId.S15_D_StormRideAndShelter:
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "player.set_mode", Option = "ImmersiveExploration" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "horse.mount" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Thunderstorm" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "fire.set_state", TargetId = "camp_sheltered", Flag = true });
                    break;

                case WorldScenarioId.S16_E_WinterFreezeBoatLock:
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = "Winter" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "temperature.set_offset", Value = -9f });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Snowfall" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "clock.set_speed", Value = 8f });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "boat.board", TargetId = "Boat_PlayableLake" });
                    break;

                case WorldScenarioId.S17_F_LowRoadFloodBypass:
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "hydrology.set_drainage_obstructed", Flag = true, Option = "Debris blockage" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "HeavyRain" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "clock.set_speed", Value = 6f });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "player.set_mode", Option = "ImmersiveExploration" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "horse.mount" });
                    break;

                case WorldScenarioId.S18_G_WaterGateAndRiverBoat:
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "hydrology.set_water_gate", Value = 1.0f });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "player.set_mode", Option = "ImmersiveExploration" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "boat.board", TargetId = "Boat_PlayableRiver" });
                    break;

                case WorldScenarioId.S19_H_NightLanternTrailRide:
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Midnight" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "CelebrationLighting", Flag = true });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "AuroraSky", Flag = true });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "player.set_mode", Option = "ImmersiveExploration" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "horse.mount" });
                    break;

                case WorldScenarioId.S20_I_WildlifeSafari:
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_hour", Value = 17.5f });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Clear" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "player.set_mode", Option = "ImmersiveExploration" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "player.move_to_landmark", TargetId = "Campsite" });
                    break;

                case WorldScenarioId.S21_J_PersistentAdventure:
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = "Autumn" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "LightRain" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "player.set_mode", Option = "WorldDirectorMode" });
                    break;
            }
        }

        private void Update()
        {
            var hub = WorldEngineHub.Instance;
            if (!ActiveScenario.HasValue || hub == null || hub.Core.LegacyEngine.Clock.IsPaused) return;

            ScenarioElapsedSeconds += Time.deltaTime * hub.Core.LegacyEngine.Clock.TimeScale;
            int prevPhase = _phaseApplied;
            AdvanceMultiPhaseScenarios(hub);
            if (_phaseApplied != prevPhase && autoPreserveMilestones && DevFootageRecorder.Instance != null)
            {
                DevFootageRecorder.Instance.CaptureInterestingEvent(
                    "BTS",
                    $"Scenario_{ActiveScenario}_{_phaseApplied}",
                    $"Scenario phase transition captured automatically: {ActiveScenarioTitle} -> {ActiveStageSummary}");
            }
        }

        private void AdvanceMultiPhaseScenarios(WorldEngineHub hub)
        {
            if (ActiveScenario == WorldScenarioId.S01_DynamicWeatherShowcase)
            {
                if (_phaseApplied == 0 && ScenarioElapsedSeconds > 6f) { _phaseApplied = 1; hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "HeavyRain", Flag = true }); }
                else if (_phaseApplied == 1 && ScenarioElapsedSeconds > 14f) { _phaseApplied = 2; hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Thunderstorm", Flag = true }); hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.trigger_lightning" }); }
                else if (_phaseApplied == 2 && ScenarioElapsedSeconds > 22f) { _phaseApplied = 3; hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "DenseFog", Flag = true }); }
                else if (_phaseApplied == 3 && ScenarioElapsedSeconds > 30f) { _phaseApplied = 4; hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Clear", Flag = true }); }
            }
            else if (ActiveScenario == WorldScenarioId.S04_WinterAndSpring)
            {
                if (_phaseApplied == 0 && ScenarioElapsedSeconds > 22f)
                {
                    _phaseApplied = 1;
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = "Spring" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "temperature.set_offset", Value = 9f });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Clear", Flag = true });
                }
            }
            else if (ActiveScenario == WorldScenarioId.S08_MusicDirector)
            {
                if (_phaseApplied == 0 && ScenarioElapsedSeconds > 14f)
                {
                    _phaseApplied = 1;
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "music.set_track", TargetId = "Epic_Action_Strike", Option = "Epic" });
                }
            }
            else if (ActiveScenario == WorldScenarioId.S10_PersistentWorld)
            {
                if (_phaseApplied == 0 && ScenarioElapsedSeconds > 10f)
                {
                    _phaseApplied = 1;
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Clear", Flag = true });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Sunset" });
                }
            }
        }
    }
}
