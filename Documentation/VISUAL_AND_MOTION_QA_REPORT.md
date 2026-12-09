# Echoverse Professional World — Visual & Motion QA Report

**Date:** 2026-12-09 (Round 2 Final Verification)  
**Preserved Pre-Fix Evidence:** `DF-134`..`DF-148`, `DF-157`..`DF-159` (`DevelopmentFootage/02_VisualBugs/`, `03_PhysicsFails/`, `04_AnimationFails/`)  
**Verified Post-Fix Evidence:** `DF-149`..`DF-153`, `DF-156` (79.1s 1080p H.264+AAC gameplay video), `DF-160`..`DF-163` (`DevelopmentFootage/07_Fixes/` & `Screenshots/ProfessionalWorld/Standalone/Soak_01..05.png`)

## 1. Visual Defects Identified & Resolved Through Actual 1080p Inspection
1. **Bare-Stick Conifers & Magenta Material Regressions (`DEF-003`, `DF-143`, `DF-147`, `DF-148`):**
   - Root cause: Low twig retention left bare stick silhouettes, and GLB re-exports broke prefab material slot GUIDs on `Tree_ProFir_A/B` and `Tree_MatureFir_B/C`.
   - Fix: Regenerated `Tree_ProFir_A/B` with scaled canopy cards and extended `FixProFirPrefabMaterials()` + `FixProFirMaterialsInScene()` (`9,585` scene slots + automatic null/Error shader guard) across all four conifer prefabs.
   - Verification: Inspected `DF-160` (`Soak_01_SettlementExplorer.png`) and `DF-153` (`Soak_05_NightDirectorView.png`) — lush evergreen alpine fir silhouettes, zero magenta shaders.
2. **Rowboat Open Stern Transom & Exterior Protruding Ribs (`DEF-011`, `DF-159`):**
   - Root cause: `Scripts/build_professional_assets.py` only capped the thin 2.4cm rim at `u=0` (leaving the U-shaped stern open) and placed straight rib boxes sized to gunwale width at `z=0.01`, poking through the lower hull sides into the water.
   - Fix: Closed the stern transom solidly (outer + inner 3.4cm oak board + top rail cap + bow stem cap), replaced straight rib boxes with 9-point curved interior frame ribs hugging the inner hull profile, clamped all seats/floorboards mathematically inside the inner skin, and added an automated `PROTRUSION_CHECK` (`0 protruding interior vertices` across `316` checked verts).
   - Verification: Inspected `DF-162` (`Soak_03_HighlandLakeBoat.png`) and `DF-163` (`Soak_04_WinterFrozenLake.png`) — watertight clinker hull with closed stern transom and zero exterior rib protrusion.
3. **Horse Recessed Saddle Back-Clipping & Rigid Bar Mane (`DEF-008`, `DF-157`, `DF-158`):**
   - Root cause: `HorseSaddle` sat at `localPosition.y = 1.38f` (below the horse's `1.482m..1.561m` animated back height), and the extruded mane crest formed a uniform stiff vertical bar along the neck.
   - Fix: Softened and organically draped `273` mane crest vertices in Blender 4.4 preserving all bone skin weights, added a contoured leather `SaddlePad` and lifted seat/horn (`+0.024m`) to `EchoverseSaddle_Pro.glb`, and repositioned `HorseSaddle` to `(0, 1.54, 0.02)` (`scale=0.94`) and `RiderSeat` to `(0, 0.72, 0.02)`.
   - Verification: Inspected `DF-160` (`Soak_01`) and `DF-161` (`Soak_02`) — full saddle/pad cleanly above horse back with zero clipping in idle or gallop, and natural draped mane profile.
4. **Isolated High-Contrast Meadow Grass Clumps (`DEF-002`, `DEF-003`, `DF-157`):**
   - Root cause: Overdriven green multipliers created bright neon tufts, while terrain self-shadowing on grass roots placed at `y - 0.05f` caused `UniversalFragmentPBR` to drop direct sunlight and turn desaturated clumps dark blue-slate.
   - Fix: Implemented direct sunlit Lambertian + warm sky-bounced GI + backlit SSS for `isMeadowGrass` in `EchoverseRealisticFoliage.shader`, harmonized blade & root colors with the warm khaki-olive valley floor (`Mat_MeadowGrass3D.mat`), and added organic Perlin swath clustering with wider, softer blades in `ValleyGrassInstancer.cs`.
   - Verification: Inspected `DF-160` (`Soak_01_SettlementExplorer.png`) — meadow grass integrates naturally with the sunlit valley terrain.
5. **Continuous Post-Fix Audio-Muxed 1080p Gameplay Capture (`DEF-019`, `DF-156`):**
   - Recorded `DevelopmentFootage/09_RawGameplay/20261209_135645_GAMEPLAY_ORIGINAL_ProWorldPostFixGameplay_7b77a40.mp4` directly from `Builds/ProfessionalWorld/Echoverse.exe` (`-immersiveSoakTest 75 -recordShowcaseClip`).
   - Verified with `ffprobe`: `1920x1080`, H.264 `30 fps`, AAC `48000 Hz` stereo (`peak=0.2723`), `duration=79.125s`, `179.3 MB`, indexed as `DF-156` (`163/163` archive entries, `missing=0`).

6. **Final Polish — Meadow Soft Cast Shadows, Stern Splash Removal & Upper Gate Boulders (2026-12-09):**
   - `EchoverseRealisticFoliage.shader`: Sampled upward-offset `inputData.shadowCoord` (`y + 0.55m`) with `lerp(0.45h, 1.0h, sun.shadowAttenuation)` so meadow grass receives soft cast shadows under lamp posts/buildings/trees without terrain self-shadow stipple (`Soak_01_SettlementExplorer.png`).
   - `WaterAndWetnessFXSystem.cs`: Set `EmitBoatWake` splash droplet count to `0` and softened oar/foot splash lifetime/size/alpha (`0.025..0.055f`, alpha `0.28`) with linear fade-out (`Soak_03_HighlandLakeBoat.png`).
   - `EchoverseProfessionalWorldBuilder.cs`: Added `DressUpperWaterGateAbutments()` wrapping the masonry wing walls with 6 volumetric non-colliding `Boulder_NamaquaA/B` & `Rock_Moss` formations (`WaterGateAbutmentRock_0..5`).

## 2. Remaining Minor Polish Items (Honest Disclosure)
- **Horse Coat Micro-Sheen (`DEF-008`):** 2K coat/normal/roughness maps are bound cleanly; coat still reads subtly matte under midday direct sun.
- **Waterfall Far Horizon Backdrop (`DEF-004`):** From distant overlook angles, upstream crest masonry silhouette still contrasts cleanly against pine hills.
- **Post-Polish Video Note:** Continuous audio-muxed MP4 `DF-156` (`79.1s`) was recorded prior to the 3 final-polish shader/splash/boulder tweaks; post-polish runtime state is directly verified via the 5 fresh `Soak_01..05.png` captures, `53/53` automated tests, and `606.9s` foreground soak.
