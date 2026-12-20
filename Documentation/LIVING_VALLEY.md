# Living Valley • ProfessionalWorld

## Reopen the world

1. Fetch the branch `codex/living-valley` with Git LFS installed and run `git lfs pull`.
2. Open the project with Unity 6000.3.29f1. Open `Assets/Echoverse/Scenes/ProfessionalWorld/Echoverse_ProfessionalWorld.unity`.
3. Enter Play Mode. The additional terrain, planting and market are constructed at runtime by the LivingValley prefab in Resources. Existing Windows executables predate this change.
4. Visit the well at X 96, Z -76. Set afternoon clear weather, then heavy rain, then clear. The six residents here return under two awnings and leave again. Check Orchard End (109, -124) and Mill Hill (-122, -159) for three workers per site, including a produce carrier. Snow, hail, strong wind and closing hours also request shelter. Fog and ice slow the walk. Residents share the explorer rig and use short authored lanes. They have no language or sound model.
5. Inspect the high lake from X 38, Y 42, Z 122 looking at (-20,47,148). The northern pass extends to Z 546. For an aerial view use (-65,154,166) facing (2,124,326).

## Cottage inspection

At runtime CottageWorkshop fits the nine House_1 and House_2 shells under the three cottage prefabs. The bay, shutters, entrance and lamp are batched by material. Door trim remains a child of the moving hinge. The two cottages without door pivots only receive the fixed details. The facade dimensions and nine source material slots are specific to these imported meshes. Recheck after replacing a house model. The interiors are not accessible.

Check the entry at (116, 13.58, -116) and the adjacent yard at (102, 13.58, -116) in daylight and at 20:30. The four oak casks are beside the approaches to the two hamlets. Check that none intersects the vendor lanes. The window and entrance lights should follow VillageLightsOn, including fog, festivals and lighting outages.

## Market motion

The LivingValley prefab references the Mesh2Motion interaction skeleton, Interact and Idle_Subtle. The fourteen original animation GLBs require the Meshopt package pinned in Packages/manifest.json. In a new checkout, let Unity resolve packages before inspecting the prefab. The two clips are sampled once on a temporary rig. Vendor reaches and resting left arms use the sampled directions, with the explorer animator retaining the lower body. Each vendor lifts one apple and returns it to the counter. A seeded sequence varies the intervals. Fingers are part of the explorer mesh and do not individually curl.

## Verification

Run `Echoverse.Tests.PlayMode.LivingValleyTests` in Unity Test Runner. It checks mesh height and collision on both sides of the original northern seam, heavy rain shelter and departure after clearing. On 764e7cb the expanded test passed in 41.21 seconds. It checked four fruit lifts, return of the samples under rain, wind shelter, reopening in fog and night closure. It checks all twelve returned and moved after reopening. It does not measure animation quality. In a separate Play Mode probe on 5926a1e all 3,116 ground rays hit, with maximum absolute error 0.000107 m. This does not certify all traversal routes.

## Scope and known limits

* The north tiles are cloned in memory. Their authored grid is 513 by 513 per tile with unit scale. Recheck grid layout before regenerating terrain. Existing baked navigation does not cover the new pass.
* The high-water reflection samples screen-space depth and opaque color. Off-screen objects fall back to sky. Check edge artifacts in motion and profile on target hardware before recording.
* Each stall has a vendor with a short route and a longer counter shift, a porter carrying a pail and a buyer who lingers away from the counter. These are scripted loops. Resident routes are local. They do not navigate arbitrary obstacles or enter house interiors. The three settlements use separate shelter positions. The two new hamlets have a graded surface and reuse cottage models from the project.
* The period setting is a fictional alpine community around 1800. ValleyTailor edits a runtime mesh copy, preserving the explorer skeleton and motions while varying resident jaw, cheek and nose proportions. The clothing profiles are specific to EchoverseHiker. ChestnutGroom uses EchoverseHorse_Pro bind poses. Recheck both before replacing the source rigs.
* Orchard generates shared pear meshes at startup. No extra asset downloads or new audio clips are required. Use Play Mode for visual inspection.
* The raw before/after PNGs live in the local DevelopmentFootage archive. Only the two indexes are versioned. Copy the separate archive backup for editing on another machine.
