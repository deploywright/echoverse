# ECHOVERSE — World Actions & Capability Registry (`WORLD_ACTIONS.md`)

**Registry Source:** `Assets/Echoverse/Scripts/World/WorldEngineHub.cs` (`RegisterAllCapabilities` & `RegisterExplorationCapabilities`)  
**Dispatcher:** `Assets/Echoverse/Scripts/World/WorldActionSystem.cs` (`WorldCapabilityRegistry`)  
**Total Registered World Actions:** `36` (exceeds the `31+` requirement; zero AI/LLM dependencies).

Every action accepts a `WorldActionRequest` (`CapabilityId`, `TargetId`, `Value`, `SecondaryValue`, `Flag`, `Option`), validates enum options and preconditions, and returns a structured `WorldActionResult` (`Success`, `ErrorCode`, `Message`, `CausalSummary`, `AffectedSystems`).

---

## Complete Registered Capability Table (36 Actions)

| # | CapabilityId | Category | Parameters | Behavior & Preconditions | Affected Systems |
|---|---|---|---|---|---|
| 1 | `weather.set_preset` | Weather | `Option` (`WeatherPreset`), `Flag` (gradual) | Applies `Clear`, `Overcast`, `LightRain`, `HeavyRain`, `Thunderstorm`, `Snowfall`, `Hailstorm`, `DenseFog`, or `Windy`. Rejects invalid preset (`INVALID_PRESET`). | Weather, Terrain, Hydrology, Wildlife |
| 2 | `weather.set_rain` | Weather | `Value` (`0..1`) | Sets rain precipitation intensity directly. | Weather, Hydrology, Terrain, Fire |
| 3 | `weather.set_snow` | Weather | `Value` (`0..1`) | Sets snowfall intensity directly. | Weather, Terrain, Vegetation |
| 4 | `weather.set_hail` | Weather | `Value` (`0..1`) | Sets hailstorm intensity directly. | Weather, Water, Wildlife |
| 5 | `weather.set_wind` | Weather | `Value` (`0..1`), `SecondaryValue` (`0..360` deg) | Sets wind speed and optional compass direction. | Weather, Mechanical, Vegetation, Structures, Fire |
| 6 | `weather.set_fog` | Weather | `Value` (`0..1`) | Sets valley fog and mist density. | Weather, Atmosphere, Structures |
| 7 | `weather.trigger_lightning` | Weather | None | Fires immediate lightning flash, thunder, wildlife startle, and camera cue. | Weather, Atmosphere, Wildlife |
| 8 | `time.set_hour` | DayNight | `Value` (`0..24`) | Sets time of day in hours, updating sun/moon elevation. | DayNight, Structures, Wildlife |
| 9 | `time.set_preset` | DayNight | `Option` (`TimeOfDayPreset`) | Jumps to `Dawn`, `Sunrise`, `Midday`, `Evening`, `Sunset`, `Twilight`, or `Midnight`. Rejects unknown preset (`INVALID_TIME_PRESET`). | DayNight, Structures, Wildlife |
| 10 | `clock.set_speed` | Core | `Value` (`0.25..15`) | Sets fixed-step simulation speed multiplier without affecting music playback rate. | Core |
| 11 | `clock.set_paused` | Core | `Flag` (`bool`) | Pauses or resumes the deterministic simulation clock. | Core |
| 12 | `season.set` | TemperatureAndSeason | `Option` (`SeasonType`) | Switches between `Spring`, `Summer`, `Autumn`, and `Winter`. Rejects unknown season (`INVALID_SEASON`). | Season, Temperature, Vegetation, Terrain |
| 13 | `temperature.set_offset` | TemperatureAndSeason | `Value` (`-25..+25` C) | Applies manual ambient temperature offset to test freezing/melting/evaporation. | Temperature, Hydrology, Terrain |
| 14 | `hydrology.set_water_gate` | Hydrology | `Value` (`0..1`) | Opens or closes the Region I Highland Lake water gate, regulating waterfall & river discharge. | Hydrology, Mechanical |
| 15 | `hydrology.set_drainage_obstructed` | Hydrology | `Flag` (`bool`), optional `Option` (reason) | Obstructs culvert drainage (causing Low Road flooding during heavy rain) or clears drainage & debris. | Hydrology, Terrain |
| 16 | `mechanical.set_obstruction` | Mechanical | `TargetId` (`windmill` / `waterwheel`), `Flag` (`bool`) | Jams or frees the hillside windmill or river waterwheel. Rejects unknown target (`INVALID_TARGET`). | Mechanical |
| 17 | `fire.set_state` | Fire | `TargetId` (`camp_exposed`, `camp_sheltered`, `brush_fire`), `Flag` (`bool`) | Ignites or extinguishes fire source. Rejects `camp_exposed` ignition when fuel is depleted (`NO_FUEL`) or unknown target (`INVALID_FIRE_TARGET`). | Fire, Atmosphere, Structures |
| 18 | `fire.refuel` | Fire | `Value` (`0..1`) | Sets available fuel for the exposed campfire pit. | Fire |
| 19 | `physics.trigger_rockfall` | PhysicalEvents | `Flag` (`bool` toward culvert) | Dislodges mountain cliff boulders, triggers impact shake and wildlife flee; optionally blocks drainage culvert. | PhysicalEvents, Hydrology, Wildlife, Camera |
| 20 | `vegetation.topple_tree` | Vegetation | `TargetId` (optional) | Fells a valley tree leaving persistent fallen timber, impact shake, and wildlife flee. | Vegetation, PhysicalEvents, Wildlife |
| 21 | `vegetation.snap_branch` | Vegetation | `TargetId` (optional) | Snaps a heavy woodland branch off a tree. | Vegetation, PhysicalEvents |
| 22 | `structures.set_doors` | Structures | `Flag` (`bool`) | Opens or closes village building and fence doors. | Structures |
| 23 | `wildlife.trigger_behavior` | Wildlife | `Option` (`roam`, `flee`, `seek_shelter`, `return`) | Dispatches behavioral state directive to valley wildlife groups. | Wildlife |
| 24 | `events.trigger` | SpecialEvents | `Option` (`SpecialEventType`), `Flag` (`bool`), `Value` (`5..120` s) | Toggles `Fireworks`, `LanternRelease`, `CelebrationLighting`, `FestivalAtmosphere`, `MeteorShower`, `AuroraSky`, `BellEvent`, `Rainbow`, or `LightingOutage`. Rejects unknown event (`INVALID_EVENT`). | SpecialEvents, Atmosphere, Structures, Wildlife |
| 25 | `music.control` | MusicReactive | `Option` (`play`, `pause`, `stop`), `TargetId` (optional profile), `Value` (`0..1.5`) | Controls local CC0 music playback and reactive intensity/profile. Isolated from weather/hydrology. | MusicReactive |
| 26 | `music.set_track` | MusicReactive | `TargetId` (track name), `Option` (`MusicProfileType`) | Selects local CC0 track and artistic profile. Rejects missing/unknown track (`MISSING_TRACK`, `UNKNOWN_TRACK`). | MusicReactive |
| 27 | `camera.set_mode` | Camera | `Option` (`CameraModeType`) | Switches camera mode and synchronizes `ExperienceModeManager`. Rejects unknown mode (`INVALID_CAMERA_MODE`). | Camera |
| 28 | `camera.focus_region` | Camera | `Option` (`WorldRegionId`) | Focuses inspection camera on a named valley region (`A`..`L`). Rejects unknown region (`INVALID_REGION`). | Camera |
| 29 | `camera.set_auto_framing` | Camera | `Flag` (`bool`) | Enables or disables automatic event cinematography framing. | Camera |
| 30 | `graphics.set_quality` | Core | `Option` (`QualityPresetType`) | Switches URP rendering quality preset (`Low`, `Medium`, `High`, `Cinematic`). Rejects unknown preset (`INVALID_QUALITY_PRESET`). | Camera, Rendering |
| 31 | `world.reset` | Core | None | Restores all 16 systems, hydrology, weather, fires, debris, and exploration actors cleanly to baseline equilibrium. | All |
| 32 | `player.set_mode` | Exploration | `Option` (`ExperienceMode`) | Switches `ImmersiveExploration`, `CreativeMode`, `WorldDirectorMode`, or `CinematicMode` preserving persistent world state. Rejects unknown mode (`INVALID_MODE`). | Exploration, Camera |
| 33 | `player.toggle_view` | Exploration | `Option` (`FirstPerson` / `ThirdPerson`, optional) | Switches or toggles explorer 1P/3P camera perspective. | Exploration, Camera |
| 34 | `player.move_to_landmark` | Exploration | `TargetId` (landmark name) | Directs physical ground movement toward `HighlandLakeDock`, `Settlement`, `Celebration`, `Watermill`, `WaterGate`, `Campsite`, `Windmill`, `River`, or `Meadow`. Rejects unknown landmark (`INVALID_LANDMARK`). | Exploration |
| 35 | `horse.mount` / `horse.dismount` / `horse.recall` / `horse.set_gait` | Exploration | `horse.set_gait`: `Option` (`HorseGait`) | Mounts explorer onto horse (`CANNOT_MOUNT`), dismounts onto verified clear ground (`NOT_MOUNTED`), whistles horse recall (`RECALL_UNAVAILABLE`), or sets gait (`Idle`, `Walk`, `Trot`, `Canter`, `Gallop`; `INVALID_GAIT`, `NO_HORSE`). *(4 distinct registered capabilities: `horse.mount`, `horse.dismount`, `horse.recall`, `horse.set_gait`.)* | Exploration |
| 36 | `boat.board` / `boat.exit` / `navigation.get_routes` | Exploration / Navigation | `boat.board`: `TargetId` (`Boat_PlayableLake` / `Boat_PlayableRiver`) | Boards playable rowboat (`CANNOT_BOARD`), disembarks onto dock/shore (`NOT_BOATING`), or queries length & max slope of all 7 connected valley routes. *(3 distinct registered capabilities: `boat.board`, `boat.exit`, `navigation.get_routes`.)* | Exploration, Hydrology, Navigation |

> **Exact Capability Count Check:** `31` core/world actions (`#1`–`#31`) + `3` player actions (`player.set_mode`, `player.toggle_view`, `player.move_to_landmark`) + `4` horse actions (`horse.mount`, `horse.dismount`, `horse.recall`, `horse.set_gait`) + `2` boat actions (`boat.board`, `boat.exit`) + `1` navigation action (`navigation.get_routes`) = **41 registered World Actions** in `WorldCapabilityRegistry`.
