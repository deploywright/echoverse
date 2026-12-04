# ECHOVERSE — Professional Art Direction

## 1. Visual Target & Aesthetic Positioning
Echoverse targets a **Semi-Realistic Natural Alpine Valley** aesthetic grounded in real-world landscape photography, alpine hydrology, and cohesive tactile PBR materials — explicitly rejecting flat-shaded low-poly cartoon foliage, untextured primitive structures, and engineering-prototype particles.

### Reference Baseline (Strict Separation Note)
Landscape composition, lighting depth, and atmospheric separation were informed by architectural/photography breakdowns (Alpine mountain valley vista photography: Lauterbrunnen / European alpine basin composition featuring towering rugged mountain walls, multi-tiered whitewater falls, dark-green conifer flanks, mossy river boulders, and slate/timber chalets; Golden Hour alpine alpenglow & cool morning shadow contrast). External visual references are documented only as design guidance and are NOT embedded or redistributed inside project assets or runtime builds.

## 2. World & Environment Composition
- **Silhouette & Horizon Hierarchy:**
  - *Background:* Multi-octave ridged alpine peaks peaking 95–118m in the northern range with crisp snow/rock line transitions and atmospheric aerial perspective.
  - *Midground:* Terraced highland lake basin perched behind a carved stone spillway (`Y ≈ 39.2m`), dropping through a jagged photogrammetry cliff amphitheater (`Region C`) into a forested valley bowl (`Region D`) and sweeping wildflower meadow (`Region E`).
  - *Foreground & Focal Hubs:* Winding clear river basin (`Region F`), textured timber/stone bridges over embankments (`Region G`), elevated windmill knoll (`Region H`), watermill beside flowing millrace (`Region I`), unified stone-and-timber village (`Region J`), sheltered forest campsite (`Region K`), and scenic highland overlook (`Region L`).
- **Ecological Placement Discipline:**
  - Dense multi-age conifer forests (`fir_tree_01`, `pine_tree_01`, saplings) hugging foothills and forest floor with rich understory (`fern_02`, shrubs, mossy rocks, deadfalls, stumps).
  - Deciduous broadleaf trees (`tree_small_02`, `jacaranda_tree`, `island_tree_01`) concentrated in sheltered valley lowlands and clearing margins so Autumn foliage color shifts and bare-winter transitions read naturally.
  - Zero trees planted above alpine treeline (`Y > 56m`), on cliffs steeper than `30 deg`, or inside roadbeds/water channels.
  - Shoreline boulders, semi-submerged river stones, and reeds soften every water-land boundary.

## 3. Material & Surface PBR Direction
- **Strict Full-Map PBR:** Terrain, cliff rock, masonry, wood planks, plaster, and props must pair `Albedo` + tangent/world-space `NormalGL` + calibrated `Roughness`/`Smoothness` + `Ambient Occlusion`.
- **Triplanar Cliff Integrity:** Vertical mountain faces and waterfall gorge rock must use world-space triplanar mapping so geological strata show crisp fracture normals without UV stretching.
- **Natural Roughness Discipline:**
  - Dry grass, forest soil, bark, and slate roofs remain matte (`smoothness 0.08–0.22`).
  - Wet soil and rain-slicked rock darken physically (`0.52–0.65x` albedo) with restrained damp sheen (`smoothness <= 0.68`) — never turning terrain into a uniform plastic mirror; high specularity (`0.90–0.96`) is reserved for standing puddles and open water.
- **Architectural Coherence:** Every rural structure blends stone foundations embedded cleanly into the slope (`-0.4m` skirt), weathered timber framing (`Wood`/`Planks`), plastered infill (`Plaster`), and weathered roofing tiles (`RoofingTiles`) — zero floating boxes, zero orphaned free-standing door walls.

## 4. Water & Waterfall Direction
- **Depth & Optical Realism:** Real-time depth buffer absorption from crystal-clear shallow turquoise/amber (refracted gravel riverbed & pebbles visible) to deep alpine slate-teal, Fresnel sky/cloud cubemap reflections, crisp shoreline/obstacle foam where depth `< 0.65m`, and feathered shore alpha (`0.0m` edge taper).
- **Waterfall Showpiece:** Stepped cliff rock ledges framed by wet mossy cliffs, multi-sheet curved whitewater cascade with directional scrolling aerated streaks, churning plunge pool apron, and soft low-opacity rolling mist (`alpha 0.07–0.16`) + fine sparkle spray droplets (eliminating solid giant particle spheres).

## 5. Lighting, Atmosphere & Day/Night Direction
- **Pipeline Calibration:** URP HDR, 4x MSAA, 4096px 4-cascade shadows (`220m` shadow distance), SSAO grounding contact shadows, ACES Filmic Tonemapping, restrained Bloom (`threshold 1.05`, `intensity 0.22`), dynamic Valley `ReflectionProbe`.
- **Clear Day:** High crisp sunlight, cool sky bounce, distinct foreground-to-mountain atmospheric depth.
- **Sunrise / Sunset:** Warm low-angle golden directional illumination balanced against cool slate-violet ambient shadows — preserving natural foliage greens and deep water tones without a flat orange color cast.
- **Nighttime:** Readable moonlit mountain & canopy silhouettes, starfield, subtle cool ground ambient, and inviting warm local illumination radiating from lanterns, cabin windows, and campfires.
- **Storm:** Overcast storm clouds with dark bellies, moody high-contrast slate lighting, momentary branching 3D lightning bolts illuminating peaks, and rain-streak sheets matched to wet/puddle ground response.

## 6. VFX, Wildlife & UI Direction
- **VFX Discipline:** Dedicated textures per phenomenon (`RainStreak`, `SoftMistNoise`, `FireFlame`, `SparkEmber`, `Snowflake`, `AutumnLeaf`, `SplashDroplet`, `FireworkStar`) — zero generic oversized white circles.
- **Wildlife Readability:** Properly scaled, earth-aligned terrestrial animals and clearly visible river fish/soaring birds with smooth locomotion, no ground sinking, and zero snap turns.
- **UI/UX Direction:** Modern understated dark-glass desktop controls (`>= 80%` unobstructed viewport on Sandbox, `100%` clean viewport toggle in Presentation Mode), crisp typography, quick action search, quality presets (`Low`, `Medium`, `High`, `Cinematic`), and scannable causal Event Timeline.

## 7. Production Acceptance Gates
- **Target Baseline:** Minimum **L4 (Believable)** across all 16 systems; **L5 (Presentation Ready)** across the primary showcase regions (`Mountain Vista`, `Highland Lake`, `Waterfall`, `Forest`, `Settlement`, `Campsite`, `Night Celebration`).
- Every hero asset must pass isolated day/night visual inspection before valley placement, and every region must pass static + runtime motion verification at High/Cinematic settings.
