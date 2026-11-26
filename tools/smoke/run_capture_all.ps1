Set-Location 'D:\github-code\game test'
$ErrorActionPreference = 'Stop'

Write-Host ">>> Khởi động server..."
& powershell -NoProfile -ExecutionPolicy Bypass -File 'scripts/dev.ps1' 'down'
Start-Sleep -Seconds 1
& powershell -NoProfile -ExecutionPolicy Bypass -File 'scripts/dev.ps1' 'up'

try {
    Write-Host ">>> Tạo mã mời..."
    $serverDir = 'artifacts/bin/Moba.Server/release'
    $serverExe = "$serverDir/Moba.Server.exe"
    $prevEnv = $env:ASPNETCORE_ENVIRONMENT
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    Push-Location $serverDir
    $out = & ./Moba.Server.exe --create-invites 2
    Pop-Location
    $env:ASPNETCORE_ENVIRONMENT = $prevEnv

    $codes = @()
    foreach ($l in $out) {
        $t = ([string]$l).Trim()
        if ($t -match '^[A-Z0-9]{10}$') {
            $codes += $t
        }
    }
    Write-Host "Mã mời: $($codes -join ',')"

    Write-Host ">>> Chạy capture-game-screens.mjs..."
    $env:PLAYWRIGHT_BROWSERS_PATH = 'D:\DevTools\ms-playwright'
    Set-Location 'tools/smoke'
    & node capture-game-screens.mjs --url 'http://localhost:8080' --invites ($codes -join ',') --out '../../artifacts/screenshots'
    Set-Location '../..'

    Write-Host ">>> Sao chép ảnh vào artifact directory..."
    $destBrain = "C:\Users\pc\.gemini\antigravity\brain\7d647960-b1f2-4749-b6bc-1367a2649b55\screenshots"
    if (-not (Test-Path $destBrain)) { New-Item -ItemType Directory -Path $destBrain -Force }
    Copy-Item -Path "artifacts/screenshots/*.png" -Destination $destBrain -Force

    Write-Host ">>> HOÀN TẤT CHỤP MÀN HÌNH TOÀN DIỆN!"
}
finally {
    Write-Host ">>> Đóng server..."
    & powershell -NoProfile -ExecutionPolicy Bypass -File 'scripts/dev.ps1' 'down'
}
