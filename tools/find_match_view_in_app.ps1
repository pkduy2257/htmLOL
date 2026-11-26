$appFile = "d:\github-code\game test\client\MobaClient\Assets\Scripts\App\MobaApp.cs"
Select-String -Path $appFile -Pattern "matchView" -Context 3, 5
