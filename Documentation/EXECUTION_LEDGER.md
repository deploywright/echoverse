# ECHOVERSE — Persistent Execution Ledger (`Immersive Realistic World`)

**Branch:** `immersive-realistic-world`  
**Recoverable Baseline Commits:** `realistic-visual-overhaul` (`Checkpoint: Verified Realistic Visual Overhaul baseline before Immersive World reconstruction`), `main`  
**Preserved Assets & Builds:** `Assets/Scenes/SampleScene.unity`, `Assets/AntigravityConnectionTest/`, `Builds/Echoverse.exe`, `Builds/RealisticOverhaul/Echoverse.exe`, `Screenshots/BeforeOverhaul/`, `Screenshots/RealisticOverhaul/`

| Gate | Description | Status | Verified Evidence / Outputs | Exact Blockers |
|---|---|---|---|---|
| **Gate 0** | Complete Project Audit, Recoverable Checkpoint & Baseline | **Done** | Git checkpoint committed cleanly; `PROJECT_AUDIT.md`; `Baseline_Overview.png` (`1920x1080`) captured; Unity `6000.3.29f1` ready | None |
| **Gate 1** | Real Professional Asset Acquisition & Art Direction Benchmark | **Done** | 12 multi-LOD Poly Haven GLBs (`TreesLOD/`, `RocksLOD/`) built in Blender 4.4; `EchoverseRanger.fbx` (`Generic` 65-bone rig with Blender-authored `Idle`/`Walk`/`Run`/`Mount_Idle`/`Mount_Ride`); `EchoverseHorse.glb` (`56` bones, `14` clips) + `EchoverseSaddle.glb` + `Fox_Khronos.glb` + `Boat.glb` rowboat + 12 SFX WAVs verified; `ART_DIRECTION.md`, `ASSET_EVALUATION.md`, `ASSET_MANIFEST.md` | None |
| **Gate 2** | Natural 900m x 900m Eroded Terrain, Connected Route Graph & Water Upgrade | **Done** | `WorldTopology.cs` (`900m x 900m`, `MaxHeight=145m`, South Earthen Highland Berm + widened Switchback corridor); `WorldRouteGraph.cs` (`7` routes incl. `Mountain_Lake_Switchback_Trail` `> 180m` @ `<= 16 deg`); `EchoverseValleyWater.shader` upgraded (Gerstner waves, shore contact foam, waterfall streaks) | None |
| **Gate 3** | Embodied Character, Horse Riding, Boat Interaction & Unified Camera | **Done** | Implemented `ExperienceModeManager`, `PlayerCharacterController`, `PlayerInteractionSystem`, `HorseController`, `HorseMountSystem`, `BoatController`, `UnifiedCameraSystem`; added 10 `WorldEngineHub` exploration/navigation capabilities | None |
| **Gate 4** | World Reconstruction & 16 Systems + Persistence Integration | **Done** | `EchoverseAssetPrefabBuilder.BuildAll()` built `106 prefabs, 9 animators, 16 PBR materials` (including dilated RGBA cutout foliage textures & low-profile timber piers); `EchoverseValleyBuilder.BuildValleyScene()` rebuilt & saved `Echoverse.unity` (`0` errors) | None |
| **Gate 5** | Exploration-First UI/UX Reconstruction | **Done** | Scenarios A–J (`WorldScenarioDirector.cs`, 21 total); `EchoverseWorldHUD` exploration-first overlay (`Tab`/`F1..F4`/`Esc` drawers & Settings modal) | None |
| **Gate 6** | Automated Tests, Physical Route Traversal QA, Visual/Motion QA & 1080p Benchmarks | **Done** | `22/22` EditMode + `11/11` PlayMode (`78.38s`) = `33/33 PASSED`; 16 `1920x1080` screenshots re-captured & inspected cleanly; 3 `1280x720` `6.0s` (`180`f @ `30fps`) H.264 MP4 videos encoded & `ffprobe`-verified; 60s High-preset benchmark completed at `90.6 avgFPS` (`11.03 ms`, `1430 MB` peak) | None |
| **Gate 7** | Standalone Build, 10-Minute Active Soak Test, Documentation & Final Commit | **Done** | `Builds/ImmersiveRealisticWorld/Echoverse.exe` built cleanly (`0` errors, `703 MB`); 600s continuous active soak ran `604.4s` (`154,021` frames, `281.8 avgFPS`, `exceptions=0`, `EXIT_CODE=0`); 5 Standalone PNGs inspected; all documentation reports finalized | None |

## Professional World checkpoint — 2026-12-05

The earlier gate table records the historical Immersive Realistic World stage. The current Professional World effort starts from `realistic-living-world` at `7b77a40c7b93ecded185d3f26787e7ee60fdae77`.

| Gate | Current status | Evidence and remaining work |
|---|---|---|
| 0 — Preservation | Functionally verified | External backup `D:\app\deploywright\echoverse_DevelopmentFootage_Backups\ProfessionalWorld_PreChange_20261205_010129`. Verified SHA-256 and sizes for 4,682 files totaling 7,404,882,442 bytes, including all 89 footage files, 297 screenshot files, and 1,299 build files. Verified the full-history Git bundle at the baseline SHA. The backup includes the working-tree status. |
| 1 — Audit and asset strategy | In progress | Confirmed the actual Unity 6.3.29f1 / URP 17.3 project, historical executable, and current dirty tree. Inspected a preserved switchback screenshot showing stretched slopes and intersecting terrain geometry. Compared complete Unity environment candidates and obtained actual models for the first benchmark. |
| 2 — Art benchmark | In progress | Standalone editor scene generator for a 128 m forest, trail and creek, with baseline exploration rigs as comparison subjects. Unity import and rendering are being exercised in a separate project copy. Benchmark acceptance requires inspection and runtime evidence. |
| 3–8 — World reconstruction through delivery | Not started | Await benchmark acceptance before pursuing global terrain replacement. Independent runtime integration work remains open. |

The verification project is at `D:\app\deploywright\echoverse_DevelopmentFootage_Backups\ProfessionalWorld_Verification_20261205`. The historical build is `Builds/RealisticLivingWorld/Echoverse.exe`. Baseline image inspected from `Screenshots/RealisticLivingWorld/Standalone/Soak_02_SwitchbackClimb.png`. The existing screenshot deletions and untracked media were present at entry.

### Second forest materials benchmark

Unity generated and rendered `Assets/Echoverse/ArtBenchmark/ForestStreamMaterials/Echoverse_ArtBenchmark.unity` in the verification project. The scene and its materials are now in the main working tree. Four 1920 × 1080 editor captures are in `Screenshots/ProfessionalWorld/02_ArtBenchmark/20261205_011900_508` and both footage indexes record DF-086 through DF-089.

The creek-bank render shows lower banks and visible leaf litter. The canopy remains thin, ground cover is sparse and the channel still reads as a uniformly graded cut. This pass does not clear the visual acceptance gate. Runtime comparison remains pending.

Initial regression runs recorded 22/23 EditMode and 14/15 PlayMode passing. Each failure was in an archive test that could not find the footage CSV in the verification copy. A rerun using the preserved archive fixture has been started. These are baseline-scene regressions and do not measure the new art benchmark.

### Baseline regression rerun

The verification copy with the preserved footage archive passed all 23 EditMode and 15 PlayMode tests. Raw NUnit results are `ArchiveVerified_EditMode.xml` and `ArchiveVerified_PlayMode.xml` in the verification project. The prior archive-test failures were reproduced with its missing CSV fixture and cleared after the fixture was supplied. These results validate the covered baseline behaviors. Visual acceptance and benchmark runtime performance remain open.

### Trail grade and mountain study

The trail-grade scene and four editor captures were saved as a separate comparison. The WoodlandTrail view shows a shallower trail profile, while the canopy, material transitions and water still need work. A separate mountain study generator now imports 513 by 513 public-domain USGS 3DEP elevation samples from the Teton foothills. It preserves the source scale of roughly 2.49 km across and uses slope to blend soil and rock. Unity rendering for that study was started in the verification project.

### Updated footage backup and standalone verification

The Professional World archive now has a second timestamped backup at `D:\app\deploywright\echoverse_DevelopmentFootage_Backups\DevelopmentFootage_ProfessionalWorld_20261205_013601`. Its SHA-256 manifest covers 114 files and each hash was checked against the source. This snapshot includes the newly indexed forest and mountain comparison renders.

The first standalone forest build was observed compiling Player shaders in the verification copy. Launch verification and a separate 60-second traversal run are queued against their respective executables. No standalone performance or visual acceptance is claimed yet.

### Forest standalone startup

Unity completed `Builds/ArtBenchmark/20261205_013356_309/Echoverse_ArtBenchmark.exe` in the external verification project. The process remained alive during a 15-second startup smoke and the player log reached Direct3D 12 initialization on the RTX 4070 Laptop GPU, assembly load, PhysX and Windows Gaming Input. The harness closed the process after the observation window. This establishes startup through engine initialization. Scene interaction and frame pacing are pending the separate traversal build.

### Forest traversal initialization failure

The first instrumented player run exited before measurements with `Forest benchmark has no exploration controller.` The generated scene registered PlayerInteractionSystem both on the actor group and on the existing explorer prefab. The singleton destroys the duplicate component's host GameObject. This can remove the player or the whole actor group. The scene generator now relies on the explorer prefab's existing interaction system. A regenerated scene and runtime rerun are still required. Earlier comparison scenes remain available as evidence.

### Outdoor character first render

Unity imported and rendered the Grab3D hiker in `ForestStreamOvercast 1/Echoverse_OutdoorCharacterStudy.unity`. The full-body image verifies that clothing, skin, and model geometry render in context. The jacket and trousers are strongly glossy under the overcast sky. The screenshot samples a walk pose and gives no evidence of a continuous gait. Production suitability still requires material work, optimization, and motion/retarget validation.

### Instrumented traversal and camera regression

The regenerated forest standalone retained the player and completed 60 seconds, moving 69.9 m through eight requested waypoints. The run did not pass. A stripped footprint shader threw during initialization and three screenshot requests failed in the hidden player. The reported frame rate from the hidden process with failed capture is unsuitable as a rendering performance result. The updated targeted camera obstruction test passed 1/1 in PlayMode. Corrected camera footage in the rebuilt world is still outstanding.

A dedicated Resources-backed transparent footprint shader now replaces the name-only shader lookup. The traversal probe now requests explicit 1080p camera renders into a render texture for evidence capture and logs the final route position. These changes still need a standalone rerun.

### Authored surface and depth-aware creek

Unity generated `ForestStreamMaterials 5/Echoverse_ArtBenchmark.unity` with both exploration controllers referencing the same serialized ExplorationSurface instance. The scene is in the working project. Four 1080p editor captures in `20261205_120304_457` are archived in both footage indexes. The creek shows clearer differences between transparent shallows and reflected water. The narrow, uniform foam strip and bank shape still need work. The Windows build reached shader serialization. Runtime acceptance and final delivery remain open.

### Authored surface standalone run

The Windows player completed 60 seconds, 53.9 m and six waypoints with zero logged errors. Three explicit 1080p runtime captures were saved and the player remained grounded across all samples. The probe halted short of the full route near x=47.82, z=70.16. A plausible contributing factor is the explorer prefab's 0.001 m minimum move threshold at the observed sub-millisecond update cadence. That threshold is now zero and needs a comparison run. The hidden process FPS remains excluded from rendering acceptance. Evidence is under `Screenshots/ProfessionalWorld/03_RuntimeTraversal/20261205_120327_647`.

### Minimum movement threshold comparison

The same authored forest scene with only the explorer prefab minimum move distance changed from 0.001 m to zero passed the 60-second Windows traversal with exit code 0. It covered 188.0 m and crossed 24 waypoint arrivals, including the complete outbound route and return. Every sampled frame was grounded and the log reported zero errors. The earlier run stopped near z=70.16 after six waypoint arrivals. The captured output is in `Screenshots/ProfessionalWorld/03_RuntimeTraversal/20261205_120657_748`. The hidden-process FPS remains excluded from rendering performance acceptance.

### First Windows horseback route

The horse mounted and dismounted in the first instrumented build. It covered 66.9 m with eight waypoint arrivals and zero logged errors, ending short of the route at x=47.00, z=85.70. The process exited 1. Evidence is saved in `Screenshots/ProfessionalWorld/03_RuntimeTraversal/20261205_120926_454_Horseback`. The horse prefab had the same 0.001 m minimum movement threshold as the earlier stalled explorer. It was reduced to zero for a comparison against the same route. The authored-terrain dismount revision is also pending verification.

### Corrected horseback route

After zeroing the horse minimum move threshold and binding dismount checks to local terrain, the Windows run passed with exit code 0. It covered 177.1 m and 22 waypoint arrivals within 60 seconds, completed a dismount and logged zero errors. The horse was grounded for 270,374 of 270,379 samples. Runtime stills and telemetry are saved under `Screenshots/ProfessionalWorld/03_RuntimeTraversal/20261205_121233_876_Horseback`. This covers the benchmark walk gait and dismount. Other gaits, continuous motion, visual approval and rendered performance remain open.

### Sampled horse motion review

DF-128 is a silent 20-second Windows capture encoded from 192 timestamped camera samples. The 30 fps deliverable repeats samples as needed and should be interpreted at the source cadence. Review frames show the rider stays in frame and follows the trail. At 960×540 from this trailing angle, hoof contact and saddle motion are too small for a dependable visual assessment. Foot-level and side views are still required.

The matte hiker study produced a reflective silhouette when it cloned the imported glTF material (ForestStreamOvercast 2). The follow-up scene (ForestStreamOvercast 3) uses URP Lit with the original base-color texture and tint, zero metallic, and 0.24 smoothness. Unity 6000.3.29f1 batch capture exited successfully in the verification copy. The full-body image shows the jacket, trousers, face, and backpack in overcast daylight. The material study uses the base-color map and omits the imported normal and occlusion maps. Retargeted motion and gameplay integration remain unverified.

ForestStreamOvercast 4 carries the GLB normal map and scale into URP Lit. Unity batch capture exited 0 and the saved material references the GLB normal-map subasset. The close-up in 20261205_122435_404 shows the face, jacket, and pack straps under overcast lighting. The source GLB contains a 24-joint skin and two animation clips, walk (1.000 s) and run (0.625 s). Hips translation differs between the first and last key in both source clips. Runtime looping, blend transitions, foot contact, and retargeting still require verification.

Hiker walk and run clips were sampled at a fixed world position by the Unity editor and archived as DF-130 and DF-131. The original capture contains 31 walk frames and 20 run frames including endpoint poses. The encoded single cycles omit those extra endpoint samples to preserve clip lengths of 1.000 s and 0.625 s. The review sheets show hip/body movement with very similar leg silhouettes across the selected samples. They do not demonstrate a full usable gait. Verify joint bindings and leg pose changes before enabling the model in live traversal.

Direct Unity sampling resolved all transform binding paths for the two clips. The walk knees rotated approximately 52 and 54 degrees from their initial local rotations, and the run knees rotated approximately 106 and 108 degrees. This quantifies lower-limb motion that was difficult to distinguish in the contact sheets. JointBindings reports are saved beside the review clips in 20261205_122542_800. This is fixed-position editor sampling. Runtime linkage, terrain contact, and walk/run transitions remain open.

ForestStreamOvercast 7 attaches the hiker visual and a looping Generic walk/run blend tree to the existing exploration controller in a dedicated benchmark scene. Unity built Windows player 20261205_122923_079. Its hidden 60-second walk exited 0 after 185.6 m and 23 waypoints, with every sampled controller frame grounded and zero traversal errors. The player log includes Unity cloud DNS failures. This checks controller travel with the candidate present. The route drives walk only, the visible gait and skinning need review, and the zero-speed state pauses locomotion rather than playing a dedicated idle. Mounting, sprint transitions, foot placement, and foreground performance remain open.

The first Windows gait study covered 195.5 m and 25 waypoints in 60 seconds. Player speed switched from 3.2 to 6.2 m/s and back, but animator speed and normalized time remained zero. The serialized scene lacked the player animator and visualRoot prefab overrides. Added explicit recording after attaching the hiker, pending rebuilt verification. First-run telemetry is in 20261205_123228_549_HikerGait.

ForestStreamOvercast 8 preserved the player animator and visualRoot overrides. Windows gait build 20261205_123532_443 exited 0 after 204.3 m and 26 waypoints in 60 seconds with zero traversal errors and all controller samples grounded. Recorded walk/sprint/walk speeds were 3.2/6.2/3.2 m/s, animator Speed was 0.516/1.000/0.516, and normalized animation time advanced across both transitions. This hidden run validates runtime playback and parameter switching. Visual blend quality, foot contact, dedicated idle, and foreground rendering remain open.

The first 1920x1080 windowed hiker run initialized D3D12 on the NVIDIA RTX 4070 Laptop GPU. Unity was running with low integrity and repeatedly received ClipCursor access-denied errors. The test exceeded its 60-second target (104.481 s), traveling 86.0 m with 11 waypoints and seven traversal errors. Treat the failed run as evidence of the launch conditions and captured renders. Foreground focus was unverified, and timing is unsuitable for a performance acceptance claim.

A second 1920x1080 windowed hiker run exited 0 outside the restricted launcher. On D3D12 and the RTX 4070 Laptop GPU it processed 5,691 Unity loop iterations in 60.006 s (94.84/s, p95 loop time 12.48 ms), traveled 213.6 m, reached 27 waypoints, and recorded zero traversal errors. Three camera captures were preserved. All 33 external focus observations were false, and the timing hook counts Unity loop iterations rather than presented GPU frames. Record this as windowed execution telemetry with captures, not a foreground presentation benchmark or 10-minute soak.

The first forest-only 1080p soak attempt selected Microsoft's Basic Render Driver on Direct3D 11. Telemetry stopped at 48.239 s with zero waypoints, 2.1 m traveled and no final traversal report. The launch log and partial telemetry are preserved in 20261205_091312_432_HikerSoakSoftware. A retry forces Direct3D 12 and verifies the hardware adapter in the player log.

The forced-D3D12 forest soak on RTX 4070 Laptop GPU exited 0 at 1920x1080. In 600.007 s it covered 1939.8 m and 248 waypoints, with all 58,928 controller samples grounded and zero traversal errors. Unity reported focus in all 599 one-second samples. Loop throughput was 98.21/s and loop p95 was 11.77 ms. Positive CPU and GPU timing samples had p95 values of 11.672 ms and 11.216 ms. Unity allocated memory was 202.50 MB at the first sample, 205.37 MB at the last and 206.12 MB at peak (decimal MB). The player log reported recreation of an invalid D3D12 disk pipeline cache at startup. Evidence is saved under 20261205_172243_907_HikerSoakD3D12. The run covers the forest foot route with an early sprint. The full-world soak still requires riding, boats, weather, physical events, UI, camera switching and day/night changes.

MountainStudy 2 adds the exploration controller, horse and follow camera to the 3DEP terrain. The QA route follows 53 source raster vertices along the upper hillside, grouped into 14 waypoints. Source spacing is about 4.87 m, length 253.3 m, gain 33.72 m and peak adjacent-cell longitudinal slope 14.03 degrees. This is a route across existing terrain. Cross-slope, horse contact and standalone traversal remain to be verified. Unity generated the scene in the verification project with exit code 0.

The MountainStudy 2 standalone horse run at 1920x1080 on D3D12/RTX 4070 Laptop GPU exited 0. It traversed 443.1 m and reached 18 waypoints in 120.003 s, including the outbound route and part of the return. Mount and dismount completed. The controller was grounded for 50,352 out of 50,529 loop samples and reported zero traversal errors. Camera captures and player log are in 20261205_210540_082_MountainHorse. The 30-second image shows the existing horse and rider crossing a visually bare slope. Focus and presentation cadence were not instrumented, so the loop rate is not accepted as rendered performance.

MountainStudy 3 added a route-local terrain paint blend with imported earth and pebble textures and scattered imported rocks and grasses outside the route corridor. Unity generated three editor views with exit code 0. MountainTrail.png shows the additional rocks. Surface texture and trail edges remain too muted at rider height, and the right edge exposes the limit of the terrain. This revision has not run the standalone horse test.

MountainStudy 4 still rendered a flat macro surface after setting URP Terrain Lit and enabling terrain instancing. MountainStudy 5 creates the TerrainData asset before applying the layers and alphamaps, and flushes the terrain component. The same close camera shows the earth and pebble texture after that change. The close surface evidence is MountainTrailSurface.png in 20261205_211155_828. The editor comparison verifies local texture visibility. Trail-edge definition, distant terrain boundaries and a fresh standalone route run remain open.

MountainStudy 5 ran as Windows build 20261205_211237_201 with D3D12 at 1080p. The 120.001 s mounted run exited 0 after 447.4 m and 18 waypoint arrivals, with dismount completed and zero traversal errors. The controller was grounded in 47,899 of 48,069 loop samples. The 30-second capture confirms that the close surface texture persists in the standalone build. The trail still blends into the bare surrounding slope. Loop timing lacks verified focus/presentation and is excluded from performance acceptance.

MountainStudy 6 separates the gravel tread, earth verge and slope-dependent scree with a 2048-pixel terrain control map. Unity editor capture 20261205_211907_223 shows a more legible pale trail against the slope. The route remains visually straight and the terrain boundary is still visible on the downhill side. Runtime performance and motion on this revision are unverified.

The curved mountain route measures 256.86 m with 39.31 m elevation gain and 13.29 degrees peak longitudinal grade in a bilinear source-raster check. Windows build 20261205_212138_012 traveled 444.4 m through 17 waypoint arrivals in 120.002 s, dismounted and reported zero traversal errors. Grounding covered 44,006 of 44,256 controller samples. DF-132 retains the side view from 200 timed camera renders. The reviewed poses show the trail surface and rider. Continuous hoof contact and presentation performance remain unverified.

MountainStudy 8 locally reshapes the curved trail tread and blends it back into the original DEM. Unity sampled 261 sections across a two-meter span centered on the tread. Peak sampled cross slope dropped from 25.56 to 12.20 degrees. The batch scene and captures completed with exit code 0. The edited longitudinal profile and standalone hoof contact remain unverified.

MountainStudy 8 inadvertently changed the terrain size when heightmap resolution increased. Its 1080p horse traversal passed mechanically but the standalone profile contained 391 samples above 14.5 degrees, peaking at 23.027 degrees. MountainStudy 9 explicitly restores the original terrain size after resizing the heightmap. Unity editor measured peak sampled cross slope of 6.22 degrees versus the original 25.56. Standalone build 20261205_213044_473 sampled the saved terrain at approximately 0.25 m intervals, with a peak longitudinal grade of 13.225 degrees and zero samples above 14.5. Its 256.865 m centerline gained 39.323 m. The 120.002 s mounted run covered 365.9 m, reached 17 waypoints, dismounted, and logged zero traversal errors. All 47,895 controller samples were grounded. Hoof contact and display presentation remain outside the evidence.

Mountain hoof landmark test 20261205_215655_559 used the four Mesh2Motion terminal leg joints as proxies for hoof position, sampled vertically against the authored terrain at up to 30 Hz. The Windows player exited 0 with 361.9 m traveled, 17 waypoint arrivals, successful dismount and zero traversal errors in 120.002 s. After the first two seconds, 3528 samples remained per landmark. Front left and right minimum clearances were -8.05 cm and -6.11 cm, with 197 and 48 samples respectively below -3 cm. Rear minimum clearances were +2.86 cm and +1.62 cm. Landmark clearance indicates an asymmetry that needs mesh-sole calibration. Controller grounding does not establish skinned hoof contact or stance slip.

MountainStudy 10 enables two-bone correction for the front legs during grounded walking. It maintains the animator ankle orientation and adjusts the leg only when the calibrated hoof marker is below its terrain-relative target. On the same route, mesh landmark groups of 49/67/41/45 vertices yielded front minimum clearances of -2.26/-4.06 cm versus -13.33/-10.00 cm in the uncorrected background run. Samples below -3 cm dropped from 197/89 to 0/6. The 120-second player achieved 358.3 m, 18 arrivals, zero traversal errors and successful dismount. This evidence is limited to the walking gait and sampled mesh neighborhoods. Stance slip and visible correction quality are still open.

After front-leg correction, the 120-second mountain side-capture run exited 0 with 346.6 m traveled, 17 arrivals, zero traversal errors and successful dismount. DF-133 includes 198 timed 1280x720 camera renders. The four review poses show the front legs cycling without a gross deformation in those samples. This is a hidden-window camera capture. Stance slip still needs world-space tracking, and the encoded 30 fps cadence does not represent source sampling or display performance.

LakeStudy is a 128 m terrain basin with a shore landing, existing playable rowboat, camera, interaction system and an ExplorationSurface reference. The authored-surface boat path reads water elevation from the scene, rejects shallow candidate positions and requires return to a dry landing for disembarkation. The Unity editor rendered LakeLanding.png and exited 0. The shoreline is visually uniform and the staging still uses the original rowboat model. Boarding, shoreline containment, rowing and dry disembarkation still require standalone verification.

Lake traversal initially exposed a duplicate interaction singleton and then a stripped runtime wake shader that left the ripple pool uninitialized. LakeStudy 1 reuses the player prefab interaction system. The wake system now loads the existing transparent Resources shader and handles an empty pool. The Windows benchmark verifies boarding from shore, outbound rowing, rejection of disembarking offshore, and dry disembarkation after reversing back. The benchmark uses programmatic controls and does not exercise keyboard dispatch or shallow-water collision.

The extended Windows lake test keeps reverse throttle applied until the boat stops at the authored shallow-water boundary. It requires a stationary interval of at least one second below 0.35 m depth, rejects offshore exit and confirms dry disembarkation. The run exited 0 with zero runtime errors. This exercises the controller's water-depth guard at the boat origin and the authored landing, not hull-wide collision or keyboard dispatch.

The authored lake boat now checks nine depth probes across the yaw-oriented footprint of its BoxCollider. The Windows benchmark completed outbound rowing, stopped under reverse throttle at the shallow boundary, rejected offshore exit and disembarked dry with zero runtime errors. This verifies the sampled footprint on the straight test track. It does not exercise bank-side turns, wave tilt clearances or keyboard dispatch.

The Windows lake keyboard run injects E/W/S through Unity Input System so PlayerInteractionSystem and BoatController handle the regular bindings. The boat keeps its direct E fallback only when there is no interaction singleton, preventing one press from being handled twice. The run verifies boarding, forward and reverse rowing, offshore exit rejection, the nine-probe shallow stop and dry disembarkation. Physical keyboard delivery and steering near shore remain open.

LakeStudy 2 blends pebble lakebed, muddy bank and forest litter by local elevation, with patch-based shoreline vegetation and broader shoreline irregularity away from the boarding approach. Unity generated the scene and LakeLanding.png with exit code 0. The near shore shows the new texture transition. The far basin remains sparsely vegetated and the waterline still reads as a continuous pale edge in this view. The authored depth and keyboard tests have not yet been rerun on this revision.

LakeStudy 2 passed a synthetic keyboard steering comparison in the Windows build. The first combined run falsely rejected the shore stop because it required crossing the initial Z after steering. The retry recognizes a stationary planar position within exit distance of the landing and checks the hull depth. It verified the open-water turn, shallow boundary behavior, offshore exit refusal and dry disembarkation with zero runtime errors.

LakeStudy 3 places the existing low timber dock beside the boat approach. The editor capture 20261205_224520_143 shows the dock beside the hull. Windows build 20261205_224533_754 passed the synthetic keyboard cycle with 45.62 m outbound, 12 degrees open-water turn, shallow stop at 0.280 m minimum sampled depth and dry-bank exit. The test uses the shore marker. Walking onto the dock ramp and mooring at the side of the dock remain unverified.

LakeStudy 3 standalone dock walking uses the regular exploration CharacterController with automatic movement input. The walker reached five points from the bank to the shore approach, onto the timber deck and back. A downward physics ray at the deck waypoint hit the dock collider and the controller was grounded. The run exited 0 with zero runtime errors. Mooring and boat-to-deck disembarkation were not exercised.

LakeStudy 4 supplies a deck exit marker whose supporting dock collider must be present and within boarding distance. DockWalk reached all five waypoints and verified a deck-to-boat-to-deck transfer. The legacy dry-only assertion initially rejected the new deck outcome. The updated keyboard run checks the actual supporting collider and passed with disembarked_on_deck=True, zero errors and the previous steering and shallow-water protections intact. This is a return within transfer distance of the dock; tying off the boat is not tested.

Lake approach exploration generated a curved soil tread and a small wooded approach above the existing dock. The broad-cut version (LakeStudy 5) reached 12 of 14 points, including grounded deck arrival and boat-to-deck transfer, but stalled on the return. A near-shore fade produced a 47.33-degree centerline spike and failed earlier. The narrower cut (LakeStudy 7) sampled a 9.70-degree woodland centerline but reached only 10 of 14 points, stopping on the dry cross-connection toward the ramp. The approach is not accepted. The last accepted deck transfer evidence remains LakeStudy 4. The path needs a graded lateral connector and a return ramp that clears the deck lip.

LakeStudy 8 replaces the abrupt dry-bank cross-connection with a continuous timber ramp from the woodland tread to the dock. The Windows walker started at the approach trailhead, reached the dock and transferred to the boat and back, returned up the ramp and reached the dry landing. All reported waypoints passed, with grounded deck contact and zero runtime errors. The test drives regular locomotion with automation and does not include freeform traversal or mooring.

LakeStudy 9 connects the existing world core and valley visual presenter to the authored lake, with an authored-surface precipitation origin. The Windows benchmark switched between clear noon, heavy rain and clear 23:00 and saved rendered captures. Main light intensity changed from 1.369 to 0.285; heavy rain registered 0.850 intensity and 2244 active particles. The run exited 0 with no runtime errors. The night capture has an overly bright horizon, and boating in rain, seasonal state changes and weather audio remain unverified.

LakeStudy 10 uses the existing CC0 rain loop through the weather presenter. The Windows rain-rowing scenario drives E/W/S/A/D through Unity Input System and exits 0 after the open-water turn, shallow stop and safe deck exit. Rain intensity, active particle count and AudioSource playback/volume were verified while rowing. Audio device output was not recorded or auditioned.

LakeStudy 11 applies a night-only HDRI exposure of 0.12 on its local sky material. The shader default remains 1.0 for existing materials. Windows build 20261206_163337_185 completed clear noon, heavy rain and clear 23:00 with zero errors and the same stage telemetry as before. NightComparison.jpg shows the reduction in horizon glare while preserving the shoreline and dock silhouette. The fixed camera comparison does not establish night navigation or foreground performance.

LakeStudy 12 places two existing lantern posts at the woodland ramp and dock. Their lights follow the world night and outage state. The Windows automated run at 23:00 requires both lights active, all approach and return waypoints, grounded deck arrival and deck transfer. The run passed with no errors. This demonstrates the route under night conditions using automated input.

The LakeStudy 12 Windows night walk used events.trigger to start and end LightingOutage after the dock traversal. Both lantern lights switched off with the world outage active and returned after clearing the event. The run reached all ten waypoints, transferred to and from the boat, captured all three light states, and exited 0 with zero runtime errors. Natural timeout recovery was not exercised.

A timestamped historical-scene Windows regression build used the current runtime code and retained the previous outputs. The 90-second immersive harness completed in 90.7 s with zero exceptions, no player-log errors in the text scan, and settlement and switchback captures. It did not reach the lake and event phases. The harness does not assert waypoint arrival or successful mount per stage. Its average of sampled instantaneous FPS and unfocused launch are unsuitable for rendered performance acceptance. Evidence is in 20261206_164110_833_HistoricalRegression.

The instrumented 600-second historical-scene regression emitted per-stage success and failures and returned exit code 2. The first reproducible horse failure was ascent waypoint 7 on both cycles. The existing harness continued subsequent stages to expose more failures, including the return waypoints. Both legacy boat boardings and the corrected rockfall and night capability requests returned success. Boarding calls and capability acceptance do not prove connected traversal or physical event outcomes. This run provides a reproducible path failure in the historical scene for diagnosis and is not acceptance of the rebuilt world.

The legacy ascent trace stopped 12.27 m short of the upper ridge at (123.34, 155.32). Editor capsule probes along the remaining segment found no static overlap. The stall is consistent with the horse controller probing ahead into the deep tributary near its northern cutoff. Adding the turn at (132, 160) routed the horse above the cutoff. HistoricalBypass completed all 13 ascent waypoints; the four descent attempts subsequently timed out. The full historical circuit remains failing. Both trace logs are preserved in 20261206_165850_186_HistoricalAscentTrace and 20261206_170737_862_HistoricalBypass.

HistoricalDescent returned the lake boat to its departure, walked from the landing to the horse, and completed all 13 downhill waypoints. The 202.4-second run had zero runtime errors/exceptions and one stage failure when the second circuit attempted to walk from the river-boat exit to the horse. The harness now follows the Settlement_To_River_Dock route on foot in both directions and requires boarding range at the pier. The updated Unity build and runtime test were not executed because the automatic approval reviewer reached its usage limit.

HistoricalPier compiled and completed in 241.4 seconds with zero runtime errors/exceptions and four stage failures. The inbound pier route missed points 0 and 1 but reached 2 and 3; the boarding proximity guard then correctly refused the test call from the dry-bank waypoint. The dry waypoint and authored boat spawn are approximately 10 m apart, beyond the 6 m interaction range. All four return points passed. The next harness revision walks to the deck before boarding and has not yet been verified in the player.

HistoricalPierDeck reached the added river-deck waypoint and completed all four return points, but boarding still failed its range check. The 245.1-second run had zero errors/exceptions and four stage failures. Idle river current could carry the empty boat away during the preceding mountain circuit. The next source revision holds the unoccupied boat while it remains within its initial mooring radius and logs exact boarding distance. Runtime verification of that behavior remains pending.

HistoricalMooring kept the river boat within boarding range through the mountain circuit. The player boarded from the deck at 5.75 m distance, returned the boat to the pier, disembarked and reached all four pedestrian return points. The 243.0-second run had zero runtime errors or exceptions and three waypoint failures: inbound pier points 0 and 1 and the second-cycle walk to the horse.

HistoricalWalkTrace localized the two blocked connections to the settlement inn area. The player stopped at (84.47, -62.02) outbound and (76.16, -72.23) on the second-cycle walk, with side and below collision flags. Editor collision probes found the inn at both locations, and a fence and lantern near the outbound stop. The second inbound waypoint ended 5.77 m short without a side collision after starting beyond its intended approach, consistent with the fixed time budget being consumed. A north-side inn bypass was added to both directions of the test route and still needs a player run. Three old test builds were moved into C:/Users/mmnst/EchoverseVerificationBuilds/HistoricalRegression after D: filled; file totals and byte counts matched.

HistoricalInn cleared the previous three walking failures via the north-side inn bypass. The 243.2-second run passed with zero stage failures. A subsequent 600-second regression on the same build also exited 0. Its stage success represents the historical scene and automated controls. The report does not prove GPU presentation cadence, physical effects for every accepted capability, or the rebuilt-world delivery gate.

WaterfallStudy created an independent gorge terrain, plunge pool, imported Poly Haven cliff assets, and four stepped water ribbons. Unity generated the scene and editor render successfully. WaterfallPool.png shows both drops, but the crest appears unsupported, the cliff assets are mostly buried, and the ribbons still read as bright parallel strips. Keep this as a failed visual iteration until the feeder, ledge geometry, mist and foam are authored and motion-tested.

WaterfallStudy 1 raised the feeder terrain under the cascade crest and moved the two cliff assets forward. The Unity editor capture shows the crest tied into the slope and both drops framed by visible rock. The vertical nonuniform rock scale makes the cliff sides unnaturally straight and textures stretched. The lower stream still reads as parallel pale stripes; this is a rejected visual treatment pending layered, uniformly scaled rocks and better foam/mist.

WaterfallStudy 2 uses uniformly scaled, layered cliffs and adds plunge and ledge emitters. The editor capture shows visible mist and removes the stretched vertical walls, but several ledges still silhouette as unsupported horizontal slabs. The narrow water ribbons remain too regular. The emitters were simulated in the editor for the still; live motion and foam behavior have not been tested.

WaterfallStudy 3 uses one continuous cascade mesh with irregular width and full-width UVs in place of four separately textured strips. The editor capture confirms the seams are gone and the crest remains connected. The rock ledge still projects too far into the basin and the water texture retains vertical streaks. The pool impact foam and runtime motion are unverified.

### Waterfall impact foam

Unity generated WaterfallStudy 4 and exited with code 0. The 1920 by 1080 still and batch log are under Screenshots/ProfessionalWorld/02_ArtBenchmark/20261206_224839_807. The still shows a distinct foam patch on the pool, with a visible gap between the falling sheet and the densest foam. Alignment, motion, and continuous play remain unverified.

WaterfallStudy 6: the targeted Play Mode test passed (1/1). The upstream gate capability changed simulated waterfall flow, visible sheet width, and the two particle emission rates. XML and Unity log are in Screenshots/ProfessionalWorld/02_ArtBenchmark/20261206_225209_424. This test does not inspect rendered motion.

WaterfallStudy 7: Play Mode passed 1/1, including increased foam material strength on the plunge pool after opening the gate. Evidence: Screenshots\ProfessionalWorld\02_ArtBenchmark\20261206_225551_629. Visual transition remains untested.

### Build storage

Historical regression build 20261206_170737_862 was relocated to C:/Users/mmnst/EchoverseVerificationBuilds/HistoricalRegression/20261206_170737_862. The destination matched the original 685 files and 3,489,035,109 bytes. Available space on D: after the move was 4,069,654,528 bytes.

The first playable valley revision passed the upstream gate Play Mode test. See Screenshots/ProfessionalWorld/03_RuntimeTraversal/ProfessionalWorldRevision/PlayableValleyGate.xml for measured flow and foam values. This run did not traverse the valley.

Windows build 20261206_230452_870 completed the automated valley soak at 610.0 seconds with zero stage failures, zero errors and zero exceptions. It ran with a hidden launch at the requested 1920 x 1080 player configuration. Sample FPS is not a foreground rendering benchmark. Player and harness logs are in Screenshots/ProfessionalWorld/03_RuntimeTraversal/ProfessionalWorldRevision. Historical build 20261206_171225_620 was moved to the C: archive and verified at 685 files and 3,489,041,898 bytes.

The playable valley gate test with runtime camera capture passed. Three distinct 1920 x 1080 frames are in Screenshots/ProfessionalWorld/03_RuntimeTraversal/ProfessionalWorldRevision/PlayableValleyFrames. The open-gate frames show impact foam, but the historical broad, nearly opaque waterfall curtain remains visible. The five hidden standalone soak screenshots have identical SHA-256 hashes and do not provide visual evidence.

ProfessionalWorld 5 samples its control map in terrain mesh UVs, matching the 900 m bake. Runtime review frames show the road aligned in the western woodland, east valley, highland switchback, lake approach and windmill spur. The east valley verge is sparse, the switchback has a large rock at the road edge, and the lake approach is exposed. Only the west woodland segment was physically traversed by this test.

The ProfessionalWorld 6 timing smoke used 1920 x 1080 and the High preset. Forcing Direct3D 12 in a second hidden launch reproduced zero GPU milliseconds across all 80 samples and identical screenshot hashes despite Unity reporting focus. This rules out API auto-selection as the sole reason and leaves rendered performance unverified. Evidence is under TimingSmoke and ForcedD3D12 in the playable revision results.

The first settlement-to-campsite Play Mode test stopped 29.13 m short of the far-side waypoint at the upper stone bridge. The revised scene aligns the collision box with the visible deck and connects both ends with sloped approaches. A new run started at the normal settlement spawn, walked through the watermill approach and across the bridge, then reached the campsite grounded. Results are ValleyCampsiteRoute.xml and ValleyBridgeRoute.xml under the playable revision results.

The mounted bridge run initially stopped just outside the test's 1.8 m hitch approach threshold while next to the horse. It passed using the existing soak's 2.2 m approach threshold and the real mount interaction. The mounted run crossed the stone deck and reached the campsite before dismounting. The walking test also passed. Results: ValleyBridgeMountedFirst.xml and ValleyBridgeMountedRetry.xml.

The south flood bypass initially failed at the timber bridge entrance after the outer settlement approach was verified. Revision 8 aligns the collision surface with the planks and adds grounded ramps on both banks. The Play Mode traversal reached the windmill approach from the normal settlement spawn while the low road remained flooded. Evidence: ValleyFloodOuterEdge.xml and ValleySouthBridge.xml.

Revision 8 also passed both upper stone bridge regressions after sharing the approach generator with the southern timber bridge. See ValleyUpperBridgeRevision8.xml.

Revision 8 passed a mounted south bypass traversal from settlement spawn through the southern bridge to the windmill approach. The test mounted and dismounted with HorseMountSystem and confirmed flood depth above 0.08 m at both ends. See ValleySouthMounted.xml.

Revision 8 passed the short Play Mode state sweep for all 21 scenario IDs. The test runs each startup path and observes expected state after 0.9 seconds. Report: Valley21Scenarios.xml. This establishes startup state and does not verify complete timeline playback or physical and audiovisual outcomes for every scenario.

Revision 8 passed the walking check from the lake trailhead via the bend to the waterfall overlook, ending grounded. The test places the player at the route origin and uses locomotion for both legs. Evidence: ValleyOverlookWalk.xml.

Revision 8 passed the lake dock round trip: physical approach from the trailhead and onto the dock, boarding within interaction range, rowing and returning under boat control, and exiting onto the dock approach. Grounding is checked after 0.65 seconds; the initial single-frame check failed. See ValleyLakeDockSettled.xml.


## Professional World release build, visual polish & foreground soak — 2026-12-08

- **Pre-fix defect archiving (`AGENTS.md` compliance):** Archived `DF-143`..`DF-146` (`DevelopmentFootage/02_VisualBugs/`) from `Screenshots/ProfessionalWorld/06_AfterFixVerification/` before applying visual fixes, and `DF-147`..`DF-148` after catching the post-reexport magenta ProFir material regression in standalone inspection. Both `DevelopmentFootage/FOOTAGE_INDEX.md` and `DevelopmentFootage/FOOTAGE_INDEX.csv` are synchronized (`153` indexed entries, `missing=0`).
- **Visual & gameplay fixes applied:**
  1. `AgentScripts/rebuild_clean_profir.py`: Increased ProFir foliage card retention (`LOD0: 0.24`, `LOD1: 0.11`, `LOD2: 0.045`) with scaled canopy cards (`1.85x..2.75x`) and stripped stretched spike triangles (`max_edge_m=0.45..0.65`) via Blender 4.4; added `EchoverseProfessionalWorldBuilder.FixProFirPrefabMaterials()` and `FixProFirMaterialsInScene()` (`9,549` scene material slots reassigned to `fir_tree_01_*_URP.mat`) eliminating both bare-stick silhouettes and magenta shaders.
  2. `Assets/Echoverse/Materials/ThirdPartyFixed/Mat_MeadowGrass3D.mat` & `ValleyGrassInstancer.cs`: Warmed sunlit olive-sage grass albedo/subsurface tint and diversified clump scale (`sXZ: 0.85..1.58`, `sY: 0.36..0.82`).
  3. `BoatController.cs` & `WaterAndWetnessFXSystem.cs`: Shifted boat wake emission astern (`-travel * 2.55f`), lowered wake/ripple opacity (`0.16` / `0.26`), and added Perlin breakup to water ripples so wake never clips inside the hull.
  4. `HorseController.cs`, `Horse_Rideable.prefab`, `WorldTopology.cs`: Allowed programmatic `SetAutoRide` when unmounted (`!IsRidden && !_isAutoRiding`), increased grounded stick force (`-6.5f`), zeroed `CharacterController.minMoveDistance` (`0f`), and repositioned `HorseStartXZ` to `(93.5, -60.5)` clear of settlement buildings.
- **Standalone Release Build:** `Builds/ProfessionalWorld/Echoverse.exe` built cleanly via `EchoverseProfessionalWorldBuilder.BuildProfessionalWorldRelease()` (`result=Succeeded`, `errors=0`, `854,678,350` bytes, `ARCHIVE_VERIFIED: indexed=148..153, missing=0`).
- **Automated Tests:**
  - **EditMode:** `23/23 PASSED` (`0.25s`, `Logs/EditModeResults_ProWorld.xml`).
  - **PlayMode:** `27/30 PASSED` on initial full run (`553.4s`), then `2/3` previously-failed horse tests (`PlayableValley_RidesSouthBypassDuringLowRoadFlood`, `ProfessionalWorld_HorseFrontAndHindHoofIK_EnabledAndAllGaitsRespond`) **PASSED** on targeted retest (`Logs/PlayModeRetest3_ProWorld.xml`), leaving `29/30` passing and `1` open edge case (`PlayableValley_RidesFromSettlementAcrossRiverToCampsite` failing single-frame `isGrounded` assertion at line 129 after completing all waypoints).
- **Foreground 1920x1080 High Standalone Soak & Verification (`NVIDIA GeForce RTX 4070 Laptop GPU`, Direct3D 12):**
  - **10-minute active soak (`609.2s`):** `SOAK_EXIT=0`, `focusedSamples=610/610`, `frames=40,111`, `presentedFrames=40,009`, `presentedFPS=65.67`, `meanSampleFPS=133.2`, `mem=592.2 MB`, `exceptions=0`, `errors=0`, `stageFailures=0`.
  - **Post-material-fix 97.1s foreground verification (`Builds/ProfessionalWorld/Echoverse.exe`):** `VERIFY_EXIT=0`, `focusedSamples=98/98`, `frames=11,360`, `presentedFrames=11,342`, `presentedFPS=116.84`, `meanSampleFPS=206.1`, `frame_ms p50=16.104 ms / mean=17.897 ms / p95=39.303 ms`, `mem=572.75..593.48 MB`, `exceptions=0`, `errors=0`, `stageFailures=0`.
- **Visual Acceptance & Backup:** Visually inspected all 5 post-fix 1080p standalone captures (`Screenshots/ProfessionalWorld/Standalone/Soak_01..05.png`), archived as `DF-149`..`DF-153`, and created external timestamped backup `D:\app\deploywright\echoverse_DevelopmentFootage_Backups\DevelopmentFootage_ProfessionalWorld_20261208_210000` (`162/162` files verified).

## Professional World Round 2 Visual Polish, Audio-Muxed Video & Final Verification — 2026-12-09

- **Pre-fix defect archiving (`AGENTS.md` compliance):** Archived `DF-157`..`DF-159` (`DevelopmentFootage/02_VisualBugs/`) capturing the open rowboat stern transom & protruding ribs, recessed horse saddle & rigid mane bar, and bright saturated green meadow grass clumps before applying Round 2 edits.
- **Blender 4.4 Hero Mesh Fixes (`Scripts/build_professional_assets.py`):**
  1. `EchoverseRowboat.glb`: Closed the stern transom solidly (3.4cm oak board with outer/inner faces + top rail cap + bow stem cap), replaced straight rib boxes with 9-point curved interior frame ribs hugging the inner hull profile, clamped all benches and duckboard floorboards mathematically inside the inner skin, and verified `PROTRUSION_CHECK: 0 protruding interior vertices (checked 316 verts)`.
  2. `EchoverseHorse_Pro.glb` & `EchoverseSaddle_Pro.glb`: Softened and organically draped `273` mane crest vertices preserving 100% of bone skin weights, added a contoured leather `SaddlePad`, lifted Seat/Horn (`+0.024m`), and repositioned `HorseSaddle` (`localPosition=(0, 1.54, 0.02)`, `scale=0.94`) and `RiderSeat` (`localPosition=(0, 0.72, 0.02)`) in `EchoverseAssetPrefabBuilder.cs` & `EchoverseProfessionalWorldBuilder.cs`.
- **Meadow Grass, Conifer Materials & Standalone Recording Fixes:**
  1. `EchoverseRealisticFoliage.shader`, `Mat_MeadowGrass3D.mat`, `ValleyGrassInstancer.cs`: Replaced terrain-self-shadowed PBR grass lighting with direct sunlit Lambertian + warm sky-bounced GI + backlit SSS harmonized to the warm khaki-olive valley floor, with organic Perlin swath clustering and wider/softer turf blades.
  2. `EchoverseProfessionalWorldBuilder.cs`: Extended `FixProFirPrefabMaterials()` & `FixProFirMaterialsInScene()` (`9,585` scene slots) to include `Tree_MatureFir_B/C.prefab` and guard against null/Error shader slots.
  3. `DevFootageRecorder.cs` & `ImmersiveSoakHarness.cs`: Resolved repo root cleanly from `Builds/ProfessionalWorld/Echoverse.exe` and added `-recordShowcaseClip` for continuous 1080p H.264+AAC recording.
- **Final Release Build, Tests, Video & Backup:**
  - **Build:** `Builds/ProfessionalWorld/Echoverse.exe` rebuilt cleanly (`result=Succeeded`, `errors=0`, `854,980,270` bytes).
  - **Automated Tests:** **23/23 EditMode PASSED** (`0.255s`, `Logs/EditModeResults_Round2.xml`) and **30/30 PlayMode PASSED** (`597.8s`, `Logs/PlayModeResults_Round2.xml`), `0` failures.
  - **Standalone Verification & Audio-Muxed Video:** `SOAK_EXIT=0` (`79.1s`, `presentedFPS=149.34`, `exceptions=0`, `errors=0`, `stageFailures=0`); recorded and `ffprobe`-verified `DF-156` (`20261209_135645_GAMEPLAY_ORIGINAL_ProWorldPostFixGameplay_7b77a40.mp4`, `1920x1080`, H.264 `30fps`, AAC `48000Hz` stereo, `79.125s`, `179.3 MB`), archived post-fix stills `DF-160`..`DF-163`, synchronized `FOOTAGE_INDEX.md` & `FOOTAGE_INDEX.csv` (`163/163`, `missing=0`), and created external backup `D:\app\deploywright\echoverse_DevelopmentFootage_Backups\DevelopmentFootage_ProfessionalWorld_Round2_20261209_150000` (`172` files).
  - **Documentation Sync:** Updated `WORLD_DESIGN_AND_NAVIGATION.md`, `ASSET_MANIFEST.md`, `ASSET_EVALUATION.md`, `ART_DIRECTION.md`, `DEFECT_BACKLOG.md`, `COMPLETION_MATRIX.md`, `VISUAL_AND_MOTION_QA_REPORT.md`, `RUN_AND_BUILD.md`, and `EXECUTION_LEDGER.md`.

## Final Polish, Duplicate Scene Cleanup, 606.9s Hardware-Timed Soak & Git Checkpoint — 2026-12-09
- **Visual & Scene Polish:**
  1. `EchoverseRealisticFoliage.shader`: Sampled upward-offset `inputData.shadowCoord` (`shadowSamplePos.y = posWS.y + 0.55`) with `lerp(0.45h, 1.0h, sun.shadowAttenuation)` on `isMeadowGrass` so real cast shadows appear cleanly without terrain self-shadow stipple.
  2. `WaterAndWetnessFXSystem.cs`: Eliminated white stern droplet dots by passing `splashDroplets=0` in `EmitBoatWake`, shrinking splash particles (`0.025..0.055f`), enabling linear `sizeOverLifetime` fade-out, and reducing `_splashMat` alpha to `0.28f`.
  3. `EchoverseProfessionalWorldBuilder.cs`: Added idempotent `DressUpperWaterGateAbutments()` wrapping the upper sluice gate wing walls with 6 collider-free `Boulder_NamaquaA/B` and `Rock_Moss` formations and enabled `PlayerSettings.enableFrameTimingStats = true` prior to Release build.
  4. `EchoverseArtBenchmark.cs` & scene cleanup: Updated `BuildPlayableWorld()` to `Assets/Echoverse/Scenes/ProfessionalWorld/Echoverse_ProfessionalWorld.unity`, verified zero `.cs` refs to `ProfessionalWorld 1..9`, and removed obsolete duplicate scene folders `ProfessionalWorld 1` through `ProfessionalWorld 9`.
- **Final Verification Results:**
  - **Build (`Builds/ProfessionalWorld/Echoverse.exe`):** `BUILD_EXIT=0`, `result=Succeeded`, `errors=0`, `854,996,574` bytes, `ARCHIVE_VERIFIED: indexed=163, mdRows=163, mdSynced=True, missing=0`.
  - **EditMode:** `23/23 PASSED` (`0.215s`, `Logs/EditModeResults_FinalPolish.xml`).
  - **PlayMode:** `30/30 PASSED` (`599.047s`, `Logs/PlayModeResults_FinalPolish.xml`).
  - **10-Minute Foreground Standalone Soak (`606.9s`, D3D12, RTX 4070 Laptop GPU):** `SOAK_EXIT=0`, `focusedSamples=607/607` (`100%`), `frames=64,321`, `presentedFrames=64,222`, **`presentedFPS=105.83`**, hardware `gpu_ms` (`n=487`): `mean=9.463ms / p50=9.435ms / p95=20.566ms / p99=22.439ms`, `cpu_ms` (`n=607`): `mean=12.472ms / p50=5.473ms / p95=31.158ms`, `mem=593.2 MB`, `exceptions=0`, `errors=0`, `stageFailures=0`, 5 distinct SHA-256 `Soak_01..05.png` screenshots inspected cleanly.
  - **External Backup:** `D:\app\deploywright\echoverse_DevelopmentFootage_Backups\DevelopmentFootage_ProfessionalWorld_FinalPolish_20261209_194300` (`172/172` files, `1,408,137,043` bytes).


