# ECHOVERSE — World Capability & Action Reference (`WorldEngineHub`)

All runtime user controls, UI widgets, scenarios, and automated tests route through `WorldEngineHub.Instance.ExecuteAction(WorldActionRequest req)` and its 31 typed capabilities registered in `WorldCapabilityRegistry`.

---

## 1. Registered Capabilities (31 Total)

### Weather & Atmosphere (`Weather`)
1. `weather.set_preset` — Applies a weather preset (`Option`: `Clear`, `Overcast`, `LightRain`, `HeavyRain`, `Thunderstorm`, `Snowfall`, `Hailstorm`, `DenseFog`, `Windy`; `Flag`: smooth gradual transition).
2. `weather.set_rain` — Sets rainfall intensity (`Value`: `0..1`).
3. `weather.set_snow` — Sets snowfall intensity (`Value`: `0..1`).
4. `weather.set_hail` — Sets hailstorm intensity (`Value`: `0..1`).
5. `weather.set_wind` — Sets wind strength (`Value`: `0..1`) and optional direction degrees (`SecondaryValue`: `0..360`).
6. `weather.set_fog` — Sets valley fog & mist density (`Value`: `0..1`).
7. `weather.trigger_lightning` — Triggers immediate 3D branching lightning flash, thunder SFX, and wildlife startle.

### Day / Night & Time (`DayNight`, `Clock`, `Climate`)
8. `time.set_hour` — Sets solar/lunar time of day (`Value`: `0..24`).
9. `time.set_preset` — Jumps to named time preset (`Option`: `Dawn`, `Sunrise`, `Midday`, `Sunset`, `Twilight`, `Midnight`).
10. `clock.set_speed` — Sets simulation speed multiplier (`Value`: `0.25..15.0`); never stretches audio playback pitch.
11. `clock.set_paused` — Pauses or resumes simulation stepping (`Flag`: `bool`).
12. `season.set` — Switches active season (`Option`: `Spring`, `Summer`, `Autumn`, `Winter`).
13. `temperature.set_offset` — Adjusts thermal offset in Celsius (`Value`: `-25..+25`).

### Hydrology, Mechanics & Fire (`Hydrology`, `Mechanical`, `Fire`)
14. `hydrology.set_water_gate` — Sets Highland Lake sluice gate opening (`Value`: `0..1`).
15. `hydrology.set_drainage_obstructed` — Obstructs or clears Low Road drainage culvert (`Flag`: `bool`, optional cause `Option`).
16. `mechanical.set_obstruction` — Jams or clears mechanical rotors (`TargetId`: `windmill` | `waterwheel`, `Flag`: `bool`).
17. `fire.set_state` — Ignites or extinguishes fire sites (`TargetId`: `camp_exposed` | `camp_sheltered` | `brush_fire`, `Flag`: `bool`). Rejects ignition with `NO_FUEL` if exposed fire fuel == `0` or heavy rain prevents ignition.
18. `fire.refuel` — Refuels campsite fire pit (`Value`: `0..1`).

### Physics, Vegetation, Structures & Wildlife
19. `physics.trigger_rockfall` — Launches mountain boulder cascade (`Flag`: `false` = cliff chute, `true` = drainage chute obstructing culvert).
20. `vegetation.topple_tree` — Topples an interactive fallable woodland tree (`TargetId` optional).
21. `vegetation.snap_branch` — Snaps and drops an elevated dead branch under gravity.
22. `structures.set_doors` — Opens or closes interactive village doors, window shutters, and courtyard fence gate (`Flag`: `bool`).
23. `wildlife.trigger_behavior` — Directs wildlife swarm state (`Option`: `roam`, `flee`, `seek_shelter`, `return`).

### Special Events & Music Reactivity (`SpecialEvents`, `MusicReactive`)
24. `events.trigger` — Toggles valley event (`Option`: `Fireworks`, `LanternRelease`, `CelebrationLighting`, `FestivalAtmosphere`, `MeteorShower`, `AuroraSky`, `Rainbow`, `LightingOutage`, `BellEvent`; `Flag`: `bool`; `Value`: duration seconds).
25. `music.control` — Controls audio reactive playback (`Option`: `play`, `pause`, `stop`; optional profile `TargetId`: `Calm`, `Epic`, `Mysterious`, `Celebration`, `Energetic`; `Value`: reaction intensity `0..1.5`).
26. `music.set_track` — Switches audio track (`TargetId`: `Calm_Adding_the_Sun`, `Epic_Action_Strike`, `Mysterious_Aquarium`, `Celebration_Bavarian_Seascape`; optional profile `Option`). Validates track availability via `TrackValidator` (`UNKNOWN_TRACK` if absent).

### Camera, Graphics Quality & Core
27. `camera.set_mode` — Switches active camera controller mode (`Option`: `WorldOverview`, `FreeFly`, `RegionInspection`, `GroundExploration`, `PresentationOrbit`, `EventCinematography`).
28. `camera.focus_region` — Focuses camera onto any of the 12 named valley regions (`Option`: `A_MountainRange` .. `L_CelebrationArea`).
29. `camera.set_auto_framing` — Enables or disables automatic event camera framing cues (`Flag`: `bool`).
30. `graphics.set_quality` — Switches active URP runtime quality preset (`Option`: `Low`, `Medium`, `High`, `Cinematic`).
31. `world.reset` — Restores all 16 systems, clears spawned debris/weather particles, restores trees/branches, and resets hydrology equilibrium.

---

## 2. Isolation & Validation Guarantees
- **Input Validation:** Missing or invalid enum values reject cleanly with structured `WorldActionResult` error codes (`UNKNOWN_CAPABILITY`, `INVALID_OPTION`, `INVALID_FIRE_TARGET`, `NO_FUEL`, `MISSING_TRACK`, `UNKNOWN_TRACK`) without mutating simulation state.
- **Audio/Physical Isolation:** `music.control` and `music.set_track` alter celebration lights and pulse props ONLY — deterministic twin comparisons confirm zero effect on rain, snow, temperature, lake storage, or river flow.
