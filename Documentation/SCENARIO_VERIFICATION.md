# Echoverse — 21 Verified Scenarios Report (Scenarios 01–11 & A–J)

All 21 scenarios in `Assets/Echoverse/Scripts/Systems/WorldScenarioDirector.cs` execute through validated `WorldEngineHub.ExecuteAction(...)` requests and were verified live in PlayMode via `PlayModeWorldTests.All11Scenarios_RunCleanly_AndVerifyPhysicalOutcomes` (**Passed**, `27.37s`, `0` failures).

---

## 1. Preserved Environmental Scenarios (`01–11`)
| Code | Scenario | Verified Outcomes |
|---|---|---|
| **S01** | Dynamic Weather Showcase | Multi-phase Spring -> Overcast -> Heavy Rain -> Thunderstorm -> Dense Fog -> Clear (`CloudCoverage > 0.25f`) |
| **S02** | Upstream Water Release | Opens Highland Lake Water Gate (`WaterGateOpening > 0.9f`) -> boosts Waterfall (`> 0.35f`), River & Watermill |
| **S03** | Storm Chain Reaction | Heavy Rain + Strong Wind -> Fallable tree topple (`FallenTreesCount >= 1`), culvert blocked (`DrainageObstructed == true`), Low Road flooding (`> 0.01m`) |
| **S04** | Winter and Spring | Sub-zero Winter (`AmbientTempC < 0`, `SnowAccumulation > 0.05`) -> Spring thaw runoff |
| **S05** | Fire Versus Rain | Heavy rain extinguishes exposed campfire cleanly while Sheltered Hearth stays lit |
| **S06** | Living Forest | Mountain rockfall (`>= 1`) scatters deer/fox/stork wildlife (`WildlifeFleeingCount > 0`) before calming |
| **S07** | Mechanical World | High wind drives Windmill (`> 12 RPM`), open gate drives Waterwheel (`> 8 RPM`), Bell Tower toll |
| **S08** | Music Director | Plays CC0 tracks cleanly with 256-bin FFT spectrum reactivity while keeping rain/weather isolated (`RainIntensity == 0`) |
| **S09** | Night Celebration | Midnight festival lighting, sky lanterns, aurora sky & fireworks |
| **S10** | Persistent World | Combines fallen tree, rockfall debris & brush burn spot persisting across Sunset clear transition |
| **S11** | Free Sandbox | Composes Autumn light rain + wind + festival + rainbow + Epic track independently |

---

## 2. New Gameplay & Navigation Scenarios (`A–J`)
| Code | Scenario | Verified Outcomes |
|---|---|---|
| **A (`S12_A`)** | On-Foot Valley Exploration | Clears into default `ImmersiveExploration` 3P Spring daylight overlooking Settlement & Horse |
| **B (`S13_B`)** | Horseback Mountain Lake Trail | Mounts Explorer onto Bay Horse (`IsMounted == true`), sets `Canter` gait for Switchback ascent |
| **C (`S14_C`)** | Highland Lake Rowboat Voyage | Places Explorer at helm of `Boat_PlayableLake` (`IsBoating == true`) ready to steer across lake |
| **D (`S15_D`)** | Thunderstorm Startle & Shelter | Mounted Thunderstorm (`RainIntensity > 0.5f`) contrasting lightning startle vs lit Sheltered Hearth |
| **E (`S16_E`)** | Winter Freeze & Ice-Locked Boat | Winter Snowfall (`-9 C`, `SurfaceIceCoverage > 0.2f`) freezing Highland Lake around the moored boat |
| **F (`S17_F`)** | Low Road Flood & South Bypass | Obstructs Low Road culvert under Heavy Rain while riding cleanly across the dry South Timber Bridge Bypass |
| **G (`S18_G`)** | Sluice Gate Surge & River Boat | Opens Highland Gate (`> 0.9f`) & boards `Boat_PlayableRiver` (`IsBoating == true`) on downstream current |
| **H (`S19_H`)** | Night Lantern Trail & Aurora | Midnight ride through illuminated Settlement & Celebration Plaza under Aurora borealis |
| **I (`S20_I`)** | Living Forest Fox & Stork Safari | Golden hour (`17:30`) ground navigation toward Forest edge & wildlife |
| **J (`S21_J`)** | Multi-Mode Persistent Adventure | Autumn Light Rain preserved across `WorldDirectorMode` / Exploration transitions |
