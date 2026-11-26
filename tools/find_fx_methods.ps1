Select-String -Path "d:\github-code\game test\client\MobaClient\Assets\Scripts\Match\PixelFxSheets.cs" -Pattern "public static Texture2D" | Select-Object LineNumber, Line | Format-Table -AutoSize
Write-Host "=== MatchHud HealthBar ==="
Select-String -Path "d:\github-code\game test\client\MobaClient\Assets\Scripts\UI\MatchHud.cs" -Pattern "SetHealthBar|HealthBar|ShowFloating" | Select-Object LineNumber, Line | Format-Table -AutoSize
