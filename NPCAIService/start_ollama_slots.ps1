param(
    [string]$ModelsDir = "$env:USERPROFILE\.ollama\models",
    [int]$NumParallel = 3,
    [int]$MaxLoadedModels = 1,
    [string]$KvCacheType = "q8_0"
)

$ErrorActionPreference = "Stop"

$ollamaCmd = (Get-Command ollama -ErrorAction SilentlyContinue).Source
if (-not $ollamaCmd) {
    $fallback = "D:\nimnegah-runtime\ollama-app\ollama.exe"
    if (Test-Path $fallback) { $ollamaCmd = $fallback }
}
if (-not $ollamaCmd) {
    throw "Ollama executable not found."
}

$env:OLLAMA_MODELS = $ModelsDir
$env:OLLAMA_NUM_PARALLEL = "$NumParallel"
$env:OLLAMA_MAX_LOADED_MODELS = "$MaxLoadedModels"
$env:OLLAMA_FLASH_ATTENTION = "1"
$env:OLLAMA_KV_CACHE_TYPE = $KvCacheType
$env:OLLAMA_HOST = "127.0.0.1:11434"

Write-Host "Starting Ollama serve:"
Write-Host "  Binary                 : $ollamaCmd"
Write-Host "  OLLAMA_MODELS          : $env:OLLAMA_MODELS"
Write-Host "  OLLAMA_NUM_PARALLEL    : $env:OLLAMA_NUM_PARALLEL"
Write-Host "  OLLAMA_MAX_LOADED      : $env:OLLAMA_MAX_LOADED_MODELS"
Write-Host "  OLLAMA_FLASH_ATTENTION : $env:OLLAMA_FLASH_ATTENTION"
Write-Host "  OLLAMA_KV_CACHE_TYPE   : $env:OLLAMA_KV_CACHE_TYPE"

& $ollamaCmd serve
