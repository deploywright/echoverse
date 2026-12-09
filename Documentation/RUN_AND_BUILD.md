# Echoverse Professional World — Run & Build Guide

## 1. Canonical Scene & Standalone Release Build
- **Canonical Scene:** `Assets/Echoverse/Scenes/ProfessionalWorld/Echoverse_ProfessionalWorld.unity` (index `0` in `ProjectSettings/EditorBuildSettings.asset`).
- **Release Executable:** `Builds/ProfessionalWorld/Echoverse.exe` (Windows x64, Direct3D 12 / URP `17.3.0`, Unity `6000.3.29f1`).
- **Preserved Historical Builds (untouched):**
  - `Builds/Echoverse.exe`
  - `Builds/RealisticOverhaul/Echoverse.exe`
  - `Builds/ImmersiveRealisticWorld/Echoverse.exe`
  - `Builds/RealisticLivingWorld/Echoverse.exe`

## 2. Rebuilding from Unity CLI
```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.29f1\Editor\Unity.exe" `
  -batchmode -quit `
  -projectPath "D:\app\deploywright\echoverse\echoverse" `
  -executeMethod "Echoverse.EditorTools.EchoverseProfessionalWorldBuilder.BuildProfessionalWorldRelease" `
  -logFile "D:\app\deploywright\echoverse\echoverse\Logs\BuildProWorld.log"
```
This automatically rebakes the 2048x2048 control map, enforces URP prefab/scene materials on `Tree_ProFir_A/B` and `Tree_MatureFir_B/C`, updates `Mat_MeadowGrass3D.mat`, syncs `Horse_Rideable` spawn and saddle/seat coordinates, verifies `DevelopmentFootage/` archive integrity before and after build, and writes `Builds/ProfessionalWorld/Echoverse.exe`.

To rebuild hero Blender assets (`Scripts/build_professional_assets.py`) before building prefabs and release:
```powershell
& "C:\Program Files\Blender Foundation\Blender 4.4\blender.exe" --background --python Scripts/build_professional_assets.py -- --only horse,rowboat
```

## 3. Running Interactive Play, 10-Minute Foreground Soak, or Audio-Muxed Showcase Capture
- **Interactive Play:** Launch `Builds\ProfessionalWorld\Echoverse.exe` directly (`WASD` move, `Shift` sprint/gait, `V` 1P/3P camera, `E` mount/board/interact, `H` whistle horse, `Tab` controls, `F3` scenarios, `F4` modes, `F8`/`F9`/`F10` DevFootageRecorder).
- **Foreground 1080p High Active Soak Test (`>= 600s`):**
```powershell
Start-Process -FilePath "D:\app\deploywright\echoverse\echoverse\Builds\ProfessionalWorld\Echoverse.exe" `
  -ArgumentList @("-force-d3d12", "-screen-width", "1920", "-screen-height", "1080", "-screen-fullscreen", "0", "-immersiveSoakTest", "605") `
  -WindowStyle Normal -Wait
```
- **Automated 1080p H.264+AAC Showcase Clip Capture (adds `-recordShowcaseClip`):**
```powershell
Start-Process -FilePath "D:\app\deploywright\echoverse\echoverse\Builds\ProfessionalWorld\Echoverse.exe" `
  -ArgumentList @("-screen-width", "1920", "-screen-height", "1080", "-screen-fullscreen", "0", "-immersiveSoakTest", "75", "-recordShowcaseClip") `
  -WindowStyle Normal -Wait
```

## 4. Running Automated Tests
```powershell
# EditMode
& "C:\Program Files\Unity\Hub\Editor\6000.3.29f1\Editor\Unity.exe" -batchmode -projectPath "D:\app\deploywright\echoverse\echoverse" -runTests -testPlatform EditMode -testResults "D:\app\deploywright\echoverse\echoverse\Logs\EditModeResults.xml"
# PlayMode
& "C:\Program Files\Unity\Hub\Editor\6000.3.29f1\Editor\Unity.exe" -batchmode -projectPath "D:\app\deploywright\echoverse\echoverse" -runTests -testPlatform PlayMode -testResults "D:\app\deploywright\echoverse\echoverse\Logs\PlayModeResults.xml"
```
