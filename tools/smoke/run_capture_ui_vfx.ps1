Set-Location 'D:\github-code\game test'
$ErrorActionPreference = 'Stop'

# Cap Unity internal .NET compiler/IL2CPP worker concurrency to 2 threads so Windows commit stays safe
$env:DOTNET_PROCESSOR_COUNT = '2'
& dotnet build-server shutdown | Out-Null

& powershell -NoProfile -ExecutionPolicy Bypass -File 'scripts/dev.ps1' 'unity-test'
if ($LASTEXITCODE -ne 0) { throw "Unity EditMode test failed ($LASTEXITCODE)" }

& powershell -NoProfile -ExecutionPolicy Bypass -File 'scripts/dev.ps1' 'web'
if ($LASTEXITCODE -ne 0) { throw "WebGL build failed ($LASTEXITCODE)" }

Write-Host ">>> Khoi dong server cho kiem chung UI & VFX..."
& powershell -NoProfile -ExecutionPolicy Bypass -File 'scripts/dev.ps1' 'down'
Start-Sleep -Seconds 1
& powershell -NoProfile -ExecutionPolicy Bypass -File 'scripts/dev.ps1' 'up'

try {
    $serverDir = 'artifacts/bin/Moba.Server/release'
    $prevEnv = $env:ASPNETCORE_ENVIRONMENT
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    Push-Location $serverDir
    $out = & ./Moba.Server.exe --create-invites 1
    Pop-Location
    $env:ASPNETCORE_ENVIRONMENT = $prevEnv

    $codes = @()
    foreach ($l in $out) {
        $t = ([string]$l).Trim()
        if ($t -match '^[A-Z0-9]{10}$') { $codes += $t }
    }
    Write-Host "Ma moi: $($codes -join ',')"

    $env:PLAYWRIGHT_BROWSERS_PATH = 'D:\DevTools\ms-playwright'
    Set-Location 'tools/smoke'
    & node capture-ui-vfx.mjs --url 'http://localhost:8080' --invites ($codes -join ',') --out '../../artifacts/screenshots'
    if ($LASTEXITCODE -ne 0) { throw "Playwright capture-ui-vfx failed ($LASTEXITCODE)" }
    Set-Location '../..'

    $destBrain = "C:\Users\pc\.gemini\antigravity\brain\7d647960-b1f2-4749-b6bc-1367a2649b55\screenshots"
    if (-not (Test-Path $destBrain)) { New-Item -ItemType Directory -Path $destBrain -Force }
    Copy-Item -Path "artifacts/screenshots/ui-*.png" -Destination $destBrain -Force
    Write-Host ">>> HOAN TAT CHUP 6 ANH KIEM CHUNG UI & VFX!"
}
finally {
    & powershell -NoProfile -ExecutionPolicy Bypass -File 'scripts/dev.ps1' 'down'
}
