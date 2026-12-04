# ECHOVERSE — Visual QA Verification Checklist

**Inspection Scope:** Direct visual review of `1920x1080` Editor captures (`Screenshots/RealisticOverhaul/*.png`, `BeforeAfter/*.png`), `ffprobe` validation of 9 MP4 videos (`Screenshots/RealisticOverhaul/Videos/*.mp4`), and `1920x1080` Standalone build captures (`Screenshots/RealisticOverhaul/Standalone/*.png`).

---

## 1. Visual & Functional Verification Matrix

| Category | Representative Deliverable(s) Checked | Initial Issue Found | Resolution & Final Status |
|---|---|---|---|
| Valley Overview & Composition | `01_Overview.png`, `After_01_Overview.png` | Dark dotted grass spots & cyan tributary line clipping | **PASS** — Terrain-following creek bed, balanced trees/hills |
| Alpine Mountain & Cliffs | `02_MountainRange.png`, `10_CliffRocks.png` | `10_CliffRocks` camera clipped hillside on first pass | **PASS** — Re-framed at `(-52, y+4, 152)` showing clear rock strata & lake shore |
| Dense Forest & Foliage | `03_DenseForest.png`, `05_FoliageCloseUp.png`, `06_BarkCloseUp.png` | Backface normal inversion on foliage cards; `2K` bark check | **PASS** — Crisp furrowed bark + sunlit leaf clusters & soft canopy shadows |
| 3D Grass & Meadow | `07_MeadowGrass3D.png`, `18_MeadowWildlife.png` | Backfaces pointed normal down `(0,-1,0)` making tufts black | **PASS** — Forced upward grass lighting normal `(0,1,0)` & brightened `_BaseColor` |
| Wet Soil, Mud & Puddles | `08_DrySoilRoad.png`, `09_WetMudRain.png` | Verified contrast between dry cobble/soil and rain puddles | **PASS** — Specular puddle reflection & darkened wet mud visible |
| Highland Lake & Watercraft | `11_HighlandLake.png`, `13_RiverPierShip.png` | Second `ship_pinnace` overlapped river dock | **PASS** — `ship_pinnace` moored cleanly at lake; wooden `canoe.glb` at river dock |
| Multi-Tier Waterfall & Gorge | `12_WaterfallMultiTier.png` | Multi-rock `Rock_MossSet01` floated on plunge rim slopes | **PASS** — Replaced with deeply embedded single boulders; zero floaters |
| Settlement & Materials | `14_RuralSettlement.png`, `15_BuildingMaterials.png` | Overlapping `modular_fort_01` stone walls clipped left house | **PASS** — Removed colliding fort ruins; clean village + 2K cobble/slate/plaster |
| Wildlife Mesh & Fur Coats | `19_WildlifeCloseUp.png` | Multi-submesh Quaternius `Deer`/`Stag` skipped by `subMeshCount == 1`; shiny coat | **PASS** — Multi-submesh 1-to-4 subdivision smoothed silhouette + matte fur PBR |
| Celebration & Creek Routing | `20_CelebrationPlaza.png` | Earlier topology plateau flattened over NE tributary | **PASS** — Creek routed cleanly west of gazebo plaza |
| Weather & Sky Lighting | `21_OvercastValley.png`, `24_ThunderstormLightning.png`, `25_DenseFogValley.png`, `27_SunriseValley.png`, `28_GoldenHourSunset.png` | Night tributary water reflected daytime IBL too brightly | **PASS** — Luminance-attenuated water IBL + PureSky HDRI atmospheric transitions |
| Midnight Settlement & Outage | `29_MidnightVillage.png` | Whole cottages glowed solid neon yellow from renderer MPB | **PASS** — Restricted `_winMpb` to `"Window"` submesh slots via `SetPropertyBlock(mpb, idx)` |
| Autumn & Winter Snowfields | `31_AutumnForest.png`, `32_WinterSnowfall.png`, `33_WinterSnowRoofs.png` | Grass tufts poked darkly through white snowfields | **PASS** — Added `smoothstep` grass height compression (`0.04`) & snow blend |
| Fire vs Rain Contrast | `35_FireVsRainContrast.png` | Sheltered hearth vs exposed pit contrast verified | **PASS** — Sheltered fire burns in gazebo while exposed pit fades under rain |
| Night Celebration & Lanterns | `37_NightCelebration.png` | Sky lanterns lacked warm emissive glow; sparse bursts | **PASS** — Added `Unlit` warm amber `PaperGlowCore` + `Emit(36)` bursts + aurora |
| UI Presentation Overlay | `38_PresentationMode.png` | Inspector long region title clipped previously | **PASS** — `white-space: normal` CSS fix + crisp HUD overlay capture (`1920x1080`) |
| Standalone Soak Render | `Standalone/Soak_00m.png`, `Soak_03m.png`, `Soak_06m.png`, `Soak_09m.png` | Standalone player rendering parity check across 600s | **PASS** — Crisp shaders, snow, rain, lanterns, and UI overlays in compiled `.exe` |
