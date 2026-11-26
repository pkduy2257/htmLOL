Set-Location 'D:\github-code\game test'
$ErrorActionPreference = 'Stop'

Write-Host ">>> Khoi dong server cho kiem chung Giai doan 1..."
& powershell -NoProfile -ExecutionPolicy Bypass -File 'scripts/dev.ps1' 'down'
Start-Sleep -Seconds 1
& powershell -NoProfile -ExecutionPolicy Bypass -File 'scripts/dev.ps1' 'up'

try {
    Write-Host ">>> Tao ma moi..."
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
        if ($t -match '^[A-Z0-9]{10}$') {
            $codes += $t
        }
    }
    Write-Host "Ma moi: $($codes -join ',')"

    Write-Host ">>> Chay capture-phase1.mjs..."
    $env:PLAYWRIGHT_BROWSERS_PATH = 'D:\DevTools\ms-playwright'
    Set-Location 'tools/smoke'
    & node capture-phase1.mjs --url 'http://localhost:8080' --invites ($codes -join ',') --out '../../artifacts/screenshots'
    Set-Location '../..'

    $destBrain = "C:\Users\pc\.gemini\antigravity\brain\7d647960-b1f2-4749-b6bc-1367a2649b55\screenshots"
    if (-not (Test-Path $destBrain)) { New-Item -ItemType Directory -Path $destBrain -Force }
    Copy-Item -Path "artifacts/screenshots/p1-*.png" -Destination $destBrain -Force
    Write-Host ">>> HOAN TAT CHUP ANH KIEM CHUNG GIAI DOAN 1!"
}
finally {
    Write-Host ">>> Dong server..."
    & powershell -NoProfile -ExecutionPolicy Bypass -File 'scripts/dev.ps1' 'down'
}
