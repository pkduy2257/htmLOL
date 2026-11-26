$artDir = "d:\github-code\game test\tools\art"
if (Test-Path $artDir) {
    Get-ChildItem $artDir -File | Select-Object Name, Length
} else {
    Write-Host "tools/art not found"
}
