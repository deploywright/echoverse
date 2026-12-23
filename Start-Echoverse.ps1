param(
    [string]$Python = "python",
    [switch]$LaunchUnity,
    [switch]$SkipOllama,
    [switch]$UseOllama,
    [switch]$CheckOnly
)
$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$logDir = Join-Path $env:LOCALAPPDATA ("Echoverse\Launch\" + (Get-Date -Format "yyyyMMdd_HHmmss"))
New-Item -ItemType Directory -Path $logDir -Force | Out-Null

function Test-HttpJson([string]$Url, [int]$TimeoutSec = 3) {
    try { return Invoke-RestMethod -Uri $Url -TimeoutSec $TimeoutSec }
    catch { return $null }
}

Write-Host "=== ECHOVERSE ONE-COMMAND LAUNCHER ===" -ForegroundColor Cyan

# 1. Dependency checks
$pyCmd = Get-Command $Python -ErrorAction SilentlyContinue
if (-not $pyCmd) { throw "Python not found ('$Python'). Install Python 3.11+ and add it to PATH." }
$pyPath = $pyCmd.Source
Write-Host "[OK] Python: $pyPath" -ForegroundColor Green

$missingPkgs = & $pyPath -c "import importlib.util as u; req=['fastapi','uvicorn','httpx','onnxruntime','tokenizers','numpy','soundfile','scipy','faster_whisper','piper']; m=[p for p in req if not u.find_spec(p)]; print(','.join(m))"
if ($missingPkgs) {
    Write-Warning "Missing Python packages: $missingPkgs. Run: pip install -r AudioAIService\requirements.txt -r NPCAIService\requirements.txt"
} else {
    Write-Host "[OK] Core Python dependencies verified." -ForegroundColor Green
}

# 2. Check LLM runtime (default: scene-bound CUDA llama-server + Piper TTS; -UseOllama preserves fallback)
$npcCfgPath = Join-Path $root "NPCAIService\config.json"
$npcCfg = $null
if (Test-Path -LiteralPath $npcCfgPath) {
    try { $npcCfg = Get-Content -LiteralPath $npcCfgPath -Raw | ConvertFrom-Json } catch { $npcCfg = $null }
}
$llmProvider = if ($UseOllama) { "ollama" } elseif ($npcCfg -and $npcCfg.llm -and $npcCfg.llm.provider) { [string]$npcCfg.llm.provider } else { "ollama" }
$llmModel = if ($npcCfg -and $npcCfg.llm -and $npcCfg.llm.model) { [string]$npcCfg.llm.model } else { "qwen3:4b-instruct" }
$ttsEngine = if ($npcCfg -and $npcCfg.tts -and $npcCfg.tts.engine) { [string]$npcCfg.tts.engine } else { "sapi" }

function Resolve-OllamaGgufPath([string]$ModelName, [string]$ExplicitPath) {
    if ($ExplicitPath) {
        $p = if ([IO.Path]::IsPathRooted($ExplicitPath)) { $ExplicitPath } else { Join-Path (Join-Path $root "NPCAIService") $ExplicitPath }
        if (Test-Path -LiteralPath $p) { return $p }
    }
    $parts = $ModelName -split ":", 2
    $repo = $parts[0]
    $tag = if ($parts.Count -gt 1) { $parts[1] } else { "latest" }
    $dirs = @((Join-Path $env:USERPROFILE ".ollama\models"))
    if ($env:OLLAMA_MODELS -and ($dirs -notcontains $env:OLLAMA_MODELS)) { $dirs += $env:OLLAMA_MODELS }
    foreach ($base in $dirs) {
        $manifestPath = if ($repo.Contains("/")) {
            Join-Path $base ("manifests\registry.ollama.ai\" + ($repo -replace "/","\") + "\$tag")
        } else {
            Join-Path $base "manifests\registry.ollama.ai\library\$repo\$tag"
        }
        if (-not (Test-Path -LiteralPath $manifestPath)) { continue }
        try {
            $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
            $layer = $manifest.layers | Where-Object { $_.mediaType -eq "application/vnd.ollama.image.model" } | Select-Object -First 1
            if ($layer -and $layer.digest) {
                $blob = Join-Path $base ("blobs\" + ($layer.digest -replace ":","-"))
                if (Test-Path -LiteralPath $blob) { return $blob }
            }
        } catch {}
    }
    return $null
}

$llamaReady = $false
if ($llmProvider -eq "llama_server" -and -not $UseOllama) {
    $binRel = if ($npcCfg -and $npcCfg.llm -and $npcCfg.llm.llama_server_bin) { [string]$npcCfg.llm.llama_server_bin } else { "bin/llama/llama-server.exe" }
    $llamaBin = if ([IO.Path]::IsPathRooted($binRel)) { $binRel } else { Join-Path (Join-Path $root "NPCAIService") $binRel }
    $ggufPath = Resolve-OllamaGgufPath $llmModel ([string]($npcCfg.llm.gguf_path))
    $slots = if ($npcCfg.llm.max_parallel_slots) { $npcCfg.llm.max_parallel_slots } else { 6 }
    $lifecycle = if ($npcCfg.llm.managed_lifecycle) { $npcCfg.llm.managed_lifecycle } else { "scene_bound" }
    $llamaUrl = if ($npcCfg.llm.base_url) { [string]$npcCfg.llm.base_url } else { "http://127.0.0.1:8080" }
    if ((Test-Path -LiteralPath $llamaBin) -and $ggufPath) {
        $llamaReady = $true
        Write-Host "[OK] llama-server CUDA ready ($lifecycle, $slots slots, $llamaUrl). Model: $llmModel -> $ggufPath" -ForegroundColor Green
    } else {
        if (-not (Test-Path -LiteralPath $llamaBin)) { Write-Warning "llama-server.exe missing at $llamaBin" }
        if (-not $ggufPath) { Write-Warning "Local GGUF for '$llmModel' not found in $env:USERPROFILE\.ollama\models or OLLAMA_MODELS." }
        Write-Warning "Pass -UseOllama to fall back to Ollama, or install llama-server CUDA binary before launching."
    }
    if ($ttsEngine -eq "piper") {
        $piperDir = Join-Path $root "NPCAIService\models\piper"
        $piperModels = if (Test-Path -LiteralPath $piperDir) { @(Get-ChildItem -LiteralPath $piperDir -Filter "*.onnx" -File) } else { @() }
        if ($piperModels.Count -gt 0) {
            Write-Host "[OK] Piper ONNX CPU TTS ready ($($piperModels.Count) voice model(s), 0 MB VRAM)." -ForegroundColor Green
        } else {
            Write-Warning "No Piper *.onnx voice models found in $piperDir — run: python NPCAIService\download_models.py"
        }
    }
} elseif (-not $SkipOllama) {
    $ollamaTags = Test-HttpJson "http://127.0.0.1:11434/api/tags"
    if (-not $ollamaTags -and -not $CheckOnly) {
        $ollamaScript = Join-Path $root "NPCAIService\start_ollama_slots.ps1"
        if (Test-Path $ollamaScript) {
            Write-Host "Starting Ollama with parallel slots..."
            Start-Process powershell -ArgumentList "-NoProfile","-ExecutionPolicy","Bypass","-File",$ollamaScript -WindowStyle Hidden | Out-Null
            $deadline = (Get-Date).AddSeconds(35)
            do { Start-Sleep -Milliseconds 500; $ollamaTags = Test-HttpJson "http://127.0.0.1:11434/api/tags" } until ($ollamaTags -or (Get-Date) -gt $deadline)
        }
    }
    if ($ollamaTags) {
        $names = @($ollamaTags.models | ForEach-Object { $_.name })
        Write-Host "[OK] Ollama online. Models: $($names -join ', ')" -ForegroundColor Green
        if ($names -notcontains $llmModel) {
            Write-Warning "Recommended model '$llmModel' not found in Ollama."
        }
    } else {
        Write-Warning "Ollama offline on 127.0.0.1:11434 — NPCAIService will use safe deterministic fallback."
    }
}

if ($CheckOnly) {
    Write-Host "CheckOnly complete. LLM=$llmProvider LlamaReady=$llamaReady TTS=$ttsEngine AudioAI=$([bool](Test-HttpJson 'http://127.0.0.1:8765/health')) NPCAI=$([bool](Test-HttpJson 'http://127.0.0.1:8766/health'))"
    exit 0
}

# 3. Start AudioAIService (8765) & NPCAIService (8766) through the ownership launcher
$ownedDir = Join-Path $env:LOCALAPPDATA "Echoverse\Owned"
New-Item -ItemType Directory -Force -Path $ownedDir | Out-Null
$launcher = Join-Path $root "Scripts\owned_service.py"
if (!(Test-Path -LiteralPath $launcher)) { throw "Missing service launcher: $launcher" }

function Start-ServiceIfNeeded([string]$Folder, [int]$Port) {
    $h = Test-HttpJson "http://127.0.0.1:$Port/health"
    if ($h) {
        Write-Host "[OK] $Folder already online on port $Port" -ForegroundColor Green
        return
    }
    $token = [guid]::NewGuid().ToString("N")
    $work = Join-Path $root $Folder
    $recordPath = Join-Path $ownedDir "$token.json"
    $proc = Start-Process -FilePath $pyPath -WorkingDirectory $work -WindowStyle Hidden `
        -ArgumentList "-u",$launcher,$Folder,$token -PassThru `
        -RedirectStandardOutput "$logDir\$Folder.log" -RedirectStandardError "$logDir\$Folder.err"
    $deadline = (Get-Date).AddSeconds(90)
    try {
        do {
            Start-Sleep -Milliseconds 500
            if ($proc.HasExited) { throw "$Folder exited early. Check $logDir\$Folder.err" }
            $h = Test-HttpJson "http://127.0.0.1:$Port/health"
        } until ($h -or (Get-Date) -gt $deadline)
        if (-not $h) { throw "$Folder timed out waiting for /health on port $Port" }
        $proc.Refresh()
        $record = [ordered]@{
            root = $root
            token = $token
            service = $Folder
            processId = $proc.Id
            path = $proc.Path
            started = $proc.StartTime.ToUniversalTime().Ticks.ToString()
        }
        $record | ConvertTo-Json | Set-Content -LiteralPath $recordPath -Encoding UTF8
        Write-Host "[OK] $Folder started (PID $($proc.Id)) on port $Port" -ForegroundColor Green
    } catch {
        if (!$proc.HasExited) { try { Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue } catch {} }
        Remove-Item -LiteralPath $recordPath -Force -ErrorAction SilentlyContinue
        throw
    }
}

Start-ServiceIfNeeded "AudioAIService" 8765
Start-ServiceIfNeeded "NPCAIService" 8766

# 4. Optionally launch Unity Editor on the Echoverse project
if ($LaunchUnity) {
    $unityExe = "C:\Program Files\Unity\Hub\Editor\6000.3.29f1\Editor\Unity.exe"
    if (Test-Path $unityExe) {
        Write-Host "Launching Unity 6000.3.29f1..."
        Start-Process -FilePath $unityExe -ArgumentList "-projectPath",$root | Out-Null
    } else {
        Write-Warning "Unity executable not found at $unityExe"
    }
}

Write-Host "Logs: $logDir" -ForegroundColor DarkGray
Write-Host "Run .\Stop-Echoverse.ps1 to stop launched services cleanly." -ForegroundColor Cyan
