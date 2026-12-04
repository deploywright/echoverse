# Echoverse — Exploration, Horse Riding & Boating Systems Architecture

All player, mount, boat, interaction, mode management, and camera systems live under `Assets/Echoverse/Scripts/Exploration/` cleanly decoupled from external AI/cloud code.

---

## 1. Outdoor Explorer (`PlayerCharacterController.cs` + `PlayerInteractionSystem.cs`)
- **Character Rig:** Quaternius CC0 `EchoverseRanger.fbx` (`Avatar.isValid=True, isHuman=True`), textured via explicit URP/Lit PBR materials (`Mat_Ranger_Gear`, `Mat_Ranger_Skin`), driven by Mecanim Humanoid `RangerLocomotion.controller` (`Idle`, `Walk`, `Run`, `Mount_Idle`, `Mount_Ride` from MIT `SoldierLocomotion.fbx`).
- **Locomotion & Perspectives:** `CharacterController` (`height=1.78m, radius=0.34m, slopeLimit=45 deg, stepOffset=0.45m`) with `WASD` movement, `Shift` sprint (`6.2 m/s`, `11.5 m/s` Creative), `C` crouch (`1.9 m/s`), `Space` jump, and `V` instant `1P` <-> `3P` perspective switching (`1P` hides local character renderers cleanly at `FirstPersonEyeAnchor`).
- **Environmental Surface Coupling:** Terrain wetness, mud (`0.84x`), snow (`0.78x`), shallow wading (`0.62x`), and deep-water boundary clamping modify speed and trigger contextual 44.1kHz surface footsteps (`SFX_Step_Grass`, `SFX_Step_Dirt`, `SFX_Step_Wood`, `SFX_Step_Snow`, `SFX_Step_Water`).
- **Contextual Interaction (`[E]`):** `PlayerInteractionSystem` highlights the closest valid context target (Horse Mount/Dismount, Lake Boat, River Boat, Water Gate, Campfire, Sheltered Hearth, Village Doors, Settlement Bell, Drainage Culvert) with zero HUD clutter until in range.

---

## 2. Complete Rideable Horse System (`HorseController.cs` + `HorseMountSystem.cs`)
- **Skeleton & Tack:** Mesh2Motion CC0 `EchoverseHorse.glb` (`56` bones, `14` real skeletal clips) wearing `EchoverseSaddle.glb` (saddle seat, skirt, iron stirrups) + bridle/reins attached to `spine_2` / head bones.
- **5-Gait Equestrian Physics:** `Idle` (`0 m/s`), `Walk` (`3.0 m/s`), `Trot` (`6.2 m/s`), `Canter` (`9.5 m/s`), `Gallop` (`13.8 m/s`), stepped via `Shift`/`Ctrl` with smooth acceleration, turn inertia (`95 -> 56 deg/s`), slope pitch/roll alignment, deep-water prevention, and hoofbeat audio (`SFX_Hoof_Walk/Trot/Gallop`).
- **Environmental Startle & Creative Bypass:** Lightning strikes (`LightningCount` increments) and rockfall tremors (`RockfallsTriggered` increments) trigger a `1.65s` `Rear` + `SFX_Horse_Snort` reaction unless `ExperienceMode.CreativeMode` is active.
- **Safe Mounting & Obstacle-Aware Dismount (`[E]`):** Rider snaps onto `RiderSeat`; dismounting probes `Left -> Right -> Rear -> Front` offsets via `Physics.OverlapCapsule`, slope tangent, and water-depth tests so the player never spawns inside cliff rock or deep water.
- **Whistle Recall (`[H]`):** Trots/canters smoothly to the player's side, with safe `> 45m` trailside recovery if obstructed across canyons.

---

## 3. Playable Boats & Unified Camera (`BoatController.cs` + `UnifiedCameraSystem.cs`)
- **Boats (`Boat_PlayableLake`, `Boat_PlayableRiver`):** `W/S` throttle (`5.4 m/s` forward), `A/D` rudder steering, live wave bobbing and lake/river altitude tracking (`WorldTopology` + `WorldSimulationCore`), winter surface ice lock (`SurfaceIceCoverage > 0.65` halts rowing in Exploration mode), hard waterfall crest limit (`z >= 98.5f` on Highland Lake), and safe dock/shore exit resolution.
- **Unified Camera Arbiter (`UnifiedCameraSystem.cs`):** Coordinates cleanly with `ValleyCameraDirector` via `IsDirectFollowActive` so `1P`, `3P`, mounted follow, boat follow, Creative fly, World Director Overview, and Cinematic Presentation share one persistent world state with terrain collision clamping and zero double-transform conflicts.
