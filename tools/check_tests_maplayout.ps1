Select-String -Path "d:\github-code\game test\tests\**\*.cs" -Pattern "MapLayout|TowerOf|TowerOffset|FountainOf|5320|14400" | Select-Object Path, LineNumber, Line | Format-Table -AutoSize
