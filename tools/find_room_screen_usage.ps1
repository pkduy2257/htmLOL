$scriptsDir = "d:\github-code\game test\client\MobaClient\Assets\Scripts"
Get-ChildItem $scriptsDir -Recurse -File | Select-String -Pattern "RoomScreen" | Select-Object -Unique Path
