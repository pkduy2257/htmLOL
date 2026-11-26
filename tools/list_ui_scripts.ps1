$uiDir = "d:\github-code\game test\client\MobaClient\Assets\Scripts\UI"
Get-ChildItem $uiDir -File | Select-Object Name | Format-Table -AutoSize
