[CmdletBinding(SupportsShouldProcess)]
param()
$ErrorActionPreference = "Stop"
$dir = Join-Path $env:LOCALAPPDATA "Echoverse\Owned"
if (!(Test-Path -LiteralPath $dir)) { return }
foreach ($file in Get-ChildItem -LiteralPath $dir -File -Filter "*.json") {
    $record = Get-Content -LiteralPath $file.FullName -Raw | ConvertFrom-Json
    if ($record.root -ne $PSScriptRoot -or $record.token -cnotmatch '^[0-9a-f]{32}$' -or
        $file.BaseName -ne $record.token -or $record.service -notin @('AudioAIService','NPCAIService')) { continue }
    $proc = Get-Process -Id $record.processId -ErrorAction SilentlyContinue
    if (!$proc -or $proc.Path -ne $record.path -or
        $proc.StartTime.ToUniversalTime().Ticks.ToString() -ne $record.started) {
        Write-Warning "Ignoring stale ownership record for $($record.service)"
        continue
    }
    if ($PSCmdlet.ShouldProcess("$($record.service) PID $($proc.Id)", "Request graceful shutdown")) {
        $signal = Join-Path $dir ($record.token + '.stop')
        [IO.File]::WriteAllText($signal, "stop")
        if (!$proc.WaitForExit(30000)) { throw "Shutdown pending. Ownership and signal retained." }
        Remove-Item -LiteralPath $file.FullName
        Remove-Item -LiteralPath $signal
        Write-Host "Stopped $($record.service)"
        if ($record.service -eq 'NPCAIService') {
            Write-Host "Managed llama-server (if running) shut down cleanly with NPCAIService lifespan; VRAM released." -ForegroundColor DarkGray
        }
    }
}
