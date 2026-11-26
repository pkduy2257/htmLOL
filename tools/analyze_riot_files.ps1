$root = "C:\Riot Games\League of Legends"

Write-Host "=== 1. Check Root Files ==="
Get-ChildItem $root -File | Select-Object Name, Length | Format-Table -AutoSize

Write-Host "=== 2. Check Game/DATA/FINAL Files ==="
Get-ChildItem "$root\Game\DATA\FINAL" -Recurse -File | Group-Object { $_.DirectoryName } | ForEach-Object {
    [PSCustomObject]@{
        Directory = $_.Name
        FileCount = $_.Count
        TotalMB   = [math]::Round(($_.Group | Measure-Object Length -Sum).Sum / 1MB, 2)
    }
} | Format-Table -AutoSize

Write-Host "=== 3. Check Plugins Directory ==="
Get-ChildItem "$root\Plugins" -Recurse -File | Group-Object { $_.DirectoryName } | ForEach-Object {
    [PSCustomObject]@{
        PluginDir = $_.Name.Replace("$root\Plugins\", "")
        FileCount = $_.Count
        TotalMB   = [math]::Round(($_.Group | Measure-Object Length -Sum).Sum / 1MB, 2)
    }
} | Format-Table -AutoSize
