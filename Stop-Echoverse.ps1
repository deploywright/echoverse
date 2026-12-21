$ErrorActionPreference = "SilentlyContinue"
$pidFile = Join-Path $env:LOCALAPPDATA "Echoverse\service_pids.json"
if (Test-Path $pidFile) {
    $map = Get-Content $pidFile -Raw | ConvertFrom-Json
    foreach ($prop in $map.PSObject.Properties) {
        $proc = Get-Process -Id ([int]$prop.Value) -ErrorAction SilentlyContinue
        if ($proc) {
            Stop-Process -Id $proc.Id -Force
            Write-Host "Stopped $($prop.Name) (PID $($prop.Value))"
        }
    }
    Remove-Item $pidFile -Force
}
# Cleanly free ports 8765 / 8766 if still bound by Python
foreach ($port in 8765, 8766) {
    $conns = Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue
    foreach ($c in $conns) {
        if ($c.OwningProcess -gt 0) {
            $p = Get-Process -Id $c.OwningProcess -ErrorAction SilentlyContinue
            if ($p -and $p.ProcessName -like "python*") {
                Stop-Process -Id $p.Id -Force
                Write-Host "Stopped listener on port $port ($($p.ProcessName) PID $($p.Id))"
            }
        }
    }
}
Write-Host "Echoverse services stopped."
