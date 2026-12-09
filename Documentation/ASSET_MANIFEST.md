# Echoverse — Complete Asset Manifest

All active assets verified in Unity 6000.3.29f1 (`URP 17.3.0`) with clean licenses and runtime provenance.

---

## 1. Newly Acquired & Blender-Prepared Immersive Assets (`Assets/Echoverse/Art/Immersive/`)

### Playable Explorer & Locomotion
| Asset Path | Source / Attribution | License | Details |
|---|---|---|---|
| `Assets/Echoverse/Art/Immersive/Characters/EchoverseRanger.fbx` | Quaternius `Male_Ranger.gltf` (Blender 4.4 exported FBX) | **CC0 1.0** | 65-bone Humanoid rig (`Avatar.isValid=True, isHuman=True`), 9 mesh renderers |
| `Assets/Echoverse/Art/Immersive/Characters/SoldierLocomotion.fbx` | Three.js `Soldier.glb` + custom Blender Mount poses | **MIT** | Humanoid rig + 6 clips (`Character\|Idle`, `Walk`, `Run`, `TPose`, `Mount_Idle`, `Mount_Ride`) |
| `Assets/Echoverse/Art/Immersive/Characters/T_Ranger_*.png`, `T_Regular_Male_*.png` | Quaternius PBR textures | **CC0 1.0** | BaseColor, Normal, ORM, Roughness PNG maps for explicit URP/Lit materials |

### Rideable Horse & Tack
| Asset Path | Source / Attribution | License | Details |
|---|---|---|---|
| `Assets/Echoverse/Art/Immersive/Horse/EchoverseHorse.glb` | Mesh2Motion `horse-animations.glb` (Blender 4.4 coat shader export) | **CC0 1.0** | 56-bone armature, **14 skeletal animations** (`Idle`, `Walk`, `Trot`, `Run`, `Rear`, `Eating`, `Turn_Left`, `Turn_Right`, `Kick`, `Head_But`, `Sleep`, `Death`, `lay_to_idle`, `Rest_Pose`) |
| `Assets/Echoverse/Art/Immersive/Horse/EchoverseSaddle.glb` | Mesh2Motion `Saddle_Simple.glb` | **CC0 1.0** | Multi-part saddle seat, skirt, jockey seat, horn, leather & iron stirrups |

### Real Photogrammetry Poly Haven Multi-LOD Trees, Shrubs & Cliff (`TreesLOD/` & `RocksLOD/`)
| Asset Path | Source Asset | License | LOD Triangle Budget (`LOD0 / LOD1 / LOD2`) | Height (`m`) |
|---|---|---|---|---|
| `Assets/Echoverse/Art/Immersive/TreesLOD/Tree_ConiferTall_A.glb` | Poly Haven `fir_sapling_medium` (`_a`) | **CC0 1.0** | `27,999 / 9,500 / 2,800` | `11.5m` |
| `Assets/Echoverse/Art/Immersive/TreesLOD/Tree_ConiferTall_B.glb` | Poly Haven `fir_sapling_medium` (`_b`) | **CC0 1.0** | `28,000 / 9,500 / 2,800` | `13.0m` |
| `Assets/Echoverse/Art/Immersive/TreesLOD/Tree_ConiferTall_C.glb` | Poly Haven `fir_sapling_medium` (`_c`) | **CC0 1.0** | `24,000 / 8,000 / 2,400` | `10.2m` |
| `Assets/Echoverse/Art/Immersive/TreesLOD/Tree_FirMid_A.glb` | Poly Haven `fir_sapling` (`_a`) | **CC0 1.0** | `14,000 / 4,800 / 1,400` | `5.8m` |
| `Assets/Echoverse/Art/Immersive/TreesLOD/Tree_FirMid_B.glb` | Poly Haven `fir_sapling` (`_b`) | **CC0 1.0** | `14,000 / 4,800 / 1,400` | `6.4m` |
| `Assets/Echoverse/Art/Immersive/TreesLOD/Tree_PineYoung_A.glb` | Poly Haven `pine_sapling_small` (`_a`) | **CC0 1.0** | `11,000 / 3,600 / 1,100` | `4.2m` |
| `Assets/Echoverse/Art/Immersive/TreesLOD/Tree_PineYoung_B.glb` | Poly Haven `pine_sapling_small` (`_b`) | **CC0 1.0** | `11,000 / 3,600 / 1,100` | `4.8m` |
| `Assets/Echoverse/Art/Immersive/TreesLOD/Tree_Broadleaf_A.glb` | Poly Haven `island_tree_01` | **CC0 1.0** | `26,000 / 8,800 / 6,397` | `8.8m` |
| `Assets/Echoverse/Art/Immersive/TreesLOD/Tree_Broadleaf_B.glb` | Poly Haven `island_tree_02` | **CC0 1.0** | `24,000 / 8,200 / ~2,400` | `7.6m` |
| `Assets/Echoverse/Art/Immersive/TreesLOD/Shrub_Valley_A.glb` | Poly Haven `wild_rooibos_bush` (`_a`) | **CC0 1.0** | `3,600 / 1,200 / 420` | `1.35m` |
| `Assets/Echoverse/Art/Immersive/TreesLOD/Shrub_Valley_B.glb` | Poly Haven `wild_rooibos_bush` (`_b`) | **CC0 1.0** | `3,599 / 1,200 / 420` | `1.55m` |
| `Assets/Echoverse/Art/Immersive/RocksLOD/Rock_AlpineCliff_A.glb` | Poly Haven `coastal_cliff_02` | **CC0 1.0** | `17,999 / 6,199 / 3,773` | `10.5m` |

### Wildlife & Gameplay Audio
| Asset Path | Source / Attribution | License | Details |
|---|---|---|---|
| `Assets/Echoverse/Art/Immersive/Wildlife/Fox_Khronos.glb` | KhronosGroup glTF-Sample-Assets | **CC-BY 4.0** | Skeletal animated fox (`Run`, `Survey`, `Walk`) |
| `Assets/Echoverse/Art/Immersive/Audio/RealSFX/*.wav` (12 files) | Wikimedia Commons (`Gravity Sound`, `Cascade de Syratu`, `jackthemurray`, `Songbirds`, `Six_Horses_Galloping_By`, PD/CC0 field recordings) | **CC0 / PD / CC-BY 4.0** | Real recorded birds, night crickets, waterfall cascade, flowing stream, forest wind, gravel/grass footsteps, water splash, horse hooves & whinny, wooden creak, heavy thunder/rock impact |
| `Assets/Echoverse/Art/Immersive/Audio/SFX_*.wav` (12 files) | Legacy fallback audio clips | **CC0 / Project** | Wood bridge step, snow crunch, horse snort, saddle leather, boat lap fallbacks |

---

## 1B. Gate 1–2 Realistic Living World Upgrades (`Assets/Echoverse/Art/LivingWorld/LODs/` & `Assets/ThirdParty/PolyHaven/`)
| Asset Path | Source Asset | License | LOD Triangle Budget (`LOD0 / LOD1 / LOD2`) | Notes |
|---|---|---|---|---|
| `Assets/Echoverse/Art/LivingWorld/LODs/Tree_MatureFir_B.glb` | Poly Haven `fir_tree_01` (`_b_LOD0`) | **CC0 1.0** | `18,000 / 6,200 / 4,702` (from `2.30M`) | Mature `16.5m` alpine fir |
| `Assets/Echoverse/Art/LivingWorld/LODs/Tree_MatureFir_C.glb` | Poly Haven `fir_tree_01` (`_c_LOD0`) | **CC0 1.0** | `16,000 / 5,500 / 3,633` (from `505k`) | Mature `15.0m` alpine fir |
| `Assets/Echoverse/Art/LivingWorld/LODs/Tree_MatureValley_A.glb` | Poly Haven `tree_small_02` | **CC0 1.0** | `16,000 / 5,500 / 1,900` (from `2.06M`) | `7.8m` multi-branch valley tree |
| `Assets/Echoverse/Art/LivingWorld/LODs/Tree_MatureBroadleaf_A.glb` | Poly Haven `jacaranda_tree` | **CC0 1.0** | `68,674 / 57,728 / 57,386` (from `3.86M`) | Mature `12.0m` spreading broadleaf landmark tree |
| `Assets/Echoverse/Art/LivingWorld/LODs/Rock_WaterfallCliff_A.glb` | Poly Haven `coastal_cliff_04` | **CC0 1.0** | `16,000 / 5,499 / 1,799` (from `1.54M`) | `12.0m` rugged granite waterfall gorge cliff |
| `Assets/Echoverse/Art/LivingWorld/LODs/Rock_GorgeWall_A.glb` | Poly Haven `coastal_cliff_01` | **CC0 1.0** | `13,999 / 4,800 / 1,599` (from `461k`) | `11.0m` canyon rock wall |
| `Assets/Echoverse/Art/LivingWorld/LODs/Shrub_SearsiaLOD.glb` | Poly Haven `searsia_lucida` (`_a`) | **CC0 1.0** | `2,400 / 860 / 860` (from `377k` raw!) | Resolves Gate 0 58M-tri understory bottleneck |
| `Assets/Echoverse/Art/LivingWorld/LODs/Shrub_ForestLOD.glb`, `Shrub_LowLOD.glb`, `DeadTrunk_A_LOD.glb`, `DeadTrunk_B_LOD.glb`, `TreeStump_A_LOD.glb`, `TreeStump_B_LOD.glb` | Poly Haven `shrub_01`, `shrub_04`, `dead_tree_trunk`, `dead_tree_trunk_02`, `tree_stump_01/02` | **CC0 1.0** | `1,800–2,400 / 620–860 / 220–733` | Multi-LOD forest floor shrubs, fallen deadwood, and stumps |
| `Assets/ThirdParty/PolyHaven/Models/barrel_03/` | Poly Haven `barrel_03` | **CC0 1.0** | `1,473` tris (`0.93m`) | Oak coopered barrel (replaced red `Barrel_01`) |
| `Assets/ThirdParty/PolyHaven/Textures/{forest_leaves_02,brown_mud_leaves_01,dry_river_pebbles}` | Poly Haven 2K Terrain PBR Sets | **CC0 1.0** | `2048x2048` JPG (Diffuse, NormalGL, Roughness) | Ground forest needle/leaf floor & muddy leaf litter |
| `Assets/Echoverse/Art/External/Characters/M2MAnimations/*.glb` (14 files) | Mesh2Motion `static/assets/human/animations` | **CC0 1.0** | `idle-subtle`, `walk-relaxed`, `jog`, `sprint`, `crouch-*`, `jump-*`, `mount-idle`, `driving`, `interact` | Staged for Ranger skeletal pipeline |

---

## 2. Retained Verified ThirdParty Assets (`Assets/ThirdParty/` & `Assets/Echoverse/Art/External/`)
- **Poly Haven (`CC0 1.0`):** `NamaqualandBoulder`, `Boulder01`, `Rock02`, `RowBoat` (`wooden_boat`), `WoodenBarrel`, `WoodenCrate`, `StoneBridge`, `WoodBridge`, `WaterWheel`, `PineTree`, `DeadTrunk`, 4x 2K PureSky EXR HDRI skyboxes (`kloofendal_43d_clear_puresky_2k`, `meadow_2_2k`, `hansaplatz_2k`, `kloppenheim_02_puresky_2k`).
- **AmbientCG (`CC0 1.0`):** 2K PBR terrain/structure texture sets (`Grass001`, `Ground037`, `Rock020`, `Gravel022`, `Snow004`, `Ice003`, `Wood049`, `Bricks075A`).
- **Quaternius / Kenney (`CC0 1.0` / `CC-BY`):** Rural village structures (`BellTower`, `CountryCottage`, `ForgeBlacksmith`, `TimberBarn`, `InnLodge`, `Gazebo`, `Windmill`), `WhiteStork`, `Heron`, `Fish`, `Butterflies`, `TreeStump`, lanterns, carts, campfire props.

## Professional World benchmark intake — 2026-12-05

| Asset | Author and license | Intake and intended usage |
|---|---|---|
| [Fern 02](https://polyhaven.com/a/fern_02) | Rico Rob, [CC0 1.0](https://polyhaven.com/license) | `Assets/ThirdParty/PolyHaven/Benchmark/fern_02/`. glTF, binary mesh and three 1K maps, 1,146,361 bytes. Four variants for damp understory. |
| [Rock Moss Set 02](https://polyhaven.com/a/rock_moss_set_02) | Kless Gyzen, [CC0 1.0](https://polyhaven.com/license) | `Assets/ThirdParty/PolyHaven/Benchmark/rock_moss_set_02/`. glTF, binary mesh and three 1K maps, 1,942,240 bytes. Seven variants for rock groupings near the creek banks. |

The downloaded files match the publisher API file sizes and MD5 hashes. The imported source files are unmodified. CC0 permits source redistribution and video use without mandatory attribution.

### Forest materials comparison

| Asset | Source and license | Use and changes |
|---|---|---|
| `Benchmark/fir_canopy_single` | [Fir Tree 01, Poly Haven](https://polyhaven.com/a/fir_tree_01), CC0 | Extracted specimen C from the source glTF. Retained the original mesh topology and combined the published twig diffuse and alpha maps into an RGBA cutout. Used for a limited number of foreground trees. |
| `Benchmark/grass_medium_01` | [Grass Medium 01, Poly Haven](https://polyhaven.com/a/grass_medium_01), CC0 | Imported the original 1K glTF model and its material maps. The benchmark chooses individual variants for ground cover. |

Both asset directories are under `Assets/ThirdParty/PolyHaven`. The foreground trees are a visual comparison. Their runtime rendering cost remains unmeasured.

### Terrain source provenance

`Assets/Echoverse/ArtBenchmark/Source/TetonFoothills3DEP.bytes` contains 513 × 513 little-endian float32 elevations in meters. Source is the public-domain USGS 3DEP elevation image service, WGS84 request bounds -110.9200, 43.7390, -110.8890, 43.7614, output EPSG:32612. The export used bilinear interpolation. Rows were reversed from the GeoTIFF order for Unity's south-to-north terrain indexing. The imported study preserves the measured terrain proportions and subtracts a 2,115 m vertical datum for local scene placement. [USGS 3DEP](https://www.usgs.gov/3d-elevation-program/about-3dep-products-services)

### Outdoor character comparison asset & Professional World Hero Assets (`Assets/Echoverse/Art/Professional/`, Updated 2026-12-09)

`Assets/ThirdParty/Grab3D/Hiker/HikerRigged.glb` (SHA-256 `1235034c1d7224aeba9a51fe528bf80a19cd37ba67a8897a4a07d8781b96fbb1`, CC0 1.0) was integrated via `Scripts/build_professional_assets.py` (Blender 4.4) into the canonical Professional World hero pipeline:

| Asset Path | Source / Pipeline | License | Technical Details |
|---|---|---|---|
| `Assets/Echoverse/Art/Professional/Characters/EchoverseHiker.glb` | Grab3D `HikerRigged.glb` decimated & animation-authored in Blender 4.4 (`Scripts/build_professional_assets.py`) | **CC0 1.0** | ~28k tris skinned single-mesh explorer, 2K unpacked PBR maps (`T_Hiker_BaseColor/Normal/Roughness/AO.png`), 10 NLA clips (`Idle`, `Walk`, `Run`, `Crouch_Idle`, `Crouch_Walk`, `Jump`, `Mount_Idle`, `Mount_Ride`, `Boat_Sit_Idle`, `Boat_Row`), matte URP Lit `Mat_Hiker_Outfit.mat`. |
| `Assets/Echoverse/Art/Professional/Characters/EchoverseHorse_Pro.glb` | Mesh2Motion `EchoverseHorse.glb` smoothed (`Subsurf 1`), SmartUV-baked 2K coat/normal/roughness (`T_Horse_*.png`), draped mane crest | **CC0 1.0** | 20,484 tris, 56-bone armature, 14 skeletal clips; `273` mane crest vertices softened & organically draped to remove rigid bar silhouette; front & hind hoof ground-snap IK in `HorseController.cs`. |
| `Assets/Echoverse/Art/Professional/Characters/EchoverseSaddle_Pro.glb` | Mesh2Motion `EchoverseSaddle.glb` + sculpted contoured `SaddlePad` & lifted seat tree | **CC0 1.0** | Clean UVs, contoured saddle blanket, lifted seat/horn (`+0.024m`) mounted at `localPosition=(0, 1.54, 0.02)`, `scale=0.94` with `RiderSeat=(0, 0.72, 0.02)` — zero back-mesh clipping in idle or gallop. |
| `Assets/Echoverse/Art/Professional/Characters/EchoverseBridle_Pro.glb` | Sculpted Blender 4.4 browband, noseband, cheekstraps, iron snaffle bit rings & dual reins | **CC0 1.0** | Fitted flush to horse head/muzzle; bound to `Mat_HorseSaddle.mat` and `Arch_Iron_Mat.mat`. |
| `Assets/Echoverse/Art/Professional/Props/EchoverseRowboat.glb` | Parametric Blender 4.4 clinker-planked wooden rowboat with closed watertight stern transom, bow cap, curved interior oak ribs, fitted benches/floorboards & pivoted `Oar_Left`/`Oar_Right` | **CC0 1.0** | 735-poly watertight hull (`PROTRUSION_CHECK: 0 protruding interior vertices`), iron U-rowlocks, animated oars, URP `Mat_RowboatWood.mat` / `Mat_RowboatOak.mat`. |
| `Assets/Echoverse/Art/Professional/Trees/Tree_ProFir_{A,B}_LOD{0,1,2}.glb` | Poly Haven `fir_tree_01` (`fir_canopy_single.gltf`) island-preserving twig LODs | **CC0 1.0** | 3-tier LODs (`Tree_ProFir_A.prefab`, `Tree_ProFir_B.prefab`) with intact scaled twig cards and URP `fir_tree_01_*_URP.mat` (`Echoverse/RealisticFoliage`). |
| `Assets/Echoverse/Meshes/Valley/Pro/ValleyTerrain_{SW,SE,NW,NE}.asset` | `EchoverseProfessionalWorldBuilder.cs` 4-quadrant `513x513` stitched USGS relief meshes + `ValleyControlMap_Pro.png` (`2048x2048`) | **Project / CC0** | `1025x1025` effective grid across `900m x 900m` (`0.879m` spacing), plus `WaterfallCascade_Pro.asset` and `TributaryRibbon_Pro.asset`. |
