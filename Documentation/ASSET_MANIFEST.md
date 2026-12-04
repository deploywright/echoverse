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
| `Assets/Echoverse/Art/Immersive/Audio/SFX_*.wav` (12 files) | Synthesized 44.1kHz WAVs (`Scripts/download_immersive_assets.py`) | **CC0 / Project** | Footsteps (`Grass`, `Dirt`, `Wood`, `Snow`, `Water`), Hooves (`Walk`, `Trot`, `Gallop`), `Horse_Snort`, `Saddle_Leather`, `Boat_WaterLap`, `Door_Creak` |

---

## 2. Retained Verified ThirdParty Assets (`Assets/ThirdParty/` & `Assets/Echoverse/Art/External/`)
- **Poly Haven (`CC0 1.0`):** `NamaqualandBoulder`, `Boulder01`, `Rock02`, `RowBoat` (`wooden_boat`), `WoodenBarrel`, `WoodenCrate`, `StoneBridge`, `WoodBridge`, `WaterWheel`, `PineTree`, `DeadTrunk`, 4x 2K PureSky EXR HDRI skyboxes (`kloofendal_43d_clear_puresky_2k`, `meadow_2_2k`, `hansaplatz_2k`, `kloppenheim_02_puresky_2k`).
- **AmbientCG (`CC0 1.0`):** 2K PBR terrain/structure texture sets (`Grass001`, `Ground037`, `Rock020`, `Gravel022`, `Snow004`, `Ice003`, `Wood049`, `Bricks075A`).
- **Quaternius / Kenney (`CC0 1.0` / `CC-BY`):** Rural village structures (`BellTower`, `CountryCottage`, `ForgeBlacksmith`, `TimberBarn`, `InnLodge`, `Gazebo`, `Windmill`), `WhiteStork`, `Heron`, `Fish`, `Butterflies`, `TreeStump`, lanterns, carts, campfire props.
