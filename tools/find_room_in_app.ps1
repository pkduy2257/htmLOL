$appFile = "d:\github-code\game test\client\MobaClient\Assets\Scripts\App\MobaApp.cs"
Select-String -Path $appFile -Pattern "room" -Context 3, 3 | Select-Object -First 5
