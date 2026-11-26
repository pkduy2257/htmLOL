$logFile = "d:\github-code\game test\artifacts\logs\unity-build-web.log"
if (Test-Path $logFile) {
    Get-Content $logFile -Tail 20
} else {
    Write-Host "Log file not found at $logFile"
}
