$logPath = "$env:LOCALAPPDATA\Unity\Editor\Editor.log"
if (Test-Path $logPath) {
    Get-Content $logPath -Tail 25
}
