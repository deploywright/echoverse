param([string]$Python = "python")
$ErrorActionPreference = "Stop"
$pythonPath = (Get-Command $Python).Source
$logs = Join-Path $env:LOCALAPPDATA ("Echoverse\AI\" + (Get-Date -Format "yyyyMMdd_HHmmss_fff"))
New-Item -ItemType Directory -Path $logs -Force | Out-Null

function Read-ValleyHealth([int]$Port) {
    try { Invoke-RestMethod -Uri "http://127.0.0.1:$Port/health" -TimeoutSec 3 }
    catch { return $null }
}

function Start-ValleyBackend([string]$Name, [int]$Port) {
    $state = Read-ValleyHealth $Port
    if (!$state) {
        $process = Start-Process -FilePath $pythonPath -WorkingDirectory (Join-Path $PSScriptRoot $Name) `
            -WindowStyle Hidden -ArgumentList "-u","server.py" -PassThru `
            -RedirectStandardOutput "$logs\$Name.log" -RedirectStandardError "$logs\$Name.err"
        Write-Host "$Name PID $($process.Id)"
        $deadline = (Get-Date).AddMinutes(2)
        do {
            Start-Sleep -Milliseconds 500
            if ($process.HasExited) { throw "$Name stopped. Check $logs\$Name.err" }
            $state = Read-ValleyHealth $Port
        } until ($state -or (Get-Date) -gt $deadline)
    }
    if ($state.type -ne "service_status") { throw "Unexpected response on port $Port. See $logs" }
    if ($Name -eq "AudioAIService") {
        if (!$state.models.whisper -or !$state.models.minilm -or !$state.models.yamnet) {
            Write-Warning ($state.model_errors | ConvertTo-Json -Compress)
        }
        Write-Host "Audio mode $($state.mode)"
    } else {
        if (!$state.llm.reachable -or $state.llm.available_models -notcontains $state.llm.model) {
            Write-Warning "Check Ollama and $($state.llm.model). Resident fallback may be active."
        }
        Write-Host "$($state.npc_count) residents, model $($state.llm.model)"
    }
}

Write-Host "Logs for newly launched services in $logs"
Start-ValleyBackend AudioAIService 8765
Start-ValleyBackend NPCAIService 8766
