$soundDir = "D:\github-code\game test\game sound"
if (Test-Path $soundDir) {
    Write-Host "=== Folders in game sound ==="
    Get-ChildItem $soundDir -Directory | Select-Object Name | Format-Table -AutoSize
    
    Write-Host "=== Total files in game sound ==="
    $allFiles = Get-ChildItem $soundDir -Recurse -File
    Write-Host "Total file count: $($allFiles.Count)"
    
    $allFiles | Group-Object Extension | Select-Object Name, Count | Format-Table -AutoSize
    
    Write-Host "=== Sample files ==="
    $allFiles | Select-Object -First 20 FullName, Length | Format-Table -AutoSize
} else {
    Write-Host "Path not found: $soundDir"
}
