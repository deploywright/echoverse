param(
    [string]$Python = "python",
    [switch]$LaunchUnity,
    [switch]$SkipOllama,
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

$missingPkgs = & $pyPath -c "import importlib.util as u; req=['fastapi','uvicorn','httpx','onnxruntime','tokenizers','numpy','soundfile','scipy','faster_whisper']; m=[p for p in req if not u.find_spec(p)]; print(','.join(m))"
if ($missingPkgs) {
    Write-Warning "Missing Python packages: $missingPkgs. Run: pip install -r AudioAIService\requirements.txt -r NPCAIService\requirements.txt"
} else {
    Write-Host "[OK] Core Python dependencies verified." -ForegroundColor Green
}

# 2. Check / start Ollama (single shared engine, 3 parallel slots, q8_0 KV cache)
if (-not $SkipOllama) {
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
        if ($names -notcontains "qwen3:4b-instruct") {
            Write-Warning "Recommended model 'qwen3:4b-instruct' not found in Ollama."
        }
    } else {
        Write-Warning "Ollama offline on 127.0.0.1:11434 — NPCAIService will use safe deterministic fallback."
    }
}

if ($CheckOnly) {
    Write-Host "CheckOnly complete. AudioAI=$([bool](Test-HttpJson 'http://127.0.0.1:8765/health')) NPCAI=$([bool](Test-HttpJson 'http://127.0.0.1:8766/health'))"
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
