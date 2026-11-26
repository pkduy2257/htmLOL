Set-Location 'D:\github-code\game test'
$ErrorActionPreference = 'Stop'

Write-Host ">>> Khoi dong server cho kiem chung Advanced LoL (48 items, Crit, Undo, Control Ward, Ping, Voiceline)..."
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
    & node capture-advanced-lol.mjs --url 'http://localhost:8080' --invites ($codes -join ',') --out '../../artifacts/screenshots'
    if ($LASTEXITCODE -ne 0) { throw "Playwright capture-advanced-lol failed ($LASTEXITCODE)" }
    Set-Location '../..'

    $destBrain = "C:\Users\pc\.gemini\antigravity\brain\7d647960-b1f2-4749-b6bc-1367a2649b55\screenshots"
    if (-not (Test-Path $destBrain)) { New-Item -ItemType Directory -Path $destBrain -Force }
    Copy-Item -Path "artifacts/screenshots/adv-*.png" -Destination $destBrain -Force
    Write-Host ">>> HOAN TAT CHUP 5 ANH KIEM CHUNG ADVANCED LOL!"
}
finally {
    & powershell -NoProfile -ExecutionPolicy Bypass -File 'scripts/dev.ps1' 'down'
}
