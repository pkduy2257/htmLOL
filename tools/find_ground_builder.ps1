Write-Host "=== Files in tools/blender ==="
Get-ChildItem "d:\github-code\game test\tools\blender" -File | Select-Object Name, Length, LastWriteTime | Format-Table -AutoSize

Write-Host "=== Search ground_mid in tools ==="
Get-ChildItem "d:\github-code\game test\tools" -Recurse -Include *.py,*.mjs,*.ps1 | Select-String -Pattern "ground_mid" | Select-Object Path, LineNumber, Line | Format-Table -AutoSize
