$scriptsDir = "d:\github-code\game test\client\MobaClient\Assets\Scripts"
Get-ChildItem $scriptsDir -Recurse -File | Where-Object { $_.Name -like "*Audio*" -or $_.Name -like "*Sound*" } | Select-Object FullName
