Set-Location "d:\github-code\game test"
& ".\scripts\dev.ps1" build
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
& ".\scripts\dev.ps1" test
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
& ".\scripts\dev.ps1" unity-test
