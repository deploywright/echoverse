# ECHOVERSE — Asset Evaluation & Selection Report

## 1. Evaluation Methodology & Weighted Quality Criteria
Every candidate asset category was evaluated against the Echoverse Semi-Realistic Natural Valley Art Direction using weighted criteria:
- **Visual Realism & Surface Detail (35%):** Natural botanical geometry, PBR material depth (NormalGL/AO/Roughness), absence of faceted toy-like shapes.
- **Style Consistency (25%):** Compatibility with Poly Haven photogrammetry rocks/ferns and ambientCG PBR landscape surfaces.
- **Technical Readiness & Performance (20%):** Triangle counts, LOD support, clean UV/normal maps, URP 17 Lit/shader compatibility.
- **Environmental Reactivity (10%):** Support for seasonal tinting, wind sway, rain wetness darkening, emissive night lights, and animated locomotion.
- **Licensing Safety (10%):** Verified permissive CC0 1.0 or MIT License with clear offline attribution.

---

## 2. Trees & Foliage Evaluation

| Candidate Source / Pack | Poly Count / Structure | Strengths | Critical Deficiencies / Verdict | Weighted Score |
|---|---|---|---|---|
| **Quaternius Nature Pack (Old Baseline)** (`BirchTree_*`, `CommonTree_*`, `PineTree_*`, `Bush_1`, `Flower_1..3`) | 200–900 tris; faceted solid icosphere/cone crowns | Fast import, low tri count | **REJECTED / REPLACED** — Visibly cartoonish low-poly icosphere blobs and flat untextured colors clash severely with photogrammetry boulders and PBR soil. | **1.9 / 5.0** |
| **Poly Haven Raw Photogrammetry Trees** (`fir_tree_01`, `pine_tree_01`, `tree_small_02`, `jacaranda_tree`, `fir_sapling`) | `fir_tree_01`: 6,982,937 tris; `tree_small_02`: 2,062,487 tris; `fir_sapling`: 433,021 tris | Photorealistic branches & scans | **REJECTED (Raw Hero Trees)** — 2M–6.9M triangles per tree (475–935 MB glTF binary) exceeds practical runtime forest instancing budgets by >100x without heavy manual Blender decimation. Poly Haven **understory** (`shrub_02`, `grass_medium_02`, `fern_02`, `flower_gazania`, `flower_ursinia`, `dandelion_01`, `nettle_plant`) is kept because individual LOD/variant meshes are game-ready (200–14k tris). | **3.0 / 5.0** *(Trees)* / **4.7 / 5.0** *(Shrubs & Flowers)* |
| **SkywolfGameStudios CC0Tree** (`SM_Pine_Tree.fbx`, `SM_Tree_Rounded.fbx`, `SM_DeadPineTree.fbx`) | 272–930 tris | Lightweight FBX, clean silhouette for deadwood | **PARTIAL KEEP (`SM_DeadPineTree` only)** — `SM_Pine_Tree`/`SM_Tree_Rounded` use solid untextured cone/sphere geometry; `SM_DeadPineTree` + ambientCG `Bark012` PBR normal works well as dead alpine timber. | **2.8 / 5.0** |
| **riverfjs/stylized-tree (SELECTED)** (`cedar`, `stone_pine`, `cypress`, `holm_oak`, `plane`) + Unity Crossed Leaf-Card Scatter & `LODGroup` | `trunk.glb` ~2,800–3,500 tris, `trunk_simple.glb` ~700–850 tris, + botanical photo alpha leaf cards (~1,100–1,500 crossed quads) | **SELECTED** — Branching organic trunks textured with ambientCG `Bark012` NormalGL/AO, genuine herbarium/photo-sourced alpha-clipped foliage cards with two-sided shadow casting, MIT License, smooth Autumn tint & LOD transitions. | **4.6 / 5.0** |

---

## 3. Terrain & Architecture PBR Materials Evaluation

| Candidate | Previous Usage | Overhaul Decision | Notes |
|---|---|---|---|
| **ambientCG 1K PBR (10 existing sets)** (`Grass004`, `Ground037`, `Ground106`, `Gravel023`, `Rock058`, `Snow006`, `Ice003`, `Asphalt033`, `Wood049`, `Bark012`) | Only `_Color.jpg` was sampled; `NormalGL` and `AO` sat unused on disk | **UPGRADED** | Reconfigured NormalGL import types (`NormalMap`) and wired full normal perturbation, triplanar cliff mapping, and cracked Ice normals directly into `EchoverseValleyTerrain.shader` & `EchoverseValleyWater.shader`. |
| **ambientCG 1K PBR (7 newly acquired architectural/floor sets)** (`Planks040`, `Bricks105`, `RoofingTiles013A`, `Plaster001`, `PavingStones150`, `Rock064`, `ScatteredLeaves009`) | None | **SELECTED & INTEGRATED** | Replaced flat plastic glTF village materials (`RoofTiles`, `Wood`, `Plaster`, `Stone`) on all cottages, Inn, Blacksmith, Windmill, Watermill, Bell Tower, custom bridges, and stone sluice dam. |

---

## 4. Structures, Bridges & Mechanical Assets Evaluation

| Asset Category | Replaced Prototype Asset | Selected Overhaul Replacement | Reason |
|---|---|---|---|
| **River Bridges** | `Kenney/Nature/bridge_wood.glb`, `bridge_stone.glb` | Custom multi-part PBR **`Bridge_Stone`** & **`Bridge_Wood`** (`PavingStones150`, `Bricks105`, `Planks040`, `Rock064`) | Kenney bridges were chunky low-poly blocks without abutments or deck plank detail; custom PBR assemblies anchor deep stone piers into riverbanks cleanly. |
| **Water Gate Sluice** | 4 plain Unity primitive cubes (`CreatePrimitivePart`) | Multi-part **Stone Masonry Sluice Dam** (`Bricks105` piers, `Rock064` wing walls, `Planks040`+Iron gate leaf, hoist rods & winch box) | Eliminated obvious placeholder cubes cleanly. |
| **Village Street Lamps** | Thin untextured `Kenney/FantasyTown/lantern.glb` poles | Poly Haven photogrammetry cast-iron **`street_lamp_01.gltf`** + warm `PointLight` + `Lantern_01.gltf` | Realistic scale, iron material contrast, clean silhouette at dawn/night. |
| **Detached Interactive Door/Shutter Walls** | Free-standing `Kenney/FantasyTown/wall-wood-door.glb` & `wall-wood-window-shutters.glb` | **REMOVED FROM SCENE** — replaced with integrated hinged `IntegratedDoorPivot` & `ShutterPivotL` inside cottages/Inn | Eliminated jarring floating square walls standing isolated in village plaza. |
| **Watermill Wheel** | Small `Kenney/FantasyTown/watermill.glb` toy wheel | Full-scale timber & iron spoked **Waterwheel** with angled paddles dipped into the river millrace | Clear mechanical silhouette, realistic water interaction and shadow casting. |

---

## 5. Wildlife Assets Evaluation

| Candidate | Verdict | Evaluation Notes |
|---|---|---|
| OpenGameArt static CC0 deer meshes | **REJECTED** | Unrigged `.blend`/`.3ds` static meshes lack skeleton & gait clips (`Idle`, `Eat`, `Walk`, `Gallop`). |
| Existing rigged **Quaternius Animals** + **ThreeJS Animated Birds** | **UPGRADED & RETAINED** | Genuine multi-state skeletal animation (`Idle`, `Eat`, `Walk`, `Gallop`, `Swim`, `Fly`). Enriched coat PBR roughness & bump response (`Ground037_NormalGL`), increased calibration scale so animals & fish read clearly in overview & close-ups, and fixed terrain normal alignment + damped turns in `WildlifeSimulationController`. |

---

## 6. Environmental Audio & VFX Evaluation
- **Wikimedia Commons CC0 Audio:** Fetched and transcoded `SFX_Wind.wav`, `SFX_Thunder.wav`, `SFX_FireCrackle.wav` cleanly to 44.1kHz mono `.wav`.
- **Procedural Project-Authored SFX (`Assets/Echoverse/Audio/Procedural/`):** Synthesized layered `SFX_Birds.wav`, `SFX_ImpactHeavy.wav`, and `SFX_WoodCreak.wav` directly to avoid external licensing ambiguity or missing loops.
- **VFX Sprites:** Replaced universal single dot `ValleyParticleDot.png` with 8 specialized sprites (`VFX_RainStreak`, `VFX_SoftMistNoise`, `VFX_FireFlame`, `VFX_SparkEmber`, `VFX_Snowflake`, `VFX_AutumnLeaf`, `VFX_SplashDroplet`, `VFX_FireworkStar`) eliminating oversized white circle artifacts across rain, smoke, mist, and fire.
