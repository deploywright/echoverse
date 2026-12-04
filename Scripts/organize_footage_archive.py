import csv
import os
import shutil
import subprocess
from PIL import Image

MEDIA_LOG_DIR = r"C:\Users\mmnst\.gemini\antigravity\brain\d59578aa-4c66-437b-bfee-6287c64f1863\.system_generated\logs\media"
ARCHIVE_ROOT = "DevelopmentFootage"


def probe_media(path):
    ext = os.path.splitext(path)[1].lower()
    if ext in (".png", ".jpg", ".jpeg"):
        try:
            with Image.open(path) as im:
                return "N/A (Still)", f"{im.width}x{im.height}", "N/A (Still)"
        except Exception:
            return "N/A (Still)", "Unknown", "N/A (Still)"
    elif ext == ".mp4":
        try:
            out = subprocess.check_output(
                [
                    "ffprobe", "-v", "error", "-select_streams", "v:0",
                    "-show_entries", "stream=width,height,r_frame_rate",
                    "-show_entries", "format=duration",
                    "-of", "csv=p=0", path,
                ],
                text=True,
            ).strip().splitlines()
            w, h, fps_raw = out[0].split(",")
            num, den = (fps_raw.split("/") + ["1"])[:2]
            fps = round(float(num) / max(1.0, float(den)), 1)
            fps_s = f"{int(fps)} fps" if fps.is_integer() else f"{fps} fps"
            dur = round(float(out[1]), 2) if len(out) > 1 else 0.0
            return f"{dur:.1f}s", f"{w}x{h}", fps_s
        except Exception:
            return "Unknown", "Unknown", "Unknown"
    return "N/A", "N/A", "N/A"


records = []


def add_item(
    folder, dest_name, src_path, date_time, stage, branch, commit, category,
    orig_status, desc, expected, actual, cause, rel_files, rel_test,
    resolved, before_after, story
):
    dst_rel = f"{ARCHIVE_ROOT}/{folder}/{dest_name}"
    os.makedirs(os.path.dirname(dst_rel), exist_ok=True)
    if os.path.abspath(src_path) != os.path.abspath(dst_rel):
        if not os.path.exists(src_path):
            print("WARNING MISSING SRC:", src_path)
            return
        shutil.copy2(src_path, dst_rel)
    dur, res, fps = probe_media(dst_rel)
    uid = f"DF-{len(records) + 1:03d}"
    records.append({
        "UniqueID": uid,
        "Filename": dest_name,
        "FilePath": dst_rel,
        "DateTime": date_time,
        "DevelopmentStage": stage,
        "GitBranch": branch,
        "GitCommit": commit,
        "Category": category,
        "Status": orig_status,
        "Description": desc,
        "ExpectedBehavior": expected,
        "ActualBehavior": actual,
        "Cause": cause,
        "RelatedFiles": rel_files,
        "RelatedTestOrScenario": rel_test,
        "Resolved": resolved,
        "RelatedBeforeAfter": before_after,
        "Duration": dur,
        "Resolution": res,
        "FrameRate": fps,
        "StorytellingRelevance": story,
    })


# 1. Add the 4 REPRODUCED 1080p@30fps blooper MP4s
repro_items = [
    ("04_AnimationFails", "20261204_190500_ANIMATION_REPRODUCED_Spine2SidewaysHorseRider_d63410c.mp4",
     "2026-12-04 19:05:00", "Stage 4 - Immersive Realistic World", "immersive-realistic-world", "d63410c",
     "ANIMATION", "Rider mounted sideways ~85 degrees into horse neck/jaw while trotting across meadow.",
     "Rider sits upright centered in horse saddle facing forward.",
     "HorseSaddle and RiderSeat inherited Mesh2Motion spine_2 bone euler (85.08, 0.01, 0.01), tilting rider horizontally.",
     "Parented RiderSeat and HorseSaddle to rotated spine_2 bone instead of upright Horse_Rideable root.",
     "EchoverseAssetPrefabBuilder.cs", "PlayMode: Horse_MountDismountSafety", "Yes",
     "08_BeforeAfter/20261204_181120_ORIGINAL_MountedHorseFixed_d63410c.png",
     "Opening comedy hook: first ride attempt hangs player sideways off horse neck."),
    ("03_PhysicsFails", "20261204_190510_PHYSICS_REPRODUCED_HoveringPelvisRider_d63410c.mp4",
     "2026-12-04 19:05:10", "Stage 4 - Immersive Realistic World", "immersive-realistic-world", "d63410c",
     "PHYSICS", "Seated rider floats 1.06 meters in mid-air above empty saddle while galloping past wildlife.",
     "Ranger pelvis rests flush on saddle seat (~1.44m world height).",
     "RiderSeat set at y=1.44 while Ranger pelvis was already +1.061m above root (total 2.50m) plus Blender Z-axis pelvis shift.",
     "Combined root-to-pelvis offset (1.061m) not subtracted from RiderSeat height; bone-local Z used in Blender.",
     "EchoverseAssetPrefabBuilder.cs; author_ranger_anims_blender.py", "PlayMode: Horse_MountDismountSafety", "Yes",
     "08_BeforeAfter/20261204_181120_ORIGINAL_MountedHorseFixed_d63410c.png",
     "Follow-up blooper showing vertical fix without accounting for pelvis rig height."),
    ("02_VisualBugs", "20261204_190520_VISUAL_REPRODUCED_ShipPinnaceAndElevatedPierTrap_d63410c.mp4",
     "2026-12-04 19:05:20", "Stage 4 - Immersive Realistic World", "immersive-realistic-world", "d63410c",
     "VISUAL", "Multi-masted 17th-century galleon towers behind pier while explorer spawns trapped under elevated planks.",
     "Compact open wooden rowboat moored beside low-profile walkable timber pier.",
     "modular_wooden_pier planks sat at local y=4.17m and 8.64m beam; ship_pinnace dwarfed Highland Lake dock.",
     "Used unscaled modular_wooden_pier.gltf and oversized ship_pinnace.gltf for small highland tarn dock.",
     "EchoverseAssetPrefabBuilder.cs; EchoverseValleyBuilder.cs", "PlayMode: Traversal_PhysicalHorseAndFoot", "Yes",
     "07_FirstSuccesses/20261204_181120_ORIGINAL_HighlandDockAndRowboat_d63410c.png",
     "Visual comedy beat: arriving at alpine lake only to find a pirate galleon and a 4m tall dock cage."),
    ("02_VisualBugs", "20261204_190530_VISUAL_REPRODUCED_SilveryFoliageAndProtrudingLake_d63410c.mp4",
     "2026-12-04 19:05:30", "Stage 4 - Immersive Realistic World", "immersive-realistic-world", "d63410c",
     "VISUAL", "Silvery-white glTF bushes frame campsite while flat Highland Lake water slab protrudes out through mountain hillside.",
     "Opaque alpha-cutout green foliage and Highland Lake water contained cleanly behind south berm.",
     "searsia_lucida uses BLEND JPG without alpha in glTF-pbrMetallicRoughness; oversize lake disc clipped south slope.",
     "Missing RGBA alpha cutout shader on Shrub_Searsia and missing south earthen retaining berm in WorldTopology.",
     "EchoverseAssetPrefabBuilder.cs; WorldTopology.cs; EchoverseValleyBuilder.cs", "Visual QA Shot08", "Yes",
     "07_FirstSuccesses/20261204_181133_ORIGINAL_ForestCloseUpFixed_d63410c.png",
     "Shader/terrain behind-the-scenes breakdown showing how alpha cutout + berm sculpting fixed the valley."),
]
for folder, fn, dt, stg, br, cmt, cat, desc, exp, act, cause, rf, rt, res, ba, story in repro_items:
    add_item(folder, fn, f"{ARCHIVE_ROOT}/{folder}/{fn}", dt, stg, br, cmt, cat, "REPRODUCED", desc, exp, act, cause, rf, rt, res, ba, story)

# 2. Recover ALL preserved ORIGINAL images from conversation media logs (.system_generated/logs/media)
log_originals = [
    ("05_FailedExperiments", "20261130_191453_EXPERIMENT_ORIGINAL_PrimitiveSphereTreesDry_22a93eb_pre.jpg", "step_185_media_0.jpg",
     "2026-11-30 19:14:53", "Stage 0 - Earliest Connection Prototype", "main", "22a93eb_pre", "EXPERIMENT",
     "First Unity pipeline connection test featuring primitive sphere-top trees and flat road strip.",
     "N/A - early proof-of-life test", "Primitive Unity shapes verifying scene lighting & URP sync.", "Prototype milestone",
     "AntigravityConnectionTest", "Connection Test", "Yes (Evolved)", "07_FirstSuccesses/20261204_181120_ORIGINAL_DefaultExplore3P_d63410c.png",
     "Great Day-1 'where we started' opening slide contrasting day 1 primitives with final valley."),
    ("05_FailedExperiments", "20261130_192825_EXPERIMENT_ORIGINAL_PrimitiveBlueFloodPlane_22a93eb_pre.jpg", "step_239_media_0.jpg",
     "2026-11-30 19:28:25", "Stage 0 - Earliest Connection Prototype", "main", "22a93eb_pre", "EXPERIMENT",
     "Early flood test placing flat blue rectangle across road intersection.",
     "Contoured puddle/flood plane", "Flat unlit blue quad across primitive road.", "Prototype milestone",
     "AntigravityConnectionTest", "Flood Test", "Yes (Evolved)", "", "Early-to-late hydrology comparison slide."),
    ("01_Bloopers", "20261201_052448_BLOOPER_ORIGINAL_PitchBlackGroundBlankSky_22a93eb.jpg", "step_369_media_0.jpg",
     "2026-12-01 05:24:48", "Stage 1 - 5-Zone Baseline", "main", "22a93eb", "BLOOPER",
     "First playtest camera pointed into dark empty unlit void horizon.",
     "Illuminated 5-zone valley view", "Pitch-black ground plane beneath hazy blue horizon.", "Camera/material initialization bug in early preview.",
     "EchoverseValley", "Early Preview", "Yes", "", "Classic Day-1 'everything is black' devlog moment."),
    ("05_FailedExperiments", "20261201_052946_EXPERIMENT_ORIGINAL_CyanLoopToyBridge_22a93eb.jpg", "step_379_media_0.jpg",
     "2026-12-01 05:29:46", "Stage 1 - 5-Zone Baseline", "main", "22a93eb", "EXPERIMENT",
     "Early SampleScene terrain with hovering debug cyan oval gizmo and low-poly cone trees.",
     "Natural river/bridge valley", "Debug line loop floating above toy bridge.", "Early debug spline left visible.",
     "SampleScene.unity", "Legacy 5-Zone", "Yes (Evolved)", "", "Shows original SampleScene debug gizmos."),
    ("01_Bloopers", "20261201_183228_BLOOPER_ORIGINAL_FloatingTreesInFog_02ebdf6.jpg", "step_1293_media_0.jpg",
     "2026-12-01 18:32:28", "Stage 2 - 12-Region Expansion", "main", "02ebdf6", "BLOOPER",
     "Valley expansion pass left dozens of white and green trees floating in mountain fog.",
     "Trees grounded onto terrain surface", "Trees spawned at wrong elevation, hovering mid-air above valley.", "Terrain height sampling mismatch prior to TerrainCollider settle.",
     "EchoverseValleyBuilder.cs", "ValleyCheck_World", "Yes", "", "Hilarious Stage 2 flying forest blooper."),
    ("06_BehindTheScenes", "20261202_185408_BTS_ORIGINAL_AssetLineupWithBoxTowerHouse3_379c5b2.jpg", "step_1788_media_0.jpg",
     "2026-12-02 18:54:08", "Stage 3 - Visual Overhaul Validation", "realistic-visual-overhaul", "379c5b2", "BTS",
     "Asset validation grid revealing unfinished flat box-tower House_3.glb beside cottages and Riverfjs card trees.",
     "Pitched-roof cottages & real photogrammetry trees", "House_3.glb rendered as flat wooden crate tower; Riverfjs leaves looked glossy.", "Third-party incomplete GLB variant; replaced with pitched House_1.",
     "EchoverseAssetPrefabBuilder.cs", "AssetValidation_Day", "Yes", "", "Behind-the-scenes look at asset vetting & why House_3 was cut."),
    ("05_FailedExperiments", "20261202_195036_EXPERIMENT_ORIGINAL_ArtificialMountainWallUnreachableLake_379c5b2.jpg", "step_1862_media_0.jpg",
     "2026-12-02 19:50:36", "Stage 3 - Visual Overhaul", "realistic-visual-overhaul", "379c5b2", "EXPERIMENT",
     "Stage D valley showing steep rock cliff shelf cutting off upper lake with zero walkable path and geometric mountains.",
     "Eroded alpine range with connected switchback trail", "Upper lake completely isolated above sheer vertical rock wall.", "600m box bounds + uncarved benchShelf wall.",
     "WorldTopology.cs", "StageD_01_Overview", "Yes", "07_FirstSuccesses/20261204_181134_ORIGINAL_WorldDirectorOverview_d63410c.png",
     "Why Stage 4 was needed: proves Highland Lake was totally unreachable."),
    ("02_VisualBugs", "20261203_144308_VISUAL_ORIGINAL_ProceduralCylinderTrunksFloatingLake_7a2edf7_pre.jpg", "step_2536_media_0.jpg",
     "2026-12-03 14:43:08", "Stage 3 - Realistic Overhaul", "realistic-visual-overhaul", "7a2edf7_pre", "VISUAL",
     "Procedural cylinder tree trunks, segmented spruce needles, and cyan lake water strip hovering above valley.",
     "Artist-modeled multi-LOD photogrammetry trees and grounded lake basin", "Cylinder trunks and bough cards read artificial close-up; lake disc extended past bank.", "EchoverseRealisticTreeGenerator cylinders + lake disc oversizing.",
     "EchoverseRealisticTreeGenerator.cs; EchoverseValleyBuilder.cs", "RealisticOverhaul 03_DenseForest", "Yes", "",
     "Demonstrates limitation of procedural trees before switching to Poly Haven glTFs."),
    ("02_VisualBugs", "20261203_144309_VISUAL_ORIGINAL_LowPolyDeerAndFloatingCyanCreek_7a2edf7_pre.jpg", "step_2538_media_0.jpg",
     "2026-12-03 14:43:09", "Stage 3 - Realistic Overhaul", "realistic-visual-overhaul", "7a2edf7_pre", "VISUAL",
     "Low-poly faceted Quaternius deer beside dark backface-inverted grass tufts and floating cyan creek ribbon.",
     "Carved creek channel and lit grass", "Creek water ribbon sliced through hill; grass normals pointed down (-Y).", "Tributary height not carved before mesh placement; double-sided grass normal inversion.",
     "WorldTopology.cs; EchoverseRealisticFoliage.shader", "RealisticOverhaul 07_MeadowGrass3D", "Yes", "",
     "Three visual bugs in one frame: floating creek line, black grass, low-poly deer."),
    ("02_VisualBugs", "20261203_165854_VISUAL_ORIGINAL_ElevatedRiverPierAndBoatOverlap_7a2edf7_pre.jpg", "step_2644_media_0.jpg",
     "2026-12-03 16:58:54", "Stage 3 - Realistic Overhaul", "realistic-visual-overhaul", "7a2edf7_pre", "VISUAL",
     "Tall modular pier framing tiny canoe in river with grey lake lip visible above waterfall.",
     "Low dock beside river boat & earthen lake rim", "Pier towered 4m above water while giant lake lip showed above dam.", "modular_wooden_pier height + missing south lake berm.",
     "EchoverseValleyBuilder.cs; WorldTopology.cs", "RealisticOverhaul 13_RiverPierShip", "Yes", "",
     "Early sign of the pier/berm geometry issues solved in Stage 4."),
    ("02_VisualBugs", "20261203_172645_VISUAL_ORIGINAL_DarkPolkaDotGrassAndLakeSlab_7a2edf7_pre.jpg", "step_2658_media_0.jpg",
     "2026-12-03 17:26:45", "Stage 3 - Realistic Overhaul", "realistic-visual-overhaul", "7a2edf7_pre", "VISUAL",
     "Dark polka-dot grass speckles across valley floor and flat grey lake sheet visible over trees.",
     "Balanced sunlit green grass and occluded lake", "Inverted double-sided backface normals darkened grass clumps into black dots.", "Foliage shader backface normal sign flip.",
     "EchoverseRealisticFoliage.shader", "RealisticOverhaul 23_HeavyRainFlood", "Yes", "",
     "Explains the classic 'polka-dot valley' shader bug story."),
    ("04_AnimationFails", "20261204_141438_ANIMATION_ORIGINAL_SoldierLocomotionJumpingJack_d63410c_pre.jpg", "step_3447_media_0.jpg",
     "2026-12-04 14:14:38", "Stage 4 - Gate 6 First QA Pass", "immersive-realistic-world", "d63410c_pre", "ANIMATION",
     "ORIGINAL overwritten QA screenshot: Humanoid retargeting twisted Ranger into floating jumping-jack pose while lake slab poked through hill.",
     "Grounded standing Idle pose", "SoldierLocomotion Humanoid retarget twisted Quaternius 65-bone rig limbs upward.", "Cross-rig bone roll mismatch between Three.js Soldier and Quaternius Male_Ranger.",
     "EchoverseAssetPrefabBuilder.cs; EchoverseRanger.fbx", "Shot08_PolyHavenForest_CloseUp (Pass 1)", "Yes",
     "07_FirstSuccesses/20261204_181133_ORIGINAL_ForestCloseUpFixed_d63410c.png",
     "Centerpiece blooper still recovered from conversation cache after file overwrite."),
    ("04_AnimationFails", "20261204_141438_ANIMATION_ORIGINAL_Spine2SidewaysHorseRider_d63410c_pre.jpg", "step_3443_media_0.jpg",
     "2026-12-04 14:14:38", "Stage 4 - Gate 6 First QA Pass", "immersive-realistic-world", "d63410c_pre", "ANIMATION",
     "ORIGINAL overwritten QA screenshot: Ranger rotated ~85 degrees horizontally off horse neck.",
     "Rider upright on horse saddle", "RiderSeat parented under Mesh2Motion spine_2 bone tilted 85 degrees sideways.", "spine_2 rest bone euler (85.08, 0.01, 0.01) + SoldierLocomotion twist.",
     "EchoverseAssetPrefabBuilder.cs; Horse_Rideable.prefab", "Shot03_HorseMounted_Settlement (Pass 1)", "Yes",
     "08_BeforeAfter/20261204_181120_ORIGINAL_MountedHorseFixed_d63410c.png",
     "Top-tier comedy screenshot for YouTube thumbnail / chapter opener."),
    ("01_Bloopers", "20261204_141438_BLOOPER_ORIGINAL_ElevatedPierDockTrap_d63410c_pre.jpg", "step_3445_media_0.jpg",
     "2026-12-04 14:14:38", "Stage 4 - Gate 6 First QA Pass", "immersive-realistic-world", "d63410c_pre", "BLOOPER",
     "ORIGINAL overwritten QA screenshot: Player spawned trapped underneath 4.17m high wooden pier planks facing ship sails.",
     "Standing atop low timber pier", "Explorer's splayed legs dangle beneath oversized pier planks.", "modular_wooden_pier local deck at y=4.17 while ground raycast placed actor beneath.",
     "EchoverseValleyBuilder.cs; EchoverseAssetPrefabBuilder.cs", "Shot05_HighlandLake_DockAndBoat (Pass 1)", "Yes",
     "07_FirstSuccesses/20261204_181120_ORIGINAL_HighlandDockAndRowboat_d63410c.png",
     "Instant laugh-out-loud sight gag of legs hanging below dock planks."),
    ("01_Bloopers", "20261204_141439_BLOOPER_ORIGINAL_MultiMastedShipPinnaceDock_d63410c_pre.jpg", "step_3446_media_0.jpg",
     "2026-12-04 14:14:39", "Stage 4 - Gate 6 First QA Pass", "immersive-realistic-world", "d63410c_pre", "BLOOPER",
     "ORIGINAL overwritten QA screenshot: 17th-century ship_pinnace towering inside dock framing.",
     "Small open wooden rowboat", "Scaled galleon frigate jammed against wooden pier pilings.", "Used ship_pinnace.gltf instead of small Boat.glb rowboat.",
     "EchoverseAssetPrefabBuilder.cs", "Shot06_HighlandLake_Boating (Pass 1)", "Yes",
     "07_FirstSuccesses/20261204_181120_ORIGINAL_BoatingRowboatFixed_d63410c.png",
     "Comical scale mismatch between mountain lake rowboat objective and full pirate frigate."),
    ("02_VisualBugs", "20261204_141438_VISUAL_ORIGINAL_SwitchbackCanyonTrench_d63410c_pre.jpg", "step_3444_media_0.jpg",
     "2026-12-04 14:14:38", "Stage 4 - Gate 6 First QA Pass", "immersive-realistic-world", "d63410c_pre", "VISUAL",
     "ORIGINAL overwritten QA screenshot: Sheer vertical canyon trench walls carved into mountain shoulder around sideways rider.",
     "Open alpine ridge trail overlooking lake", "Narrow outerWidth=9m carved 30m vertical walls on both sides of trail.", "High mountain shoulder elevation vs narrow polyline carve outerWidth.",
     "WorldTopology.cs", "Shot04_HorseRide_SwitchbackTrail (Pass 1)", "Yes",
     "08_BeforeAfter/20261204_181120_ORIGINAL_SwitchbackRidgeFixed_d63410c.png",
     "Clear before/after demonstration of procedural trail corridor widening."),
    ("02_VisualBugs", "20261204_141438_VISUAL_ORIGINAL_DefaultExploreSilveryBushes_d63410c_pre.jpg", "step_3442_media_0.jpg",
     "2026-12-04 14:14:38", "Stage 4 - Gate 6 First QA Pass", "immersive-realistic-world", "d63410c_pre", "VISUAL",
     "ORIGINAL overwritten QA screenshot: Twisted standing Ranger surrounded by silvery-lavender glTF bushes.",
     "Grounded green shrubs & natural Idle", "Shrub_Searsia GLTF PBR shader reflected sky specular white-lavender.", "glTFast Shader Graphs BLEND mode without RGBA cutout shader.",
     "EchoverseAssetPrefabBuilder.cs", "Shot01_DefaultExplore3P (Pass 1)", "Yes",
     "07_FirstSuccesses/20261204_181120_ORIGINAL_DefaultExplore3P_d63410c.png",
     "Before frame paired cleanly with Shot01 final start."),
    ("02_VisualBugs", "20261204_141501_VISUAL_ORIGINAL_OverviewTrenchAndSilverBushes_d63410c_pre.jpg", "step_3455_media_0.jpg",
     "2026-12-04 14:15:01", "Stage 4 - Gate 6 First QA Pass", "immersive-realistic-world", "d63410c_pre", "VISUAL",
     "ORIGINAL overwritten QA screenshot: World Overview showing canyon switchbacks and silvery bushes across valley.",
     "Smooth valley contours & rich green trees", "Trench scars visible on east ridge and pale bushes dotted everywhere.", "Switchback trench + glTF Shrub_Searsia shader.",
     "WorldTopology.cs; EchoverseAssetPrefabBuilder.cs", "Shot15_WorldDirector_Overview (Pass 1)", "Yes",
     "07_FirstSuccesses/20261204_181134_ORIGINAL_WorldDirectorOverview_d63410c.png",
     "Macro before-state showing how valley looked pre-Gate-6 fixes."),
    ("03_PhysicsFails", "20261204_143156_PHYSICS_ORIGINAL_HoveringPelvisRiderCloseUp_d63410c_pre.jpg", "step_3635_media_0.jpg",
     "2026-12-04 14:31:56", "Stage 4 - Gate 6 Second QA Pass", "immersive-realistic-world", "d63410c_pre2", "PHYSICS",
     "ORIGINAL overwritten intermediate QA screenshot: Two giant boots hovering a meter above horse back after Blender anim fix.",
     "Rider seated firmly in saddle", "RiderSeat remained at +1.44m on top of +1.061m pelvis height.", "Root pelvis offset forgotten when detaching RiderSeat from spine_2.",
     "EchoverseAssetPrefabBuilder.cs", "Shot03_HorseMounted_Settlement (Pass 2)", "Yes",
     "08_BeforeAfter/20261204_181120_ORIGINAL_MountedHorseFixed_d63410c.png",
     "Hilarious 'two floating boots' mid-fix iteration screenshot!"),
    ("03_PhysicsFails", "20261204_143156_PHYSICS_ORIGINAL_HoveringPelvisRiderTrail_d63410c_pre.jpg", "step_3636_media_0.jpg",
     "2026-12-04 14:31:56", "Stage 4 - Gate 6 Second QA Pass", "immersive-realistic-world", "d63410c_pre2", "PHYSICS",
     "ORIGINAL overwritten intermediate QA screenshot: Rider floating mid-air above galloping horse on open ridge.",
     "Rider seated in saddle", "Levitating seated posture over horse with stick reins.", "RiderSeat y=1.44 vs pelvis +1.061 offset.",
     "EchoverseAssetPrefabBuilder.cs", "Shot04_HorseRide_SwitchbackTrail (Pass 2)", "Yes",
     "08_BeforeAfter/20261204_181120_ORIGINAL_SwitchbackRidgeFixed_d63410c.png",
     "Shows trail trench fixed while hovering pelvis bug lingered one more pass."),
    ("02_VisualBugs", "20261204_143208_VISUAL_ORIGINAL_OverviewLakeBermAndSilverBushes_d63410c_pre.jpg", "step_3641_media_0.jpg",
     "2026-12-04 14:32:08", "Stage 4 - Gate 6 Second QA Pass", "immersive-realistic-world", "d63410c_pre2", "VISUAL",
     "ORIGINAL overwritten intermediate QA screenshot: Overview still showing silvery Shrub_Searsia bushes before RGBA fix.",
     "Deep green cutout shrubs", "Shrub_Searsia glTF material remained unconverted in BuildNaturePrefabs.", "SaveGroundedModelPrefab did not call UpgradePolyHavenLodMaterials.",
     "EchoverseAssetPrefabBuilder.cs", "Shot15_WorldDirector_Overview (Pass 2)", "Yes",
     "07_FirstSuccesses/20261204_181134_ORIGINAL_WorldDirectorOverview_d63410c.png",
     "Pass 2 vs Final step-by-step polish visual progression."),
]
for folder, dest_name, src_file, dt, stage, br, cmt, cat, desc, exp, act, cause, rf, rt, res, ba, story in log_originals:
    add_item(folder, dest_name, os.path.join(MEDIA_LOG_DIR, src_file), dt, stage, br, cmt, cat, "ORIGINAL", desc, exp, act, cause, rf, rt, res, ba, story)

# 3. Git LFS deleted Stage-2 Videos (already extracted to 10_Recovery/GitLFS_7a2edf7_Videos)
lfs_vids = [
    ("01_WeatherTransitions.mp4", "Weather Transitions (Cloud, Rain, Thunder, Fog)"),
    ("02_WaterRelease.mp4", "Highland WaterGate Opening & Cascade Release"),
    ("03_WindMechanics.mp4", "High Wind Velocity & Windmill/Foliage Motion"),
    ("04_TreeFallObstruction.mp4", "Wind Toppling Fallable Tree Across Drainage"),
    ("05_WinterToSpring.mp4", "Snowfall Freeze & Rapid Spring Thaw Runoff"),
    ("06_FireAndRain.mp4", "Exposed Campfire Extinguished While Sheltered Fire Survives"),
    ("07_WildlifeReaction.mp4", "Rockfall Scattering Valley Wildlife Herds"),
    ("08_MusicReactive.mp4", "Audio FFT Spectrum Reaction Without Weather Leaks"),
    ("09_NightCelebration.mp4", "Midnight Village Lanterns, Fireworks & Aurora"),
]
for fn, desc in lfs_vids:
    p = f"{ARCHIVE_ROOT}/10_Recovery/GitLFS_7a2edf7_Videos/{fn}"
    add_item("10_Recovery/GitLFS_7a2edf7_Videos", fn, p,
             "2026-12-02 16:00:00", "Stage 2 - Early Video Capture (Git LFS Recovery)", "main", "7a2edf7",
             "RECOVERY", "ORIGINAL",
             f"Recovered deleted Git LFS video from parent commit 7a2edf7: {desc}",
             "Continuous system showcase clip", desc, "Deleted from active repo during Stage 4 pruning; intact in .git/lfs/objects.",
             "WorldScenarioDirector.cs", fn.replace(".mp4", ""), "N/A (Historical Milestone)", "",
             "Authentic early 960x540 6fps devlog montage clip recovered from Git LFS.")

# 4. Copy preserved Stage 2, 3, and 4 MP4 videos + Key BeforeAfter & FirstSuccess PNGs
stage_videos = [
    ("09_RawGameplay", "20261202_230000_RAW_ORIGINAL_CinematicOverview_379c5b2.mp4", "Screenshots/Videos/01_CinematicOverview.mp4", "2026-12-02 23:00:00", "Stage 2 - World Engine Expansion", "realistic-visual-overhaul", "379c5b2", "Early World Engine valley flyover (15fps)", "CinematicOverview"),
    ("09_RawGameplay", "20261202_230500_RAW_ORIGINAL_FullChainReaction_379c5b2.mp4", "Screenshots/Videos/16_FullChainReaction.mp4", "2026-12-02 23:05:00", "Stage 2 - World Engine Expansion", "realistic-visual-overhaul", "379c5b2", "Multi-system storm chain reaction (15fps)", "FullChainReaction"),
    ("09_RawGameplay", "20261204_121000_RAW_ORIGINAL_RealisticOverhaulFullExploration_7a2edf7.mp4", "Screenshots/RealisticOverhaul/Videos/01_FullExploration.mp4", "2026-12-04 12:10:00", "Stage 3 - Realistic Overhaul", "realistic-visual-overhaul", "7a2edf7", "Realistic Overhaul Stage 3 overview featuring procedural trees and subdivided wildlife.", "FullExploration"),
    ("09_RawGameplay", "20261204_121100_RAW_ORIGINAL_ProceduralTreesWind_7a2edf7.mp4", "Screenshots/RealisticOverhaul/Videos/02_ForestAndFoliageWind.mp4", "2026-12-04 12:11:00", "Stage 3 - Realistic Overhaul", "realistic-visual-overhaul", "7a2edf7", "Procedural cylinder-trunk trees swaying in wind prior to Poly Haven replacement.", "ForestAndFoliageWind"),
    ("09_RawGameplay", "20261204_121200_RAW_ORIGINAL_RealisticOverhaulWildlife_7a2edf7.mp4", "Screenshots/RealisticOverhaul/Videos/07_WildlifeBehavior.mp4", "2026-12-04 12:12:00", "Stage 3 - Realistic Overhaul", "realistic-visual-overhaul", "7a2edf7", "Subdivided low-poly Quaternius deer & wildlife motion clip.", "WildlifeBehavior"),
    ("07_FirstSuccesses", "20261204_181300_SUCCESS_ORIGINAL_HorseRideMountainLakeTrail_d63410c.mp4", "Screenshots/ImmersiveRealisticWorld/Videos/01_HorseRide_MountainLakeTrail.mp4", "2026-12-04 18:13:00", "Stage 4 - Final Verified Build", "immersive-realistic-world", "d63410c", "First clean gallop along fixed open Mountain Lake Switchback Trail with upright rider.", "Scenario B / Traversal Test"),
    ("07_FirstSuccesses", "20261204_181330_SUCCESS_ORIGINAL_HighlandLakeRowboat_d63410c.mp4", "Screenshots/ImmersiveRealisticWorld/Videos/02_HighlandLake_Boating.mp4", "2026-12-04 18:13:30", "Stage 4 - Final Verified Build", "immersive-realistic-world", "d63410c", "Steering open wooden rowboat smoothly across Highland Lake after galleon & dock fixes.", "Scenario C / Boat Test"),
    ("07_FirstSuccesses", "20261204_181400_SUCCESS_ORIGINAL_ThunderstormModeSwitch_d63410c.mp4", "Screenshots/ImmersiveRealisticWorld/Videos/03_Storm_And_ModeSwitch.mp4", "2026-12-04 18:14:00", "Stage 4 - Final Verified Build", "immersive-realistic-world", "d63410c", "Thunderstorm horse ride transitioning live into World Director & Cinematic modes.", "Scenario D / Mode Isolation"),
]
for folder, dst_fn, src_p, dt, stage, br, cmt, desc, rt in stage_videos:
    add_item(folder, dst_fn, src_p, dt, stage, br, cmt, "GAMEPLAY", "ORIGINAL", desc,
             "Smooth gameplay & transition recording", desc, "Direct live CaptureCameraToPng + FFmpeg H.264 encode",
             "ImmersiveVisualQACapture.cs; EchoverseQARunner.cs", rt, "N/A (Milestone Capture)", "",
             "Core evolution & payoff progression clips for YouTube narrative.")

milestone_stills = [
    ("08_BeforeAfter", "20261204_133945_BEFORE_ORIGINAL_BaselineOverviewStage3_7a2edf7.png", "Screenshots/ImmersiveRealisticWorld/Baseline/Baseline_Overview.png", "2026-12-04 13:39:45", "Stage 3 -> Stage 4 Transition", "realistic-visual-overhaul", "7a2edf7", "Stage 3 Gate-0 baseline overview preserved before Stage 4 reconstruction."),
    ("07_FirstSuccesses", "20261204_181120_ORIGINAL_DefaultExplore3P_d63410c.png", "Screenshots/ImmersiveRealisticWorld/01_DefaultExplore3P.png", "2026-12-04 18:11:20", "Stage 4 - Final Verified Build", "immersive-realistic-world", "d63410c", "Final grounded Exploration 3P settlement start (green shrubs & contained lake berm)."),
    ("08_BeforeAfter", "20261204_181120_ORIGINAL_MountedHorseFixed_d63410c.png", "Screenshots/ImmersiveRealisticWorld/03_HorseMounted_Settlement.png", "2026-12-04 18:11:20", "Stage 4 - Final Verified Build", "immersive-realistic-world", "d63410c", "After-fix mounted horse rider seated squarely upright in saddle."),
    ("08_BeforeAfter", "20261204_181120_ORIGINAL_SwitchbackRidgeFixed_d63410c.png", "Screenshots/ImmersiveRealisticWorld/04_HorseRide_SwitchbackTrail.png", "2026-12-04 18:11:20", "Stage 4 - Final Verified Build", "immersive-realistic-world", "d63410c", "After-fix open alpine Switchback Ridge descending to Highland Lake Dock."),
    ("07_FirstSuccesses", "20261204_181120_ORIGINAL_HighlandDockAndRowboat_d63410c.png", "Screenshots/ImmersiveRealisticWorld/05_HighlandLake_DockAndBoat.png", "2026-12-04 18:11:20", "Stage 4 - Final Verified Build", "immersive-realistic-world", "d63410c", "Grounded low-profile timber Dock_Pier and moored open wooden rowboat."),
    ("07_FirstSuccesses", "20261204_181120_ORIGINAL_BoatingRowboatFixed_d63410c.png", "Screenshots/ImmersiveRealisticWorld/06_HighlandLake_Boating.png", "2026-12-04 18:11:20", "Stage 4 - Final Verified Build", "immersive-realistic-world", "d63410c", "Explorer steering open wooden rowboat safely away from dock."),
    ("07_FirstSuccesses", "20261204_181133_ORIGINAL_ForestCloseUpFixed_d63410c.png", "Screenshots/ImmersiveRealisticWorld/08_PolyHavenForest_CloseUp.png", "2026-12-04 18:11:33", "Stage 4 - Final Verified Build", "immersive-realistic-world", "d63410c", "After-fix campsite forest close-up with green Shrub_Searsia and hidden lake berm."),
    ("07_FirstSuccesses", "20261204_181134_ORIGINAL_WorldDirectorOverview_d63410c.png", "Screenshots/ImmersiveRealisticWorld/15_WorldDirector_Overview.png", "2026-12-04 18:11:34", "Stage 4 - Final Verified Build", "immersive-realistic-world", "d63410c", "Full 900m valley overview in World Director Mode."),
    ("09_RawGameplay", "20261204_182500_SOAK_ORIGINAL_StandaloneSwitchbackClimb_d63410c.png", "Screenshots/ImmersiveRealisticWorld/Standalone/Soak_02_SwitchbackClimb.png", "2026-12-04 18:25:00", "Stage 4 - 600s Standalone Soak", "immersive-realistic-world", "d63410c", "StandaloneWindows64 player riding horse up Switchback Trail during 604.4s soak test."),
    ("09_RawGameplay", "20261204_182530_SOAK_ORIGINAL_StandaloneWinterFrozenLake_d63410c.png", "Screenshots/ImmersiveRealisticWorld/Standalone/Soak_04_WinterFrozenLake.png", "2026-12-04 18:25:30", "Stage 4 - 600s Standalone Soak", "immersive-realistic-world", "d63410c", "StandaloneWindows64 player boating on frozen winter Highland Lake ice shader."),
]
for folder, dst_fn, src_p, dt, stage, br, cmt, desc in milestone_stills:
    add_item(folder, dst_fn, src_p, dt, stage, br, cmt, "MILESTONE", "ORIGINAL", desc,
             "Clean milestone verification capture", desc, "ImmersiveVisualQACapture / Standalone Soak Harness",
             "EchoverseValleyBuilder.cs; ImmersiveSoakHarness.cs", "Gate 6 / Gate 7 QA", "Yes", "",
             "Payoff / Before-After comparison frame.")

os.makedirs(f"{ARCHIVE_ROOT}/08_BeforeAfter/RealisticOverhaul_Pairs", exist_ok=True)
for fn in sorted(os.listdir("Screenshots/RealisticOverhaul/BeforeAfter")):
    if fn.lower().endswith(".png"):
        add_item("08_BeforeAfter/RealisticOverhaul_Pairs", fn, f"Screenshots/RealisticOverhaul/BeforeAfter/{fn}",
                 "2026-12-03 17:36:00", "Stage 3 - Visual Overhaul Before/After", "realistic-visual-overhaul", "7a2edf7",
                 "BEFORE_AFTER", "ORIGINAL", f"Camera-matched Stage 3 Before/After still: {fn}",
                 "Before/After comparison", fn, "Camera-locked before/after capture pair.",
                 "EchoverseQARunner.cs", "BeforeAfter Stage 3", "Yes", "", "Side-by-side wipe comparison for YouTube edit.")

os.makedirs(f"{ARCHIVE_ROOT}/10_Recovery/Logs", exist_ok=True)
for lf in ["Temp/ImmersiveBenchmarkReport.txt", "Temp/StandaloneSoakLog.txt", "Temp/transcript_media_map.txt"]:
    if os.path.exists(lf):
        shutil.copy2(lf, f"{ARCHIVE_ROOT}/10_Recovery/Logs/{os.path.basename(lf)}")

csv_path = f"{ARCHIVE_ROOT}/FOOTAGE_INDEX.csv"
cols = list(records[0].keys())
with open(csv_path, "w", newline="", encoding="utf-8") as f:
    w = csv.DictWriter(f, fieldnames=cols)
    w.writeheader()
    w.writerows(records)

md_lines = [
    "# Echoverse — Development Footage Archive Index",
    "",
    f"Total Indexed Items: **{len(records)}** (`{sum(1 for r in records if r['Status'] == 'ORIGINAL')}` **ORIGINAL**, `{sum(1 for r in records if r['Status'] == 'REPRODUCED')}` **REPRODUCED**)",
    "",
    "| ID | Filename | Category | Status | Resolution | Duration / FPS | Commit | Stage | Resolved | Story / Description |",
    "|---|---|---|---|---|---|---|---|---|---|",
]
for r in records:
    md_lines.append(
        f"| `{r['UniqueID']}` | `{r['Filename']}` | {r['Category']} | **{r['Status']}** | `{r['Resolution']}` | `{r['Duration']}` / `{r['FrameRate']}` | `{r['GitCommit']}` | {r['DevelopmentStage']} | {r['Resolved']} | {r['Description']} |"
    )
with open(f"{ARCHIVE_ROOT}/FOOTAGE_INDEX.md", "w", encoding="utf-8") as f:
    f.write("\n".join(md_lines) + "\n")

print(f"ARCHIVED {len(records)} indexed items cleanly -> {csv_path}")
