$scriptsDir = "d:\github-code\game test\client\MobaClient\Assets\Scripts"
Get-ChildItem $scriptsDir -Recurse -File | Where-Object { $_.Name -like "*ChampSelect*" -or $_.Name -like "*Lobby*" } | Select-Object FullName
