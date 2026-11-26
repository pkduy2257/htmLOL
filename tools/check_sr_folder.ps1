$srPath = "D:\github-code\game test\SummonersRift"
if (Test-Path $srPath) {
    Write-Host "=== Folders and files in SummonersRift ==="
    Get-ChildItem $srPath | Select-Object Name, Length, Mode | Format-Table -AutoSize
    
    Write-Host "=== Summary of extensions in SummonersRift ==="
    Get-ChildItem $srPath -Recurse -File | Group-Object Extension | Select-Object Name, Count, @{N='TotalMB';E={[math]::Round(($_.Group | Measure-Object Length -Sum).Sum / 1MB, 2)}} | Format-Table -AutoSize
    
    Write-Host "=== Sample files in SummonersRift ==="
    Get-ChildItem $srPath -Recurse -File | Select-Object -First 30 FullName, Length | Format-Table -AutoSize
} else {
    Write-Host "SummonersRift folder not found!"
}
