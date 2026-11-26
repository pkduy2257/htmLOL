Write-Host "=== Files in tools/lolextract ==="
Get-ChildItem "d:\github-code\game test\tools\lolextract" -File | Select-Object Name, Length | Format-Table -AutoSize

Write-Host "=== ModelTextures in Resources ==="
Get-ChildItem "d:\github-code\game test\client\MobaClient\Assets\Resources\ModelTextures" -File | Select-Object Name, Length | Format-Table -AutoSize

Write-Host "=== Models in Resources ==="
Get-ChildItem "d:\github-code\game test\client\MobaClient\Assets\Resources\Models" -File | Select-Object Name, Length | Format-Table -AutoSize
