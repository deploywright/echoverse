# Echoverse External Asset & Attribution Manifest

This document catalogs every third-party 3D model, texture set, HDRI sky, audio track, sound effect, and package imported into the Echoverse Unity project.

## Redistribution & Licensing Summary

- **Redistributable in repository & builds**: **All** external assets listed below are licensed under **CC0 1.0 Universal** (Public Domain Dedication) or **MIT License**.
- **Paid / Restricted / Store-only assets**: **None** (0 proprietary, paid, or non-redistributable assets were used).
- **Local license files** are preserved inside every vendor folder under `Assets/ThirdParty/*/LICENSE.txt`.

---

## 1. Packages (UPM)

| Package | Version | License / Source | Purpose |
|---|---|---|---|
| `com.unity.render-pipelines.universal` | 17.3.0 | Unity Companion / Official UPM | URP rendering, post-processing (ACES), lights, terrain, custom shaders |
| `com.unity.cloud.gltfast` | 6.21.0 | Apache 2.0 (Unity Official UPM) | Native `.glb`/`.gltf` import with URP PBR materials & embedded AnimationClips |
| `com.unity.ai.navigation` | 2.0.16 | Unity Companion / Official UPM | Runtime NavMesh surface & wildlife navigation |
| `com.unity.inputsystem` | 1.20.1 | Unity Companion / Official UPM | Keyboard & mouse input for camera & world interaction |
| `com.unity.test-framework` | 1.6.0 | Unity Companion / Official UPM | EditMode & PlayMode automated verification suite |

---

## 2. Poly Haven Assets (CC0 1.0 Universal)

Source: `https://polyhaven.com/` — License file: `Assets/ThirdParty/PolyHaven/LICENSE.txt`

### 3D Models & PBR Texture Sets (`Assets/ThirdParty/PolyHaven/Models/`)
- `boulder_01` (`https://polyhaven.com/a/boulder_01`) — Valley boulders & dynamic rockfall chunks
- `rock_07` (`https://polyhaven.com/a/rock_07`) — Stream & cliff rocks
- `rock_face_01` (`https://polyhaven.com/a/rock_face_01`) — Mountain gorge cliff faces
- `rock_face_02` (`https://polyhaven.com/a/rock_face_02`) — Alpine cliff escarpments
- `namaqualand_cliff_01` (`https://polyhaven.com/a/namaqualand_cliff_01`) — High mountain peaks & waterfall ledge cliffs
- `rock_moss_set_01` (`https://polyhaven.com/a/rock_moss_set_01`) — Mossy riverside stones
- `dead_tree_trunk` (`https://polyhaven.com/a/dead_tree_trunk`) — Fallen & dead forest timber
- `dead_tree_trunk_02` (`https://polyhaven.com/a/dead_tree_trunk_02`) — Forest deadwood logs & fuel
- `dry_branches_medium_01` (`https://polyhaven.com/a/dry_branches_medium_01`) — Breakable branch & firewood debris
- `fern_02` (`https://polyhaven.com/a/fern_02`) — Forest understory ferns (alpha composite baked to `Assets/Echoverse/Textures/ThirdPartyFixed/fern_02_rgba.png`)
- `grass_medium_01` (`https://polyhaven.com/a/grass_medium_01`) — Meadow & bank grass tufts
- `shrub_01` (`https://polyhaven.com/a/shrub_01`) — Valley shrubs (alpha composite baked to `Assets/Echoverse/Textures/ThirdPartyFixed/shrub_01_rgba.png`)
- `tree_stump_01` (`https://polyhaven.com/a/tree_stump_01`) — Cleared stumps & fallable-tree base anchors
- `modular_wooden_pier` (`https://polyhaven.com/a/modular_wooden_pier`) — Highland lake & river docks
- `stone_fire_pit` (`https://polyhaven.com/a/stone_fire_pit`) — Campsite fire ring
- `wooden_lantern_01` (`https://polyhaven.com/a/wooden_lantern_01`) — Handheld/camp wooden lanterns
- `wine_barrel_01` (`https://polyhaven.com/a/wine_barrel_01`) — Interactive wooden barrels (settlement & docks)
- `wooden_crate_01` (`https://polyhaven.com/a/wooden_crate_01`) — Interactive wooden cargo crates
- `wooden_bucket_01` (`https://polyhaven.com/a/wooden_bucket_01`) — Well & camp props
- `painted_wooden_bench` (`https://polyhaven.com/a/painted_wooden_bench`) — Settlement & plaza seating

### HDRI Environment Skies (`Assets/ThirdParty/PolyHaven/HDRIs/`)
- `autumn_field_puresky_1k.hdr` (`https://polyhaven.com/a/autumn_field_puresky`) — Clear daytime IBL / ambient reference
- `belfast_sunset_puresky_1k.hdr` (`https://polyhaven.com/a/belfast_sunset_puresky`) — Golden-hour sunrise/sunset sky lighting reference
- `blaubeuren_night_1k.hdr` (`https://polyhaven.com/a/blaubeuren_night`) — Starlit night ambience reference

---

## 3. ambientCG Terrain & Surface PBR Sets (CC0 1.0 Universal)

Source: `https://ambientcg.com/` — License file: `Assets/ThirdParty/AmbientCG/LICENSE.txt`

1K PBR Color/Normal/Roughness/AO sets stored under `Assets/ThirdParty/AmbientCG/`:
- `Grass004` (`https://ambientcg.com/view?id=Grass004`) — Valley meadow & catchment grass
- `Ground037` (`https://ambientcg.com/view?id=Ground037`) — Forest humus & pine needle soil
- `Ground106` (`https://ambientcg.com/view?id=Ground106`) — Wet lowland mud & soaked riverbank earth
- `Gravel023` (`https://ambientcg.com/view?id=Gravel023`) — Valley roads, shorelines & riverbed gravel
- `Rock058` (`https://ambientcg.com/view?id=Rock058`) — Exposed alpine rock & sluice masonry
- `Snow006` (`https://ambientcg.com/view?id=Snow006`) — Dynamic winter & alpine snow accumulation
- `Ice003` (`https://ambientcg.com/view?id=Ice003`) — Frozen lake/river/pond surface ice
- `Asphalt033` (`https://ambientcg.com/view?id=Asphalt033`) — Darkened burned & charred ground overlay
- `Wood049` (`https://ambientcg.com/view?id=Wood049`) — Sluice water gate & structural timber
- `Bark012` (`https://ambientcg.com/view?id=Bark012`) — Tree bark & deadwood surfaces

---

## 4. Quaternius 3D Packs (CC0 1.0 Universal)

Source: `https://quaternius.com/` (public showcase mirror) — License file: `Assets/ThirdParty/Quaternius/LICENSE.txt`

- **Animated Wildlife (`Assets/ThirdParty/Quaternius/Animals/`)**: `Deer.glb`, `Stag.glb`, `Fox.glb`, `Wolf.glb`, `Fish1.glb`, `Fish2.glb`, `Bee.glb`
- **Nature & Seasons (`Assets/ThirdParty/Quaternius/Nature/`)**: `BirchTree_1.glb`, `BirchTree_2.glb`, `BirchTree_Autumn_1.glb`, `BirchTree_Autumn_2.glb`, `BirchTree_Snow_1.glb`, `BirchTree_Snow_2.glb`, `CommonTree_1.glb`, `CommonTree_2.glb`, `CommonTree_Autumn_1.glb`, `CommonTree_Snow_1.glb`, `PineTree_1.glb`, `PineTree_Snow_1.glb`, `Bush_1.glb`, `BushBerries_1.glb`, `Flower_1.glb`, `Flower_2.glb`, `Flower_3.glb`
- **Village Architecture (`Assets/ThirdParty/Quaternius/Village/`)**: `House_1.glb`, `House_2.glb`, `House_3.glb`, `Inn.glb`, `Mill.glb` (with `Mill_Blades` rotor), `Sawmill.glb`, `Bell.glb`, `Bell_Tower.glb`, `Well.glb`, `Gazebo.glb`, `Blacksmith.glb`, `Fence.glb`, `Cart.glb`, `Bench_1.glb`, `Door_Straight.glb`, `Window_1.glb`, `Barrel.glb`, `Crate.glb`
- **Campsite & Waterside Props (`Assets/ThirdParty/Quaternius/Survival/` & `Props/`)**: `Tent.glb`, `Bonfire.glb`, `Bonfire_Fire.glb`, `Raft.glb`, `Dock_Long.glb`, `Dock_Wide.glb`, `Boat.glb`

---

## 5. Kenney 3D Kits (CC0 1.0 Universal)

Source: `https://kenney.nl/` (CC0 public GitHub mirror) — License file: `Assets/ThirdParty/Kenney/LICENSE.txt`

- **Fantasy Town Kit (`Assets/ThirdParty/Kenney/FantasyTown/`)**: `windmill.glb`, `blade.glb`, `watermill.glb`, `wheel.glb`, `wall-wood-door.glb`, `wall-wood-window-shutters.glb`, `fence-gate.glb`, `fence.glb`, `lantern.glb`, `chimney.glb`, `roof-high-gable.glb`, `planks.glb`, `banner-red.glb`, `banner-green.glb`, `Textures/colormap.png`
- **Pirate Kit (`Assets/ThirdParty/Kenney/Pirate/`)**: `boat-row-small.glb`, `flag-high.glb`, `flag-pennant.glb`, `structure-platform-dock.glb`, `Textures/colormap.png`
- **Nature Kit (`Assets/ThirdParty/Kenney/Nature/`)**: `bridge_wood.glb`, `bridge_stone.glb`, `canoe.glb`, `campfire_stones.glb`

---

## 6. SkywolfGameStudios CC0Tree (CC0 1.0 Universal)

Source: `https://github.com/SkywolfGameStudios/CC0Tree` — License file: `Assets/ThirdParty/CC0Tree/LICENSE.txt`

- `Assets/ThirdParty/CC0Tree/SM_Pine_Tree.fbx`
- `Assets/ThirdParty/CC0Tree/SM_Tree_Rounded.fbx`
- `Assets/ThirdParty/CC0Tree/SM_DeadPineTree.fbx` (textured with ambientCG `Bark012` material)

---

## 7. Three.js Animated Bird Models (MIT License)

Source: `https://github.com/mrdoob/three.js/tree/dev/examples/models/gltf` — License file: `Assets/ThirdParty/ThreeJS/LICENSE.txt`

- `Assets/ThirdParty/ThreeJS/Stork.glb`
- `Assets/ThirdParty/ThreeJS/Parrot.glb`
- `Assets/ThirdParty/ThreeJS/Flamingo.glb`

---

## 8. CC0 Audio Tracks & Sound Effects (CC0 1.0 Universal)

License file: `Assets/ThirdParty/CC0Audio/LICENSE.txt`

### Music Tracks (`SoundSafari/CC0-1.0-Music` / `FreePD.com`)
- `Assets/ThirdParty/CC0Audio/Calm_Adding_the_Sun.mp3` — "Adding the Sun" (Calm acoustic reactive track)
- `Assets/ThirdParty/CC0Audio/Epic_Action_Strike.mp3` — "Action Strike" (Epic rhythmic reactive track)
- `Assets/ThirdParty/CC0Audio/Mysterious_Aquarium.mp3` — "Aquarium" (Mysterious ambient reactive track)
- `Assets/ThirdParty/CC0Audio/Celebration_Bavarian_Seascape.mp3` — "Bavarian Seascape" (Celebration reactive track)

### Environmental & Event SFX (`Assets/ThirdParty/CC0Audio/` & `Assets/Echoverse/Audio/Procedural/`)
- `Assets/ThirdParty/CC0Audio/SFX_Bell.mp3` — Bell tower toll / chime event (CC0)
- `Assets/ThirdParty/CC0Audio/SFX_WindChimes.wav` — Wind chimes reactive to wind speed (CC0)
- `Assets/ThirdParty/CC0Audio/SFX_Rain.wav` — Continuous rain ambience (CC0)
- `Assets/ThirdParty/CC0Audio/SFX_Water.wav` — River & waterfall continuous ambience (CC0)
- `Assets/ThirdParty/CC0Audio/SFX_Firework.mp3` — Festival firework launch & burst (CC0)
- `Assets/ThirdParty/CC0Audio/SFX_Wind.wav` — Wikimedia Commons CC0 `Howling wind.ogg` transcoded to 44.1kHz WAV (CC0 1.0)
- `Assets/ThirdParty/CC0Audio/SFX_Thunder.wav` — Wikimedia Commons CC0 `Thunder crack 2B.wav` transcoded to 44.1kHz WAV (CC0 1.0)
- `Assets/ThirdParty/CC0Audio/SFX_FireCrackle.wav` — Wikimedia Commons CC0 `Dry grass burning in open fireplace.ogg` transcoded to 44.1kHz WAV (CC0 1.0)
- `Assets/Echoverse/Audio/Procedural/SFX_Birds.wav` — Project-authored procedural woodland birdsong loop
- `Assets/Echoverse/Audio/Procedural/SFX_ImpactHeavy.wav` — Project-authored procedural rockfall/treefall impact SFX
- `Assets/Echoverse/Audio/Procedural/SFX_WoodCreak.wav` — Project-authored procedural timber/mill creak loop

---

## 9. riverfjs Semi-Realistic Trees (MIT License)

Source: `https://github.com/riverfjs/stylized-tree` — License file: `Assets/ThirdParty/RiverfjsTrees/LICENSE.txt`

- `Assets/ThirdParty/RiverfjsTrees/cedar/` (`trunk.glb`, `trunk_simple.glb`, `spawn.glb`, `leaf.png`) — Hero Alpine Cedar (`Tree_Cedar` + `Tree_Fallable`)
- `Assets/ThirdParty/RiverfjsTrees/stone_pine/` — Alpine Stone Pine (`Tree_StonePine`)
- `Assets/ThirdParty/RiverfjsTrees/cypress/` — Columnar Mountain Cypress (`Tree_Cypress`)
- `Assets/ThirdParty/RiverfjsTrees/holm_oak/` — Broadleaf Valley Holm Oak (`Tree_HolmOak`)
- `Assets/ThirdParty/RiverfjsTrees/plane/` — Broadleaf Spreading Maple/Plane (`Tree_Plane`)
- Note: Replaces deprecated Quaternius cartoon icosphere/cone trees in the active valley scene (`ValleyVegetationController` & `EchoverseValleyBuilder`).

---

## 10. Overhaul Expansion — Poly Haven Foliage, Cliffs & Props (CC0 1.0) + ambientCG Architectural PBR

### Additional Poly Haven CC0 Models (`Assets/ThirdParty/PolyHaven/Models/`)
- Foliage & Ground Cover: `shrub_02`, `shrub_03`, `shrub_04`, `grass_medium_02`, `moss_01`, `nettle_plant`, `dandelion_01`, `flower_gazania`, `flower_ursinia`, `bark_debris_01`, `root_cluster_01`, `tree_stump_02`
- Cliffs & Rocks: `mountainside`, `coastal_cliff_01`, `rock_moss_set_02`, `rock_09`, `stone_01`
- Architecture & Camp Props: `street_lamp_01`, `Lantern_01`, `wooden_picnic_table`, `wooden_crate_02`, `wooden_axe`, `wooden_ladder`

### Additional ambientCG 1K PBR Texture Sets (`Assets/ThirdParty/AmbientCG/`)
- `Planks040` (`https://ambientcg.com/view?id=Planks040`) — Weathered timber bridges, sluice gate, beams & doors
- `Bricks105` (`https://ambientcg.com/view?id=Bricks105`) — Stone bridge piers, sluice masonry & cottage stone plinths
- `RoofingTiles013A` (`https://ambientcg.com/view?id=RoofingTiles013A`) — Terracotta/slate village roof tiles
- `Plaster001` (`https://ambientcg.com/view?id=Plaster001`) — Rustic cottage plaster walls
- `PavingStones150` (`https://ambientcg.com/view?id=PavingStones150`) — Settlement plaza cobbles & bridge decks
- `Rock064` (`https://ambientcg.com/view?id=Rock064`) — Mossy gorge rock, sluice wing walls & river bridge abutments
- `ScatteredLeaves009` (`https://ambientcg.com/view?id=ScatteredLeaves009`) — Forest humus & autumn leaf scatter

---

## 11. Project-Authored Custom Shaders, VFX Textures & Meshes
- `Assets/Echoverse/Shaders/`: `EchoverseValleyTerrain.shader`, `EchoverseValleyWater.shader`, `EchoverseValleySky.shader`
- `Assets/Echoverse/Textures/VFX/`: `VFX_RainStreak.png`, `VFX_SoftMistNoise.png`, `VFX_FireFlame.png`, `VFX_SparkEmber.png`, `VFX_Snowflake.png`, `VFX_AutumnLeaf.png`, `VFX_SplashDroplet.png`, `VFX_FireworkStar.png`
- `Assets/Echoverse/Meshes/`: Analytical Valley Terrain Mesh, Parabolic Multi-Sheet Waterfall Meshes, River & Lake Meshes, Generated Leaf Card Clusters (`Assets/Echoverse/Meshes/Trees/`).
