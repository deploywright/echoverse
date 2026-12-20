using System;
using System.Collections.Generic;
using Echoverse.Core;
using UnityEngine;

namespace Echoverse.World
{
    /// <summary>
    /// Central scene coordinator for the 16-system Echoverse World Engine.
    /// Owns WorldSimulationCore and WorldCapabilityRegistry, steps fixed simulation updates,
    /// tracks selected objects & regions, and dispatches physical/visual subsystem triggers cleanly.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class WorldEngineHub : MonoBehaviour
    {
        public static WorldEngineHub Instance { get; private set; }

        public WorldSimulationCore Core { get; private set; }
        public WorldCapabilityRegistry Registry { get; private set; }
        public WorldActionResult LastActionResult { get; private set; }

        // Subsystem delegates wired cleanly by each runtime controller
        public event Action<bool> OnRockfallRequested;
        public event Action<string> OnTreeFallRequested;
        public event Action<string> OnBranchBreakRequested;
        public event Action OnClearDebrisRequested;
        public event Action<WorldRegionId> OnCameraFocusRegionRequested;
        public event Action<CameraModeType> OnCameraModeRequested;
        public event Action<string, string> OnCameraEventCueRequested; // (eventName, worldTag)
        public event Action<string> OnMusicPlayRequested;
        public Func<string, bool> TrackValidator { get; set; }
        public event Action OnMusicPauseRequested;
        public event Action OnMusicStopRequested;
        public event Action<float> OnMusicSeekRequested;
        public event Action<SpecialEventType, bool> OnSpecialEventTriggered;
        public event Action<string> OnObjectSelected;
        public event Action<string> OnWildlifeTriggerRequested;
        public event Action<bool> OnResetVisualsRequested;
        public event Action<float> OnImpactShakeRequested;
        public event Action<QualityPresetType> OnQualityPresetChanged;

        public void TriggerImpactShake(float intensity) => OnImpactShakeRequested?.Invoke(intensity);
        public void SeekMusic(float normalized01) => OnMusicSeekRequested?.Invoke(Mathf.Clamp01(normalized01));
        public void SetQualityPreset(QualityPresetType preset)
        {
            InitializeIfNeeded();
            Core.QualityPreset = preset;
            OnQualityPresetChanged?.Invoke(preset);
        }

        private float _stepAccum;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            if (gameObject.scene.name == "Echoverse_ProfessionalWorld")
            {
                var valley = Resources.Load<LivingValley>("LivingValley");
                if (valley) Instantiate(valley, Vector3.zero, Quaternion.identity, transform);
            }
            InitializeIfNeeded();
        }

        public void InitializeIfNeeded(EnvironmentSimulationEngine existingLegacy = null)
        {
            if (Core != null) return;
            Core = new WorldSimulationCore(existingLegacy);
            Registry = new WorldCapabilityRegistry();
            RegisterAllCapabilities();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (Core == null || Core.LegacyEngine.Clock.IsPaused) return;

            float dt = Mathf.Min(0.1f, Time.deltaTime);
            int steps = Core.LegacyEngine.Clock.AccumulateFixedSteps(dt);
            float fixedStep = Mathf.Max(0.02f, Core.LegacyEngine.Clock.FixedSimStepSeconds);
            for (int i = 0; i < steps && i < 20; i++)
            {
                Core.Step(fixedStep);
            }
        }

        public WorldActionResult ExecuteAction(WorldActionRequest request)
        {
            InitializeIfNeeded();
            LastActionResult = Registry.Execute(request);
            return LastActionResult;
        }

        public void SelectObject(string objectId)
        {
            InitializeIfNeeded();
            Core.SelectedObjectId = objectId ?? string.Empty;
            OnObjectSelected?.Invoke(Core.SelectedObjectId);
        }

        public void SelectRegion(WorldRegionId region)
        {
            InitializeIfNeeded();
            Core.FocusedRegion = region;
            OnCameraFocusRegionRequested?.Invoke(region);
        }

        public void RequestEventCinematography(string eventTitle, string targetTag)
        {
            OnCameraEventCueRequested?.Invoke(eventTitle, targetTag);
        }

        // ==================== CAPABILITY REGISTRATION (ALL 16 SYSTEMS) ====================

        private void RegisterAllCapabilities()
        {
            // 1. Weather
            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "weather.set_preset",
                DisplayName = "Set Weather Preset",
                SystemCategory = "Weather",
                Description = "Applies a complete atmospheric weather preset (Clear, Overcast, LightRain, HeavyRain, Thunderstorm, Snowfall, Hailstorm, DenseFog, Windy). Set Flag=true for smooth gradual transition.",
                Parameters = new[] { EnumParam("Option", Enum.GetNames(typeof(WeatherPreset))), BoolParam("Flag", "false") }
            }, req =>
            {
                if (!Enum.TryParse<WeatherPreset>(req.Option, true, out var preset))
                    return WorldCapabilityRegistry.Reject("INVALID_PRESET", $"Unknown weather preset '{req.Option}'.");
                Core.ApplyWeatherPreset(preset, gradual: req.Flag);
                if (preset == WeatherPreset.Thunderstorm)
                    RequestEventCinematography("Thunderstorm Strike", "RegionA");
                return WorldCapabilityRegistry.Ok($"Weather set to {preset}.", Core.CausalTimeline[^1].CausalExplanation, "Weather", "Terrain", "Hydrology", "Wildlife");
            });

            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "weather.set_rain",
                DisplayName = "Set Rain Intensity",
                SystemCategory = "Weather",
                Description = "Sets rain intensity (0..1).",
                Parameters = new[] { FloatParam("Value", 0f, 1f, "0.0") }
            }, req =>
            {
                Core.SetWeatherChannels(req.Value, Core.SnowIntensity, Core.HailIntensity, Core.WindStrength, Core.WindDirectionDeg, Core.FogDensity, Mathf.Max(Core.CloudCoverage, req.Value * 0.85f));
                return WorldCapabilityRegistry.Ok($"Rain intensity set to {req.Value:P0}.", $"Precipitation adjusted to {req.Value:P0}.", "Weather", "Hydrology", "Terrain", "Fire");
            });

            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "weather.set_snow",
                DisplayName = "Set Snow Intensity",
                SystemCategory = "Weather",
                Description = "Sets snowfall intensity (0..1).",
                Parameters = new[] { FloatParam("Value", 0f, 1f, "0.0") }
            }, req =>
            {
                Core.SetWeatherChannels(Core.RainIntensity, req.Value, Core.HailIntensity, Core.WindStrength, Core.WindDirectionDeg, Core.FogDensity, Mathf.Max(Core.CloudCoverage, req.Value * 0.8f));
                return WorldCapabilityRegistry.Ok($"Snowfall intensity set to {req.Value:P0}.", $"Snowfall intensity adjusted to {req.Value:P0}.", "Weather", "Terrain", "Vegetation");
            });

            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "weather.set_hail",
                DisplayName = "Set Hail Intensity",
                SystemCategory = "Weather",
                Description = "Sets hailstorm intensity (0..1).",
                Parameters = new[] { FloatParam("Value", 0f, 1f, "0.0") }
            }, req =>
            {
                Core.SetWeatherChannels(Core.RainIntensity, Core.SnowIntensity, req.Value, Core.WindStrength, Core.WindDirectionDeg, Core.FogDensity, Mathf.Max(Core.CloudCoverage, req.Value * 0.9f));
                return WorldCapabilityRegistry.Ok($"Hail intensity set to {req.Value:P0}.", $"Hail intensity adjusted to {req.Value:P0}.", "Weather", "Water", "Wildlife");
            });

            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "weather.set_wind",
                DisplayName = "Set Wind Strength & Direction",
                SystemCategory = "Weather",
                Description = "Sets wind strength (0..1) and optional direction degrees (0..360).",
                Parameters = new[] { FloatParam("Value", 0f, 1f, "0.22"), FloatParam("SecondaryValue", 0f, 360f, "35") }
            }, req =>
            {
                float dir = req.SecondaryValue > 0.01f ? req.SecondaryValue : Core.WindDirectionDeg;
                Core.SetWeatherChannels(Core.RainIntensity, Core.SnowIntensity, Core.HailIntensity, req.Value, dir, Core.FogDensity, Core.CloudCoverage);
                return WorldCapabilityRegistry.Ok($"Wind set to {req.Value:P0} @ {dir:0} deg.", $"Wind speed/direction drives windmill, vegetation, smoke, flags, and shutters.", "Weather", "Mechanical", "Vegetation", "Structures", "Fire");
            });

            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "weather.set_fog",
                DisplayName = "Set Fog Density",
                SystemCategory = "Weather",
                Description = "Sets valley fog & mist density (0..1).",
                Parameters = new[] { FloatParam("Value", 0f, 1f, "0.08") }
            }, req =>
            {
                Core.SetWeatherChannels(Core.RainIntensity, Core.SnowIntensity, Core.HailIntensity, Core.WindStrength, Core.WindDirectionDeg, req.Value, Core.CloudCoverage);
                return WorldCapabilityRegistry.Ok($"Fog density set to {req.Value:P0}.", $"Atmospheric fog adjusted to {req.Value:P0}.", "Weather", "Atmosphere", "Structures");
            });

            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "weather.trigger_lightning",
                DisplayName = "Trigger Lightning & Thunder",
                SystemCategory = "Weather",
                Description = "Fires an immediate lightning flash, thunder audio, and wildlife startle."
            }, req =>
            {
                Core.TriggerLightning();
                OnWildlifeTriggerRequested?.Invoke("startle");
                RequestEventCinematography("Lightning Flash", "RegionA");
                return WorldCapabilityRegistry.Ok("Lightning triggered.", Core.CausalTimeline[^1].CausalExplanation, "Weather", "Atmosphere", "Wildlife");
            });

            // 2. Day & Night + Time Scale
            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "time.set_hour",
                DisplayName = "Set Time Of Day",
                SystemCategory = "DayNight",
                Description = "Sets sun/moon time of day in hours (0..24).",
                Parameters = new[] { FloatParam("Value", 0f, 24f, "10.5") }
            }, req =>
            {
                Core.SetTimeOfDay(req.Value);
                return WorldCapabilityRegistry.Ok($"Time set to {req.Value:0.0}h.", $"Sun/moon arc updated to {req.Value:0.0}h.", "DayNight", "Structures", "Wildlife");
            });

            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "time.set_preset",
                DisplayName = "Set Time Of Day Preset",
                SystemCategory = "DayNight",
                Description = "Jumps to Dawn, Sunrise, Midday, Evening, Sunset, Twilight, or Midnight.",
                Parameters = new[] { EnumParam("Option", Enum.GetNames(typeof(TimeOfDayPreset))) }
            }, req =>
            {
                if (!Enum.TryParse<TimeOfDayPreset>(req.Option, true, out var preset))
                    return WorldCapabilityRegistry.Reject("INVALID_TIME_PRESET", $"Unknown time preset '{req.Option}'.");
                Core.SetTimeOfDayPreset(preset);
                return WorldCapabilityRegistry.Ok($"Time preset set to {preset}.", Core.CausalTimeline[^1].CausalExplanation, "DayNight", "Structures", "Wildlife");
            });

            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "clock.set_speed",
                DisplayName = "Set Simulation Speed",
                SystemCategory = "Core",
                Description = "Sets simulation clock speed multiplier (0.25x..15x). Does not alter music playback pitch/rate.",
                Parameters = new[] { FloatParam("Value", 0.25f, 15f, "1") }
            }, req =>
            {
                float s = Mathf.Clamp(req.Value, 0.25f, 15f);
                Core.LegacyEngine.Clock.SetTimeScale(s);
                return WorldCapabilityRegistry.Ok($"Simulation speed set to {s:0.##}x.", $"World simulation clock speed set to {s:0.##}x.", "Core");
            });

            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "clock.set_paused",
                DisplayName = "Pause / Resume Simulation",
                SystemCategory = "Core",
                Parameters = new[] { BoolParam("Flag", "false") }
            }, req =>
            {
                if (req.Flag) Core.LegacyEngine.Clock.Pause(); else Core.LegacyEngine.Clock.Resume();
                return WorldCapabilityRegistry.Ok(req.Flag ? "Simulation paused." : "Simulation resumed.", req.Flag ? "World simulation paused." : "World simulation resumed.", "Core");
            });

            // 3. Temperature & Seasons
            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "season.set",
                DisplayName = "Set Season",
                SystemCategory = "TemperatureAndSeason",
                Description = "Changes active season (Spring, Summer, Autumn, Winter), adjusting temperature, foliage, snow, and freezing.",
                Parameters = new[] { EnumParam("Option", Enum.GetNames(typeof(SeasonType))) }
            }, req =>
            {
                if (!Enum.TryParse<SeasonType>(req.Option, true, out var s))
                    return WorldCapabilityRegistry.Reject("INVALID_SEASON", $"Unknown season '{req.Option}'.");
                Core.SetSeason(s);
                return WorldCapabilityRegistry.Ok($"Season changed to {s}.", Core.CausalTimeline[^1].CausalExplanation, "Season", "Temperature", "Vegetation", "Terrain");
            });

            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "temperature.set_offset",
                DisplayName = "Adjust Temperature Offset",
                SystemCategory = "TemperatureAndSeason",
                Description = "Applies temperature offset (-25..+25 C) to test freezing, melting, and evaporation rates.",
                Parameters = new[] { FloatParam("Value", -25f, 25f, "0") }
            }, req =>
            {
                Core.SetTemperatureOffset(req.Value);
                return WorldCapabilityRegistry.Ok($"Temp offset {req.Value:+0.0;-0.0;0} C (Ambient {Core.AmbientTempC:0.0} C).", $"Ambient valley temperature is now {Core.AmbientTempC:0.0} C.", "Temperature", "Hydrology", "Terrain");
            });

            // 4. Hydrology & Mechanical Control
            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "hydrology.set_water_gate",
                DisplayName = "Control Highland Water Gate",
                SystemCategory = "Hydrology",
                Description = "Opens/closes the Region I water gate (0=closed, 1=open), controlling waterfall & river discharge.",
                Parameters = new[] { FloatParam("Value", 0f, 1f, "0.55") }
            }, req =>
            {
                Core.SetWaterGateOpening(req.Value);
                return WorldCapabilityRegistry.Ok($"Water gate opening {Core.WaterGateOpening:P0}.", Core.CausalTimeline[^1].CausalExplanation, "Hydrology", "Mechanical");
            });

            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "hydrology.set_drainage_obstructed",
                DisplayName = "Obstruct / Clear Drainage",
                SystemCategory = "Hydrology",
                Parameters = new[] { BoolParam("Flag", "false") }
            }, req =>
            {
                if (!req.Flag)
                {
                    Core.SetDrainageObstruction(false, string.Empty);
                    OnClearDebrisRequested?.Invoke();
                }
                else
                {
                    Core.SetDrainageObstruction(true, string.IsNullOrEmpty(req.Option) ? "Culvert blockage" : req.Option);
                }
                return WorldCapabilityRegistry.Ok(req.Flag ? "Drainage obstructed." : "Drainage & debris cleared.", Core.CausalTimeline[^1].CausalExplanation, "Hydrology", "Terrain");
            });

            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "mechanical.set_obstruction",
                DisplayName = "Set Mechanical Obstruction",
                SystemCategory = "Mechanical",
                Description = "Jams or frees Windmill (target='windmill') or Waterwheel (target='waterwheel').",
                Parameters = new[] { TargetParam("TargetId"), BoolParam("Flag", "false") }
            }, req =>
            {
                string t = (req.TargetId ?? string.Empty).ToLowerInvariant();
                if (t.Contains("wind")) Core.SetMechanicalObstruction(req.Flag, Core.WaterwheelObstructed);
                else if (t.Contains("water")) Core.SetMechanicalObstruction(Core.WindmillObstructed, req.Flag);
                else return WorldCapabilityRegistry.Reject("INVALID_TARGET", $"Unknown mechanical target '{req.TargetId}'. Use 'windmill' or 'waterwheel'.");
                return WorldCapabilityRegistry.Ok($"{t} obstructed={req.Flag}.", $"Mechanical unit {t} obstruction updated to {req.Flag}.", "Mechanical");
            });

            // 5. Fire & Smoke
            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "fire.set_state",
                DisplayName = "Ignite / Extinguish Fire Source",
                SystemCategory = "Fire",
                Description = "Controls target fire source ('camp_exposed', 'camp_sheltered', 'brush_fire'). Rejects ignition if fuel is depleted.",
                Parameters = new[] { TargetParam("TargetId"), BoolParam("Flag", "true") }
            }, req =>
            {
                string t = string.IsNullOrEmpty(req.TargetId) ? "camp_exposed" : req.TargetId.ToLowerInvariant();
                if (t == "camp_exposed")
                {
                    if (!Core.SetExposedCampfire(req.Flag))
                        return WorldCapabilityRegistry.Reject("NO_FUEL", "Cannot ignite camp_exposed because available fuel is 0. Refuel first via fire.refuel.");
                }
                else if (t == "camp_sheltered") Core.SetShelteredHearth(req.Flag);
                else if (t == "brush_fire") Core.ExtinguishOrSpreadBrush(req.Flag);
                else return WorldCapabilityRegistry.Reject("INVALID_FIRE_TARGET", $"Unknown fire target '{req.TargetId}'. Valid: camp_exposed, camp_sheltered, brush_fire.");
                return WorldCapabilityRegistry.Ok($"Fire '{t}' lit={req.Flag}.", $"Fire '{t}' {(req.Flag ? "ignited" : "extinguished")}.", "Fire", "Atmosphere", "Structures");
            });

            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "fire.refuel",
                DisplayName = "Set / Refuel Campfire",
                SystemCategory = "Fire",
                Description = "Sets available fuel (0..1) for the exposed campfire pit.",
                Parameters = new[] { FloatParam("Value", 0f, 1f, "1.0") }
            }, req =>
            {
                Core.SetExposedCampfireFuel(req.Value);
                return WorldCapabilityRegistry.Ok($"Campfire fuel set to {Core.ExposedCampfireFuel:P0}.", $"Exposed campfire fuel updated to {Core.ExposedCampfireFuel:P0}.", "Fire");
            });

            // 6. Physical Events & Vegetation
            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "physics.trigger_rockfall",
                DisplayName = "Trigger Mountain Rockfall",
                SystemCategory = "PhysicalEvents",
                Description = "Dislodges boulders down mountain cliffs; Flag=true sends rockfall toward drainage culvert.",
                Parameters = new[] { BoolParam("Flag", "false") }
            }, req =>
            {
                Core.RecordRockfall(req.Flag);
                OnRockfallRequested?.Invoke(req.Flag);
                OnImpactShakeRequested?.Invoke(0.55f);
                OnWildlifeTriggerRequested?.Invoke("flee_rockfall");
                RequestEventCinematography("Mountain Rockfall", "RegionA");
                return WorldCapabilityRegistry.Ok("Rockfall triggered.", Core.CausalTimeline[^1].CausalExplanation, "PhysicalEvents", "Hydrology", "Wildlife", "Camera");
            });

            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "vegetation.topple_tree",
                DisplayName = "Topple Fallable Tree",
                SystemCategory = "Vegetation",
                Description = "Fells a designated valley tree leaving persistent fallen timber.",
                Parameters = new[] { TargetParam("TargetId") }
            }, req =>
            {
                Core.RecordTreeFall();
                OnTreeFallRequested?.Invoke(req.TargetId ?? string.Empty);
                OnImpactShakeRequested?.Invoke(0.32f);
                OnWildlifeTriggerRequested?.Invoke("flee_tree");
                RequestEventCinematography("Tree Toppled", "RegionD");
                return WorldCapabilityRegistry.Ok("Tree toppled.", Core.CausalTimeline[^1].CausalExplanation, "Vegetation", "PhysicalEvents", "Wildlife");
            });

            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "vegetation.snap_branch",
                DisplayName = "Break Tree Branch",
                SystemCategory = "Vegetation",
                Description = "Snaps a heavy branch off a woodland tree."
            }, req =>
            {
                Core.RecordBranchBreak();
                OnBranchBreakRequested?.Invoke(req.TargetId ?? string.Empty);
                return WorldCapabilityRegistry.Ok("Branch snapped.", Core.CausalTimeline[^1].CausalExplanation, "Vegetation", "PhysicalEvents");
            });

            // 7. Interactive Structures
            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "structures.set_doors",
                DisplayName = "Open / Close Village Doors",
                SystemCategory = "Structures",
                Parameters = new[] { BoolParam("Flag", "true") }
            }, req =>
            {
                Core.SetDoorsOpen(req.Flag);
                return WorldCapabilityRegistry.Ok($"Doors open={req.Flag}.", $"Village & fence doors set to {(req.Flag ? "open" : "closed")}.", "Structures");
            });

            // 8. Wildlife
            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "wildlife.trigger_behavior",
                DisplayName = "Signal Wildlife Behavior",
                SystemCategory = "Wildlife",
                Description = "Commands wildlife group state reaction ('roam', 'flee', 'seek_shelter', 'return').",
                Parameters = new[] { EnumParam("Option", new[] { "roam", "flee", "seek_shelter", "return" }) }
            }, req =>
            {
                string opt = string.IsNullOrEmpty(req.Option) ? "roam" : req.Option.ToLowerInvariant();
                OnWildlifeTriggerRequested?.Invoke(opt);
                return WorldCapabilityRegistry.Ok($"Wildlife -> {opt}.", $"Wildlife behavioral directive '{opt}' dispatched.", "Wildlife");
            });

            // 9. Special Events (Composable)
            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "events.trigger",
                DisplayName = "Trigger / Toggle Special Event",
                SystemCategory = "SpecialEvents",
                Description = "Activates/deactivates Fireworks, LanternRelease, CelebrationLighting, FestivalAtmosphere, MeteorShower, AuroraSky, BellEvent, Rainbow, or LightingOutage.",
                Parameters = new[] { EnumParam("Option", Enum.GetNames(typeof(SpecialEventType))), BoolParam("Flag", "true"), FloatParam("Value", 5f, 120f, "25") }
            }, req =>
            {
                if (!Enum.TryParse<SpecialEventType>(req.Option, true, out var evt))
                    return WorldCapabilityRegistry.Reject("INVALID_EVENT", $"Unknown special event '{req.Option}'.");
                bool on = req.Flag;
                float dur = req.Value >= 5f ? req.Value : 25f;
                Core.TriggerSpecialEvent(evt, on, dur);
                OnSpecialEventTriggered?.Invoke(evt, on);
                if (on && evt == SpecialEventType.Fireworks)
                {
                    OnWildlifeTriggerRequested?.Invoke("flee_fireworks");
                    RequestEventCinematography("Festival Fireworks", "RegionL");
                }
                else if (on && (evt == SpecialEventType.LanternRelease || evt == SpecialEventType.AuroraSky))
                {
                    RequestEventCinematography(evt.ToString(), "RegionL");
                }
                return WorldCapabilityRegistry.Ok($"{evt} {(on ? "enabled" : "disabled")}.", Core.CausalTimeline[^1].CausalExplanation, "SpecialEvents", "Atmosphere", "Structures", "Wildlife");
            });

            // 10. Music Reactive World
            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "music.control",
                DisplayName = "Control Music Playback & Profile",
                SystemCategory = "MusicReactive",
                Description = "Controls local CC0 music playback ('play', 'pause', 'stop') and artistic profile ('Calm', 'Epic', 'Mysterious', 'Celebration', 'Energetic'). Never affects weather or hydrology.",
                Parameters = new[] { EnumParam("Option", new[] { "play", "pause", "stop" }), TargetParam("TargetId"), FloatParam("Value", 0f, 1.5f, "0.85") }
            }, req =>
            {
                string act = string.IsNullOrEmpty(req.Option) ? "play" : req.Option.ToLowerInvariant();
                if (!string.IsNullOrEmpty(req.TargetId) && Enum.TryParse<MusicProfileType>(req.TargetId, true, out var prof))
                    Core.MusicProfile = prof;
                if (req.Value > 0.01f) Core.MusicReactionIntensity = Mathf.Clamp(req.Value, 0f, 1.5f);

                if (act == "play") { Core.MusicPlaying = true; OnMusicPlayRequested?.Invoke(Core.ActiveTrackName); }
                else if (act == "pause") { Core.MusicPlaying = false; OnMusicPauseRequested?.Invoke(); }
                else if (act == "stop") { Core.MusicPlaying = false; OnMusicStopRequested?.Invoke(); }

                return WorldCapabilityRegistry.Ok($"Music {act} ({Core.MusicProfile}).", $"Music reactive mode set to {act} using profile {Core.MusicProfile}.", "MusicReactive");
            });

            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "music.set_track",
                DisplayName = "Select Music Track",
                SystemCategory = "MusicReactive",
                Description = "Selects a local CC0 audio track and optional profile.",
                Parameters = new[] { TargetParam("TargetId"), EnumParam("Option", Enum.GetNames(typeof(MusicProfileType))) }
            }, req =>
            {
                if (!string.IsNullOrEmpty(req.Option) && Enum.TryParse<MusicProfileType>(req.Option, true, out var prof))
                    Core.MusicProfile = prof;
                if (string.IsNullOrEmpty(req.TargetId))
                    return WorldCapabilityRegistry.Reject("MISSING_TRACK", "Track name TargetId cannot be empty.");
                if (TrackValidator != null && !TrackValidator(req.TargetId))
                    return WorldCapabilityRegistry.Reject("UNKNOWN_TRACK", $"Audio track '{req.TargetId}' does not exist.");
                Core.ActiveTrackName = req.TargetId;
                Core.MusicPlaying = true;
                OnMusicPlayRequested?.Invoke(req.TargetId);
                return WorldCapabilityRegistry.Ok($"Playing track {req.TargetId}.", $"Music reactive track switched to {req.TargetId} ({Core.MusicProfile}).", "MusicReactive");
            });

            // 11. Camera & Selection & Reset
            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "camera.set_mode",
                DisplayName = "Set Camera Mode",
                SystemCategory = "Camera",
                Parameters = new[] { EnumParam("Option", Enum.GetNames(typeof(CameraModeType))) }
            }, req =>
            {
                if (!Enum.TryParse<CameraModeType>(req.Option, true, out var mode))
                    return WorldCapabilityRegistry.Reject("INVALID_CAMERA_MODE", $"Unknown camera mode '{req.Option}'.");
                Core.CameraMode = mode;
                Echoverse.Exploration.ExperienceModeManager.Instance?.SyncFromLegacyCameraMode(mode);
                OnCameraModeRequested?.Invoke(mode);
                return WorldCapabilityRegistry.Ok($"Camera mode -> {mode}.", $"Camera switched to {mode}.", "Camera");
            });

            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "camera.focus_region",
                DisplayName = "Inspect World Region",
                SystemCategory = "Camera",
                Parameters = new[] { EnumParam("Option", Enum.GetNames(typeof(WorldRegionId))) }
            }, req =>
            {
                if (!Enum.TryParse<WorldRegionId>(req.Option, true, out var reg))
                    return WorldCapabilityRegistry.Reject("INVALID_REGION", $"Unknown region '{req.Option}'.");
                Echoverse.Exploration.ExperienceModeManager.Instance?.SyncFromLegacyCameraMode(CameraModeType.RegionInspection);
                SelectRegion(reg);
                return WorldCapabilityRegistry.Ok($"Focused {WorldRegionCatalog.Get(reg).Name}.", $"Camera moved to inspect {WorldRegionCatalog.Get(reg).Code}.", "Camera");
            });

            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "camera.set_auto_framing",
                DisplayName = "Toggle Auto Event Framing",
                SystemCategory = "Camera",
                Description = "Enables or disables automatic cinematography framing during major events.",
                Parameters = new[] { BoolParam("Flag", "true") }
            }, req =>
            {
                Core.AutoEventFramingEnabled = req.Flag;
                return WorldCapabilityRegistry.Ok($"Auto Event Framing {(req.Flag ? "enabled" : "disabled")}.", $"Camera auto-framing set to {req.Flag}.", "Camera");
            });

            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "graphics.set_quality",
                DisplayName = "Set Graphics Quality Preset",
                SystemCategory = "Core",
                Description = "Switches rendering preset (Low, Medium, High, Cinematic).",
                Parameters = new[] { EnumParam("Option", Enum.GetNames(typeof(QualityPresetType))) }
            }, req =>
            {
                if (!Enum.TryParse<QualityPresetType>(req.Option, true, out var qp))
                    return WorldCapabilityRegistry.Reject("INVALID_QUALITY_PRESET", $"Unknown quality preset '{req.Option}'.");
                SetQualityPreset(qp);
                return WorldCapabilityRegistry.Ok($"Quality preset -> {qp}.", $"Rendering quality preset changed to {qp}.", "Camera", "Rendering");
            });

            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "world.reset",
                DisplayName = "Reset Full Valley State",
                SystemCategory = "Core",
                Description = "Restores all 16 systems, terrain, hydrology, vegetation, fires, debris, and events cleanly."
            }, req =>
            {
                Core.ResetWorld(emitEvent: true);
                OnResetVisualsRequested?.Invoke(true);
                ResetExplorationActors();
                return WorldCapabilityRegistry.Ok("World reset.", "All 16 systems restored to baseline equilibrium.", "All");
            });

            RegisterExplorationCapabilities();
        }

        private void RegisterExplorationCapabilities()
        {
            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "player.set_mode",
                DisplayName = "Switch Experience Mode",
                SystemCategory = "Exploration",
                Description = "Switches between ImmersiveExploration, CreativeMode, WorldDirectorMode, and CinematicMode while preserving persistent world state.",
                Parameters = new[] { EnumParam("Option", Enum.GetNames(typeof(Echoverse.Exploration.ExperienceMode))) }
            }, req =>
            {
                if (!Enum.TryParse<Echoverse.Exploration.ExperienceMode>(req.Option, true, out var mode))
                    return WorldCapabilityRegistry.Reject("INVALID_MODE", $"Unknown experience mode '{req.Option}'.");
                Echoverse.Exploration.ExperienceModeManager.Instance?.SetMode(mode);
                return WorldCapabilityRegistry.Ok($"Experience mode -> {mode}.", $"Switched experience mode cleanly to {mode}.", "Exploration", "Camera");
            });

            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "player.toggle_view",
                DisplayName = "Toggle 1P / 3P Perspective",
                SystemCategory = "Exploration",
                Description = "Switches explorer view between FirstPerson and ThirdPerson.",
                Parameters = new[] { EnumParam("Option", Enum.GetNames(typeof(Echoverse.Exploration.ExplorationViewPerspective))) }
            }, req =>
            {
                var mgr = Echoverse.Exploration.ExperienceModeManager.Instance;
                if (!string.IsNullOrEmpty(req.Option) &&
                    Enum.TryParse<Echoverse.Exploration.ExplorationViewPerspective>(req.Option, true, out var p))
                {
                    mgr?.SetPerspective(p);
                }
                else
                {
                    mgr?.TogglePerspective();
                }
                var active = mgr != null ? mgr.Perspective : Echoverse.Exploration.ExplorationViewPerspective.ThirdPerson;
                return WorldCapabilityRegistry.Ok($"View perspective -> {active}.", $"Explorer camera perspective set to {active}.", "Exploration", "Camera");
            });

            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "player.move_to_landmark",
                DisplayName = "Guide Explorer Toward Landmark",
                SystemCategory = "Exploration",
                Description = "Sets physical walking direction toward a named valley landmark (HighlandLakeDock, Settlement, Watermill, Campsite, Windmill, Celebration, WaterGate).",
                Parameters = new[] { TargetParam("TargetId") }
            }, req =>
            {
                if (!TryResolveLandmarkXZ(req.TargetId, out Vector2 xz))
                    return WorldCapabilityRegistry.Reject("INVALID_LANDMARK", $"Unknown landmark '{req.TargetId}'.");
                var player = FindFirstObjectByType<Echoverse.Exploration.PlayerCharacterController>();
                if (player != null)
                {
                    Vector3 dir = new Vector3(xz.x - player.transform.position.x, 0f, xz.y - player.transform.position.z);
                    player.SetAutoWorldMove(dir, sprint: true);
                }
                return WorldCapabilityRegistry.Ok($"Explorer heading toward {req.TargetId}.", $"Navigating ground route toward {req.TargetId} ({xz.x:F0}, {xz.y:F0}).", "Exploration");
            });

            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "horse.mount",
                DisplayName = "Mount Horse",
                SystemCategory = "Exploration",
                Description = "Mounts the playable explorer onto the saddled horse."
            }, req =>
            {
                var sys = FindFirstObjectByType<Echoverse.Exploration.HorseMountSystem>();
                if (sys == null || !sys.Mount())
                    return WorldCapabilityRegistry.Reject("CANNOT_MOUNT", "No rideable horse available or player cannot mount right now.");
                return WorldCapabilityRegistry.Ok("Mounted horse.", "Explorer mounted onto saddled valley horse.", "Exploration");
            });

            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "horse.dismount",
                DisplayName = "Dismount Horse",
                SystemCategory = "Exploration",
                Description = "Dismounts onto verified clear ground alongside the horse."
            }, req =>
            {
                var sys = FindFirstObjectByType<Echoverse.Exploration.HorseMountSystem>();
                if (sys == null || !sys.Dismount())
                    return WorldCapabilityRegistry.Reject("NOT_MOUNTED", "Player is not currently mounted.");
                return WorldCapabilityRegistry.Ok("Dismounted horse.", sys.LastDismountNote, "Exploration");
            });

            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "horse.recall",
                DisplayName = "Whistle Recall Horse",
                SystemCategory = "Exploration",
                Description = "Whistles for the horse to trot/canter to the player and recover if distant."
            }, req =>
            {
                var sys = FindFirstObjectByType<Echoverse.Exploration.HorseMountSystem>();
                if (sys == null || !sys.WhistleRecall())
                    return WorldCapabilityRegistry.Reject("RECALL_UNAVAILABLE", "Horse recall is unavailable while mounted or boating.");
                return WorldCapabilityRegistry.Ok("Horse recalled.", "Horse trotting toward explorer position.", "Exploration");
            });

            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "horse.set_gait",
                DisplayName = "Set Horse Gait",
                SystemCategory = "Exploration",
                Description = "Sets target equestrian gait (Idle, Walk, Trot, Canter, Gallop).",
                Parameters = new[] { EnumParam("Option", Enum.GetNames(typeof(Echoverse.Exploration.HorseGait))) }
            }, req =>
            {
                if (!Enum.TryParse<Echoverse.Exploration.HorseGait>(req.Option, true, out var gait))
                    return WorldCapabilityRegistry.Reject("INVALID_GAIT", $"Unknown gait '{req.Option}'.");
                var horse = FindFirstObjectByType<Echoverse.Exploration.HorseController>();
                if (horse == null)
                    return WorldCapabilityRegistry.Reject("NO_HORSE", "No rideable horse present in scene.");
                horse.SetGait(gait);
                return WorldCapabilityRegistry.Ok($"Horse gait -> {gait}.", $"Equestrian gait set to {gait}.", "Exploration");
            });

            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "boat.board",
                DisplayName = "Board Rowboat",
                SystemCategory = "Exploration",
                Description = "Boards the specified or nearest playable rowboat (Boat_PlayableLake or Boat_PlayableRiver).",
                Parameters = new[] { TargetParam("TargetId") }
            }, req =>
            {
                var player = FindFirstObjectByType<Echoverse.Exploration.PlayerCharacterController>();
                var boats = FindObjectsByType<Echoverse.Exploration.BoatController>(FindObjectsSortMode.None);
                Echoverse.Exploration.BoatController chosen = null;
                foreach (var b in boats)
                {
                    if (string.IsNullOrEmpty(req.TargetId) || string.Equals(b.boatId, req.TargetId, StringComparison.OrdinalIgnoreCase))
                    {
                        chosen = b;
                        break;
                    }
                }
                if (chosen == null || !chosen.Board(player))
                    return WorldCapabilityRegistry.Reject("CANNOT_BOARD", "Unable to board specified boat.");
                return WorldCapabilityRegistry.Ok($"Boarded {chosen.boatId}.", $"Seated at helm of {chosen.boatId}.", "Exploration", "Hydrology");
            });

            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "boat.exit",
                DisplayName = "Exit Rowboat",
                SystemCategory = "Exploration",
                Description = "Steps out of the active rowboat onto dock or nearest dry shore."
            }, req =>
            {
                var boats = FindObjectsByType<Echoverse.Exploration.BoatController>(FindObjectsSortMode.None);
                foreach (var b in boats)
                {
                    if (b != null && b.IsOccupied && b.ExitBoat())
                        return WorldCapabilityRegistry.Ok($"Exited {b.boatId}.", "Returned safely onto dock/shore.", "Exploration");
                }
                return WorldCapabilityRegistry.Reject("NOT_BOATING", "Player is not currently inside a boat.");
            });

            Registry.Register(new WorldCapabilityDefinition
            {
                CapabilityId = "navigation.get_routes",
                DisplayName = "Query Connected Route Graph",
                SystemCategory = "Navigation",
                Description = "Returns length and maximum slope degrees for all 7 connected valley routes."
            }, req =>
            {
                var summary = new System.Text.StringBuilder();
                foreach (var r in WorldRouteGraph.Routes)
                {
                    float len = WorldRouteGraph.ComputeRouteLengthMeters(r);
                    float maxS = WorldRouteGraph.ComputeRouteMaxSlopeDegrees(r, 2f);
                    summary.Append($"{r.RouteId}({len:F0}m,{maxS:F1}deg); ");
                }
                return WorldCapabilityRegistry.Ok($"{WorldRouteGraph.Routes.Length} routes verified.", summary.ToString(), "Navigation");
            });
        }

        private static void ResetExplorationActors()
        {
            var mountSys = FindFirstObjectByType<Echoverse.Exploration.HorseMountSystem>();
            mountSys?.Dismount();

            var boats = FindObjectsByType<Echoverse.Exploration.BoatController>(FindObjectsSortMode.None);
            for (int i = 0; i < boats.Length; i++)
            {
                var b = boats[i];
                if (b == null) continue;
                if (b.IsOccupied) b.ExitBoat();
                b.ClearAutoControl();
            }

            var player = FindFirstObjectByType<Echoverse.Exploration.PlayerCharacterController>();
            if (player != null)
            {
                player.ClearAutoMove();
                var pcc = player.GetComponent<CharacterController>();
                if (pcc != null) pcc.enabled = false;
                float py = WorldTopology.SampleHeight(WorldTopology.PlayerStartXZ.x, WorldTopology.PlayerStartXZ.y) + 0.08f;
                player.transform.SetPositionAndRotation(new Vector3(WorldTopology.PlayerStartXZ.x, py, WorldTopology.PlayerStartXZ.y), Quaternion.Euler(0f, -28f, 0f));
                if (pcc != null) pcc.enabled = true;
            }

            var horse = FindFirstObjectByType<Echoverse.Exploration.HorseController>();
            if (horse != null)
            {
                horse.ClearAutoRide();
                horse.ClearStartle();
                var hcc = horse.GetComponent<CharacterController>();
                if (hcc != null) hcc.enabled = false;
                float hy = WorldTopology.SampleHeight(WorldTopology.HorseStartXZ.x, WorldTopology.HorseStartXZ.y) + 0.08f;
                horse.transform.SetPositionAndRotation(new Vector3(WorldTopology.HorseStartXZ.x, hy, WorldTopology.HorseStartXZ.y), Quaternion.Euler(0f, -18f, 0f));
                if (hcc != null) hcc.enabled = true;
            }
        }

        private static bool TryResolveLandmarkXZ(string name, out Vector2 xz)
        {
            string k = (name ?? string.Empty).Trim().ToLowerInvariant();
            if (k.Contains("dock") || k.Contains("lake")) { xz = WorldTopology.HighlandLakeDockEntryXZ; return true; }
            if (k.Contains("settlement")) { xz = WorldTopology.SettlementCenter; return true; }
            if (k.Contains("celebration")) { xz = WorldTopology.CelebrationCenter; return true; }
            if (k.Contains("watermill")) { xz = WorldTopology.WatermillCenter; return true; }
            if (k.Contains("gate")) { xz = WorldTopology.WaterGateOverlookXZ; return true; }
            if (k.Contains("campsite")) { xz = WorldTopology.CampsiteCenter; return true; }
            if (k.Contains("windmill")) { xz = WorldTopology.WindmillHillCenter; return true; }
            if (k.Contains("river")) { xz = WorldTopology.RiverDockEntryXZ; return true; }
            if (k.Contains("meadow")) { xz = new Vector2(114f, 22f); return true; }
            xz = Vector2.zero;
            return false;
        }

        private static CapabilityParameterSpec FloatParam(string name, float min, float max, string def) =>
            new CapabilityParameterSpec { Name = name, ParamType = CapabilityParamType.Float, MinValue = min, MaxValue = max, DefaultValue = def };

        private static CapabilityParameterSpec BoolParam(string name, string def) =>
            new CapabilityParameterSpec { Name = name, ParamType = CapabilityParamType.Bool, DefaultValue = def };

        private static CapabilityParameterSpec EnumParam(string name, string[] options) =>
            new CapabilityParameterSpec { Name = name, ParamType = CapabilityParamType.EnumString, EnumOptions = options, DefaultValue = options.Length > 0 ? options[0] : string.Empty };

        private static CapabilityParameterSpec TargetParam(string name) =>
            new CapabilityParameterSpec { Name = name, ParamType = CapabilityParamType.TargetId };
    }
}
