Set-Location 'D:\github-code\game test'
$ErrorActionPreference = 'Stop'

# Limit .NET worker concurrency for Unity's internal Csc/UnityLinker/IL2CPP to 2 threads
# so peak Windows commit charge stays well within available virtual memory (prevents 0x5aa / 0x8007000E)
$env:DOTNET_PROCESSOR_COUNT = '2'

& dotnet build-server shutdown | Out-Null

& powershell -NoProfile -ExecutionPolicy Bypass -File 'scripts/dev.ps1' 'web'
if ($LASTEXITCODE -ne 0) { throw "WebGL build failed ($LASTEXITCODE)" }

& powershell -NoProfile -ExecutionPolicy Bypass -File 'tools/smoke/run_capture_phase1.ps1'
if ($LASTEXITCODE -ne 0) { throw "Phase 1 capture failed ($LASTEXITCODE)" }
