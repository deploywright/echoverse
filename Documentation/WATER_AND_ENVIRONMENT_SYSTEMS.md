# Echoverse — Water, Weather, Seasons & 16 Connected Environmental Systems

All 16 interconnected systems remain cleanly owned inside `WorldSimulationCore` & `WorldEngineHub`, synchronized identically across all 4 experience modes.

---

## 1. Water Shader Upgrade (`Assets/Echoverse/Shaders/EchoverseValleyWater.shader`)
- **Dual Gerstner-Style Micro-Waves:** Two non-collinear propagating wave trains modulated dynamically by `_ValleyWindStrength` and `_ValleyWaterFlow`, and smoothly damped down (`1.0 - _ValleyIceCoverage * 0.92`) as ice freezes across winter lakes/rivers.
- **Shore & Obstacle Contact Foam:** High-resolution depth-buffer edge detection (`waterDepth < 0.24m`) produces an organic animated shore/boulder/dock contact foam line alongside midstream turbulence froth and live raindrop ripple rings (`_ValleyRain`).
- **Time-of-Day Luminance-Attenuated IBL Reflections:** Fresnel sky reflection (`GlossyEnvironmentReflection`) scales smoothly with `dayNightVis` derived from sun/moon and spherical harmonics irradiance, preventing unrealistic bright cyan reflections during midnight skies.
- **Winter Cracked Ice Freeze:** `SurfaceIceCoverage` transitions smoothly into normal-mapped cracked ice (`_IceTex`, `_IceNorm`) that physically locks playable boats in Exploration mode (`BoatController.IsFrozenInIce`).
- **Multi-Layered Waterfall Curtain:** Inner aerated core + flanking cascades with crest foam, plunge foam, and falling specular glints driven directly by `WaterGateOpening` -> `WaterfallFlow`.

---

## 2. Preserved & Integrated Physical Systems
- **Conservative Hydrology Ledger:** Continuous tracking of rainfall + snowmelt inflow against Highland Lake storage, River Basin volume, Flood Basin accumulation, soil absorption, and valley outflow (`WaterBalance.ResidualError`).
- **Vegetation & Seasons (`ValleyVegetationController.cs`):** Updated to tint real Poly Haven conifer `twigs` & broadleaf `leaves` materials cleanly across Spring, Summer, deep Autumn oranges/ochres, and Winter frost.
- **Wildlife Living Agents (`WildlifeSimulationController.cs`):** Incorporates skeletally animated `Wildlife_FoxReal` (`Fox_Khronos.glb` `Survey`/`Walk`/`Run`) alongside Storks, Birds, Deer, Stags, Wolves, Bees, and River Trout reacting to storms, rockfalls, and twilight fireflies.
