param(
    [string]$Model = "qwen3:4b-instruct",
    [string]$ModelsDir = "$env:USERPROFILE\.ollama\models",
    [string]$GgufPath = "",
    [int]$Port = 8080,
    [int]$ParallelSlots = 6,
    [int]$CtxPerSlot = 2048,
    [int]$GpuLayers = 99,
    [string]$KvCacheType = "q8_0",
    [int]$ReasoningBudget = 0
)

$ErrorActionPreference = "Stop"
$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$llamaExe = Join-Path $scriptDir "bin\llama\llama-server.exe"

if (-not (Test-Path -LiteralPath $llamaExe)) {
    throw "llama-server.exe not found at $llamaExe"
}

if (-not $GgufPath) {
    $parts = $Model -split ":", 2
    $repo = $parts[0]
    $tag = if ($parts.Count -gt 1) { $parts[1] } else { "latest" }
    $manifestPath = if ($repo.Contains("/")) {
        Join-Path $ModelsDir "manifests\registry.ollama.ai\$($repo -replace '/','\')\$tag"
    } else {
        Join-Path $ModelsDir "manifests\registry.ollama.ai\library\$repo\$tag"
    }
    if (-not (Test-Path -LiteralPath $manifestPath)) {
        throw "Ollama manifest not found: $manifestPath"
    }
    $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
    $layer = $manifest.layers | Where-Object { $_.mediaType -eq "application/vnd.ollama.image.model" } | Select-Object -First 1
    if (-not $layer) { throw "No model layer found in $manifestPath" }
    $blobName = ($layer.digest -replace ":", "-")
    $GgufPath = Join-Path $ModelsDir "blobs\$blobName"
}

if (-not (Test-Path -LiteralPath $GgufPath)) {
    throw "GGUF model blob not found: $GgufPath"
}

$totalCtx = $CtxPerSlot * $ParallelSlots
Write-Host "Starting llama-server (CUDA):" -ForegroundColor Cyan
Write-Host "  Binary         : $llamaExe"
Write-Host "  GGUF           : $GgufPath"
Write-Host "  Endpoint       : http://127.0.0.1:$Port"
Write-Host "  Parallel Slots : $ParallelSlots (ctx/slot=$CtxPerSlot, total=$totalCtx)"
Write-Host "  GPU Layers     : $GpuLayers"
Write-Host "  KV Cache       : $KvCacheType (FlashAttention=on)"

& $llamaExe `
    -m $GgufPath `
    --host 127.0.0.1 `
    --port $Port `
    -np $ParallelSlots `
    -c $totalCtx `
    -ngl $GpuLayers `
    -fa on `
    -ctk $KvCacheType `
    -ctv $KvCacheType `
    -cb `
    --cache-prompt `
    --slots `
    --reasoning-budget $ReasoningBudget
