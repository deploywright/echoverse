# Echoverse — Asset Quality Audit & Acquisition Report

## 1. Pre-Overhaul Audit Findings
Inspecting the prior scene & project asset library revealed three concrete visual and technical bottlenecks:
1. **Trees & Shrubs:** `Assets/Echoverse/Meshes/Trees/` relied on procedural `EchoverseRealisticTreeGenerator` trunk cylinders + foliage cards (`Pine_0..2`, `Birch_0..2`, `Oak_0..2`) which still read as synthetic cylinder trunks close-up during ground-level `1P`/`3P` exploration.
2. **Playable Character & Horse Rig:** No rigged outdoor explorer character (`Humanoid` Avatar) or skeletal rideable horse existed anywhere in the project; wildlife used static `Fox.fbx` meshes without skeletal locomotion clips.
3. **Navigation Access:** Highland Lake (`(-15, 128)`, `Y=39.2m`) had steep uncarved surrounding banks with no walkable trail connecting Settlement/Meadow up to the shore or dock.

---

## 2. Candidate Asset Evaluation & Final Selection (Free, Legal, Verified)

| Category | Candidate Sources Checked | Selected Asset(s) | License | Triangle / Technical Quality | Verdict |
|---|---|---|---|---|---|
| **Conifer Trees (Tall & Mid)** | Poly Haven 1K GLTF (`fir_sapling_medium`, `fir_sapling`, `pine_sapling_small`) vs old procedural `EchoverseRealisticTreeGenerator` | `Tree_ConiferTall_A/B/C`, `Tree_FirMid_A/B`, `Tree_PineYoung_A/B` (split & LOD-decimated via Blender 4.4) | **CC0 1.0** | Raw `122k–685k` tris -> cleaned `LOD0` (`11k–28k`), `LOD1` (`3.6k–9.5k`), `LOD2` (`1.1k–2.8k`) with trunk-base pivot `(0,0,0)` | **ADOPTED — Replaced all procedural conifers** |
| **Broadleaf Trees & Bushes** | Poly Haven 1K GLTF (`island_tree_01`, `island_tree_02`, `wild_rooibos_bush`) | `Tree_Broadleaf_A/B`, `Shrub_Valley_A/B` | **CC0 1.0** | Split & LOD-decimated in Blender 4.4 (`LOD0` 24k–26k trees, 3.6k shrubs) with PBR bark/leaf textures packed in GLB | **ADOPTED — Replaced procedural broadleafs & bushes** |
| **Alpine Cliff Formations** | Poly Haven 1K GLTF (`coastal_cliff_02`) | `Rock_AlpineCliff_A` (LOD0/1/2) | **CC0 1.0** | `943k` raw -> `18k / 6.2k / 2.0k` real photogrammetry cliff silhouette | **ADOPTED alongside existing Poly Haven `NamaqualandBoulder`/`Boulder01`/`Rock02`** |
| **Playable Explorer Character** | Quaternius `Male_Ranger.gltf` + Three.js `Soldier.glb` animations | `EchoverseRanger.fbx` (65-bone Humanoid rig + 2K PBR Ranger cloth/leather/skin maps) + `SoldierLocomotion.fbx` (`Idle`, `Walk`, `Run`, `TPose`, custom Blender `Mount_Idle` & `Mount_Ride` poses) | **CC0 1.0** (Quaternius) + **MIT** (Three.js `Soldier`) | Verified in Unity: `Avatar.isValid=True, isHuman=True`; Mecanim Humanoid retargeting connects `SoldierLocomotion` clips cleanly to `EchoverseRanger` | **ADOPTED** |
| **Rideable Horse & Tack** | Three.js `Horse.glb` (`skins: 0` morph-only -> rejected) vs Mesh2Motion `rigs/horse/horse-animations.glb` (`M2M_Horse.glb`) + `Saddle_Simple.glb` | `EchoverseHorse.glb` + `EchoverseSaddle.glb` | **CC0 1.0** | **56-bone armature, 14 real skeletal clips** (`Idle`, `Walk`, `Trot`, `Run`, `Rear`, `Eating`, `Turn_Left`, `Turn_Right`, etc.) + bay chestnut PBR coat + leather saddle & iron stirrups | **ADOPTED** |
| **Living Wildlife** | Khronos `Fox_Khronos.glb` vs static `Fox.fbx` | `Fox_Khronos.glb` (animated skeletal Fox: `Run`, `Survey`, `Walk`) + `Heron` + `Fish` + `Butterflies` + `WhiteStork` (`CC-BY` / `CC0`) | **CC-BY 4.0** / **CC0** | Animated skeletal fox + articulated heron/fish/insects | **ADOPTED** |
| **Boats & Rural Structures** | Existing Poly Haven `RowBoat` (`wooden_boat` CC0), `WaterWheel`, `TimberBarn`, `CountryCottage`, `ForgeBlacksmith`, `BellTower`, `Windmill` | Reused + upgraded `RowBoat` into playable `Boat_PlayableLake` & `Boat_PlayableRiver` with clear seat/helm & timber dock step-up | **CC0 1.0** | Real artist-modeled wood & iron assets grounded in Unity prefabs | **ADOPTED** |
| **Audio SFX (Footsteps, Hooves, Boat, Doors)** | Synthesized clean 44.1kHz mono WAVs (`Scripts/download_immersive_assets.py`) + existing CC0 Valley Ambient/Music tracks | 12 localized gameplay WAVs (`SFX_Step_*`, `SFX_Hoof_*`, `SFX_Horse_Snort`, `SFX_Saddle_Leather`, `SFX_Boat_WaterLap`, `SFX_Door_Creak`) | **Project/CC0** | Zero licensing risk, crisp dry transients layered by ground material & horse gait | **ADOPTED** |

---

## 3. Honest Disclosure of Gaps & Paid Asset Store Upgrade Paths
As required for complete engineering transparency:
- **Large Wild Ungulates / Predators (Deer/Stag, Wolf):** No free CC0 skeletally animated `GLB/FBX` Deer/Stag or Wolf rig of realistic fur fidelity matched our strict runtime verification check without manual external download gates. Existing valley deer/stag/wolf prefabs stay honest and clearly documented; optional commercial upgrade: **Malbers Animal Controller / Polyperfect Realistic Wildlife** on Unity Asset Store.
- **Photorealistic Equine Hair/Mane Grooming:** Mesh2Motion CC0 `EchoverseHorse.glb` provides clean anatomy, 56-bone skeleton, and 14 real skeletal animations; if future production requires card-based hair simulation or high-frequency sweat maps, **Horse Animset Pro (HAP) by Malbers Animations** (~$65 Unity Asset Store) drops cleanly onto Unity Animator workflows.
- **High-Detail Modular Architectural Interiors:** Existing Poly Haven / Quaternius village cottages & mills support exterior framing and hinged doors/shutters; dense enterable tavern interiors would benefit from a dedicated Medieval Village modular interior pack.
