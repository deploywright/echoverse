# Echoverse — Art Direction & Visual Craft Standard

## 1. Visual Identity & Genre Anchor
**Target Style:** Grounded Realistic Outdoor Alpine Valley Sandbox (clean semi-realistic daylight, twilight, storm, and winter PBR aesthetics grounded in physical scale, natural atmospheric perspective, and coherent material response).

**Comparable Visual Quality Benchmarks:**
- *Red Dead Redemption 2* (grounded equestrian weight, mountain switchback trail readability, weathered timber/stone materials, layered atmospheric haze)
- *theHunter: Call of the Wild* (real botanical conifer/broadleaf canopy silhouettes, ground cover density, readable footpath wear)
- *Kingdom Come: Deliverance* (natural river valley framing, rustic stone bridges, millrace wood & masonry, crisp first/third-person outdoor lighting)

**Explicit Anti-Patterns Rejected:**
- Procedural low-poly cones, cylinders, or spheres masquerading as trees (`EchoverseRealisticTreeGenerator` primitive cylinder placement retired from active valley scene)
- Unconnected diorama islands with cliffs blocking player/horse access to major water landmarks (Highland Lake)
- Plastic specular sheen or saturated neon lighting (`Emission` or flat tint washes)
- Oversized simulation HUD sidebars covering 30%+ of the viewport during default exploration

---

## 2. World Proportions & Human/Horse Scale Discipline
Every environment prop, trail width, doorway, and water crossing is calibrated to **real physical character & equestrian proportions**:
- **Player Character (`EchoverseRanger`):** `~1.78m` standing eye/crown height, capsule radius `0.34m`, ground-anchored boots (`minY == 0.0`).
- **Rideable Horse (`EchoverseHorse` + `EchoverseSaddle`):** `~1.62m` withers height, `~2.35m` nose-to-tail length, capsule radius `0.55m`, rider seat anchored naturally in saddle seat pocket.
- **Trails & Bridges:** Minimum `4.2m–6.0m` walkable/rideable width so horse turning and dismount clearance never snag on rocks or tree trunks; max walkable trail slope `<= 16°`.
- **Alpine Conifers & Broadleafs:** Real Poly Haven photogrammetry specimens scaled cleanly between `4.2m` (young pines), `5.8–6.4m` (mid-fir), `7.6–8.8m` (broadleaf valley trees), and `10.2–13.0m` (mature conifers).
- **Boats & Docks:** Rowboats (`~4.4m` length x `1.45m` beam) moored directly alongside step-onto timber docks (`height ~0.45m` above resting waterline).

---

## 3. Biome Palette & Terrain Material Stratification
Expanding the valley from `600m x 600m` to **`900m x 900m` (`MaxHeight = 145m`)** supports true foreground/midground/background layering across 6 physically grounded terrain layers:
1. **Alpine Grass & Meadow Turf:** Subtle desaturated olive/sage-emerald (`AmbientCG Grass001` 2K), darkened cleanly with surface wetness and cooled under frost.
2. **Valley Forest Soil & Trail Bed:** Warm umber/loam & packed gravel along carved `WorldRouteGraph` trails and wheel tracks.
3. **Granite Cliff & Eroded Ridge Rock:** Cool slate/charcoal stratified rock (`AmbientCG Rock020` / `PolyHaven`), exposed dynamically wherever terrain slope exceeds `~26°` and along glacial cirques.
4. **Riverbed & Cobble Gravel:** Smooth stone cobble & silt visible cleanly beneath shallow clear water refractions.
5. **Winter & High-Elevation Snow:** Crisp diffuse alpine snowpack driven live by elevation + ambient temperature + snowfall channels.

---

## 4. Water, Sky, Atmosphere & Post-Processing
- **Atmosphere & Lighting:** Single coherent HDRI skybox pipeline per time-of-day (`PureSky 2K EXR`), directional sun/moon casting cascaded URP shadows (`4 cascades`, smooth bias), soft distance height-fog matching horizon tone, neutral ACES tonemapping, and zero unmotivated bloom halos.
- **Water (`EchoverseValleyWater.shader`):** Dual scrolling ripple normals, Beer-Lambert depth absorption (`ShallowColor` -> `DeepColor`), shoreline/obstacle foam feathering, Gerstner micro-waves damped smoothly by ice coverage, sun/moon specular sparkle, luminance-attenuated sky IBL reflections (no bright blue reflection at midnight), and winter cracked ice freeze overlay.
