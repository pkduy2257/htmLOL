$clientDir = "d:\github-code\game test\client\MobaClient\Assets"
Get-ChildItem $clientDir -Recurse | Where-Object { $_.Name -like "*Summoner*" -or $_.Name -like "*Map*" } | Select-Object FullName
