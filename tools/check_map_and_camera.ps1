Write-Host "=== Check D:/game model ==="
Test-Path "D:\game model\map11\base_srx.mapgeo"
Test-Path "D:\github-code\game test\game model"
if (Test-Path "D:\github-code\game test\game model") {
    Get-ChildItem "D:\github-code\game test\game model" -Depth 2 | Select-Object FullName, Length | Format-Table -AutoSize
}

Write-Host "=== Check MatchView.cs Camera ==="
Select-String -Path "d:\github-code\game test\client\MobaClient\Assets\Scripts\Match\MatchView.cs" -Pattern "Camera|Perspective|PixelMap|Tower|Turret" | Select-Object -First 30 LineNumber, Line | Format-Table -AutoSize
