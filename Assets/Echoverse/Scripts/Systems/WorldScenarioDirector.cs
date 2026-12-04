using System;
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
        S11_FreeSandbox = 10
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
            new WorldScenarioMetadata { Id = WorldScenarioId.S11_FreeSandbox, Code = "S11", Title = "11. Free Sandbox", Description = "Composable sandbox combining wind + snow + twilight music + celebration lighting independently." }
        };

        public WorldScenarioId? ActiveScenario { get; private set; }
        public string ActiveScenarioTitle => ActiveScenario.HasValue ? Scenarios[(int)ActiveScenario.Value].Title : "Free Sandbox";
        public float ScenarioElapsedSeconds { get; private set; }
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
            }
        }

        private void Update()
        {
            var hub = WorldEngineHub.Instance;
            if (!ActiveScenario.HasValue || hub == null || hub.Core.LegacyEngine.Clock.IsPaused) return;

            ScenarioElapsedSeconds += Time.deltaTime * hub.Core.LegacyEngine.Clock.TimeScale;
            AdvanceMultiPhaseScenarios(hub);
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
