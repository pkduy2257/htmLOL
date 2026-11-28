# Một lệnh cho mọi việc phát triển trên máy. Chạy từ bất kỳ đâu:
#   powershell -File scripts/dev.ps1 <lệnh>
# Lệnh: build | test | unity-test | web | migrate | up | down | smoke | all
# Mỗi lệnh dừng ngay khi có lỗi và trả mã thoát khác 0; log nằm trong artifacts/logs.
param(
    [Parameter(Position = 0)]
    [string]$Command = 'help',
    [ValidateSet('Dev', 'Release')]
    [string]$Profile = 'Dev',
    [switch]$PublishToServer
)

$ErrorActionPreference = 'Stop'

$RepoRoot = Split-Path -Parent $PSScriptRoot
$Solution = Join-Path $RepoRoot 'Moba.sln'
$UnityProject = Join-Path $RepoRoot 'client\MobaClient'
$WebBuildDir = Join-Path $UnityProject 'Builds\Web'
$ServerExe = Join-Path $RepoRoot 'artifacts\bin\Moba.Server\release\Moba.Server.exe'
$ServerWebRoot = Join-Path (Split-Path -Parent $ServerExe) 'wwwroot'
$LogDir = Join-Path $RepoRoot 'artifacts\logs'
$RunDir = Join-Path $RepoRoot 'artifacts\run'
$SmokeDir = Join-Path $RepoRoot 'tools\smoke'

$UnityExe = $env:MOBA_UNITY_EXE
if ([string]::IsNullOrWhiteSpace($UnityExe)) {
    $UnityExe = 'D:\DevTools\Unity\Editors\6000.3.26f1\Editor\Unity.exe'
}
$PlaywrightBrowsers = $env:PLAYWRIGHT_BROWSERS_PATH
if ([string]::IsNullOrWhiteSpace($PlaywrightBrowsers)) {
    $PlaywrightBrowsers = 'D:\DevTools\ms-playwright'
}

$ServerPort = 5080
$WebPort = 8080

New-Item -ItemType Directory -Force $LogDir, $RunDir | Out-Null

function Write-Step([string]$text) {
    Write-Host ''
    Write-Host ('==> ' + $text) -ForegroundColor Cyan
}

function Write-Ok([string]$text) {
    Write-Host ('    OK: ' + $text) -ForegroundColor Green
}

function Invoke-Native([string]$file, [string[]]$arguments, [string]$logName) {
    $logPath = Join-Path $LogDir $logName
    & $file @arguments *> $logPath
    $code = $LASTEXITCODE
    if ($code -ne 0) {
        Get-Content $logPath -Tail 25 | Write-Host
        throw ($file + ' thất bại, mã ' + $code + '. Log: ' + $logPath)
    }
    return $logPath
}

function Assert-UnityClosed {
    $lockFile = Join-Path $UnityProject 'Temp\UnityLockfile'
    if (-not (Test-Path $lockFile)) {
        return
    }
    try {
        $stream = [System.IO.File]::Open($lockFile, 'Open', 'ReadWrite', 'None')
        $stream.Close()
    }
    catch {
        throw 'Unity Editor đang mở dự án MobaClient. Đóng Editor rồi chạy lại.'
    }
}

function Invoke-Unity([string[]]$arguments, [string]$logName) {
    if (-not (Test-Path $UnityExe)) {
        throw ('Không thấy Unity tại ' + $UnityExe + '. Đặt biến MOBA_UNITY_EXE nếu cài chỗ khác.')
    }
    Assert-UnityClosed
    $logPath = Join-Path $LogDir $logName
    $all = @('-batchmode', '-projectPath', ('"' + $UnityProject + '"'), '-logFile', ('"' + $logPath + '"')) + $arguments
    $process = Start-Process -FilePath $UnityExe -ArgumentList $all -PassThru -Wait -WindowStyle Hidden
    return $process.ExitCode
}

function Invoke-Build {
    Write-Step 'Build .NET (Release)'
    Invoke-Native 'dotnet' @('build', $Solution, '-c', 'Release', '--nologo') 'dotnet-build.log' | Out-Null
    Write-Ok 'không lỗi, không cảnh báo'
}

function Invoke-Test {
    Write-Step 'Test .NET'
    $logPath = Invoke-Native 'dotnet' @('test', $Solution, '-c', 'Release', '--no-build', '--nologo') 'dotnet-test.log'
    $summaries = Select-String -Path $logPath -Pattern 'Passed!|Failed!'
    foreach ($summary in $summaries) {
        Write-Ok $summary.Line.Trim()
    }
}

function Invoke-UnityTest {
    Write-Step 'Test EditMode của Unity'
    $resultPath = Join-Path $LogDir 'unity-editmode.xml'
    if (Test-Path $resultPath) {
        Remove-Item $resultPath
    }
    $code = Invoke-Unity @('-runTests', '-testPlatform', 'EditMode', '-testResults', ('"' + $resultPath + '"')) 'unity-test.log'
    if (-not (Test-Path $resultPath)) {
        throw ('Unity không tạo file kết quả test, mã ' + $code + '. Log: ' + (Join-Path $LogDir 'unity-test.log'))
    }
    [xml]$xml = Get-Content $resultPath -Raw
    $run = $xml.'test-run'
    $text = 'tổng ' + $run.total + ', đạt ' + $run.passed + ', lỗi ' + $run.failed
    if ($code -ne 0 -or [int]$run.failed -gt 0) {
        throw ('Test Unity không đạt: ' + $text + '. Kết quả: ' + $resultPath)
    }
    Write-Ok $text
}

function Invoke-WebBuild {
    $method = if ($Profile -eq 'Release') { 'Moba.Client.Editor.WebBuild.BuildRelease' } else { 'Moba.Client.Editor.WebBuild.BuildDevelopment' }
    Write-Step ('Build bản web Unity [' + $Profile + '] (5-15 phút lần đầu)')
    $code = Invoke-Unity @('-quit', '-buildTarget', 'WebGL', '-executeMethod', $method) 'unity-build-web.log'
    $logPath = Join-Path $LogDir 'unity-build-web.log'
    if ($code -ne 0) {
        Select-String -Path $logPath -Pattern 'error CS|Build web|BuildFailed|Error' | Select-Object -Last 15 | ForEach-Object { Write-Host $_.Line }
        throw ('Build web thất bại, mã ' + $code + '. Log: ' + $logPath)
    }
    $line = Select-String -Path $logPath -Pattern 'Build web xong' | Select-Object -Last 1
    if ($null -ne $line) {
        Write-Ok $line.Line.Trim()
    }
    else {
        Write-Ok ('Build web [' + $Profile + '] hoàn tất.')
    }

    if ($PublishToServer) {
        Sync-WebToServerRoot
    }
}

function Sync-WebToServerRoot {
    Write-Step ('Đồng bộ bản web vào wwwroot của Moba.Server: ' + $ServerWebRoot)
    if (-not (Test-Path (Join-Path $WebBuildDir 'index.html'))) {
        throw ('Chưa có bản build web tại ' + $WebBuildDir)
    }
    if (Test-Path $ServerWebRoot) {
        Remove-Item -Path $ServerWebRoot -Recurse -Force
    }
    New-Item -ItemType Directory -Force $ServerWebRoot | Out-Null
    Copy-Item -Path (Join-Path $WebBuildDir '*') -Destination $ServerWebRoot -Recurse -Force
    Write-Ok ('Đã dọn sạch và sao chép bản web vào ' + $ServerWebRoot)
}

function Get-PidFile([string]$name) {
    return Join-Path $RunDir ($name + '.pid')
}

function Stop-Tracked([string]$name) {
    $pidFile = Get-PidFile $name
    if (-not (Test-Path $pidFile)) {
        return
    }
    $processId = [int](Get-Content $pidFile -Raw)
    $process = Get-Process -Id $processId -ErrorAction SilentlyContinue
    if ($process) {
        Stop-Process -Id $processId -Force
        Write-Ok ('đã tắt ' + $name + ' (pid ' + $processId + ')')
    }
    Remove-Item $pidFile
}

function Test-PortListening([int]$port) {
    $listener = Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue
    if ($listener) {
        return $true
    }
    return $false
}

function Wait-Http([string]$url, [int]$timeoutSeconds) {
    $deadline = (Get-Date).AddSeconds($timeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        try {
            $response = Invoke-WebRequest -Uri $url -UseBasicParsing -TimeoutSec 3
            if ($response.StatusCode -eq 200) {
                return
            }
        }
        catch {
            Start-Sleep -Milliseconds 500
        }
    }
    throw ('Quá ' + $timeoutSeconds + ' giây mà ' + $url + ' chưa trả 200.')
}

function Start-Tracked([string]$name, [string]$file, [string[]]$arguments, [string]$workingDirectory) {
    $outLog = Join-Path $LogDir ($name + '.out.log')
    $errLog = Join-Path $LogDir ($name + '.err.log')
    # Start-Process không nhận danh sách tham số rỗng, nên chỉ truyền khi có tham số.
    if ($arguments.Count -gt 0) {
        $process = Start-Process -FilePath $file -ArgumentList $arguments -WorkingDirectory $workingDirectory -WindowStyle Hidden -PassThru -RedirectStandardOutput $outLog -RedirectStandardError $errLog
    }
    else {
        $process = Start-Process -FilePath $file -WorkingDirectory $workingDirectory -WindowStyle Hidden -PassThru -RedirectStandardOutput $outLog -RedirectStandardError $errLog
    }
    Set-Content -Path (Get-PidFile $name) -Value $process.Id
    return $process
}

function Invoke-Up {
    Write-Step 'Bật server game và server tĩnh (chạy ngầm)'
    Invoke-Down -Quiet
    if (-not (Test-Path $ServerExe)) {
        throw 'Chưa có bản build server. Chạy lệnh build trước.'
    }
    if (-not (Test-Path (Join-Path $WebBuildDir 'index.html'))) {
        throw 'Chưa có bản build web. Chạy lệnh web trước.'
    }
    if (Test-PortListening $ServerPort) {
        throw ('Cổng ' + $ServerPort + ' đang bị chương trình khác dùng.')
    }
    if (Test-PortListening $WebPort) {
        throw ('Cổng ' + $WebPort + ' đang bị chương trình khác dùng.')
    }

    $previousEnvironment = $env:ASPNETCORE_ENVIRONMENT
    $previousUrls = $env:ASPNETCORE_URLS
    $previousCors0 = $env:Cors__AllowedOrigins__0
    $previousCors1 = $env:Cors__AllowedOrigins__1
    try {
        $env:ASPNETCORE_ENVIRONMENT = 'Development'
        $env:ASPNETCORE_URLS = 'http://localhost:' + $ServerPort
        $env:Cors__AllowedOrigins__0 = 'http://localhost:' + $WebPort
        $env:Cors__AllowedOrigins__1 = 'http://localhost:' + $ServerPort
        $server = Start-Tracked 'server' $ServerExe @() (Split-Path -Parent $ServerExe)
    }
    finally {
        $env:ASPNETCORE_ENVIRONMENT = $previousEnvironment
        $env:ASPNETCORE_URLS = $previousUrls
        $env:Cors__AllowedOrigins__0 = $previousCors0
        $env:Cors__AllowedOrigins__1 = $previousCors1
    }
    $webServerScript = Join-Path $RepoRoot 'scripts\web_static_server.py'
    $web = Start-Tracked 'web' 'python' @(('"' + $webServerScript + '"'), '--port', [string]$WebPort, '--bind', '127.0.0.1', '--directory', ('"' + $WebBuildDir + '"')) $RepoRoot

    Wait-Http ('http://localhost:' + $ServerPort + '/health/ready') 60
    Write-Ok ('server game http://localhost:' + $ServerPort + ' (pid ' + $server.Id + ')')
    Wait-Http ('http://localhost:' + $WebPort + '/') 30
    Write-Ok ('bản web http://localhost:' + $WebPort + ' (pid ' + $web.Id + ')')
}

function Invoke-Down([switch]$Quiet) {
    if (-not $Quiet) {
        Write-Step 'Tắt server game và server tĩnh'
    }
    Stop-Tracked 'server'
    Stop-Tracked 'web'
}

function Invoke-Migrate {
    Write-Step 'Cập nhật database MobaWeb theo migration'
    $project = Join-Path $RepoRoot 'server\Moba.Server'
    Invoke-Native 'dotnet' @('ef', 'database', 'update', '--project', $project, '--configuration', 'Release', '--no-build') 'migrate.log' | Out-Null
    Write-Ok 'database đã ở migration mới nhất'
}

function New-Invites([int]$count) {
    if (-not (Test-Path $ServerExe)) {
        throw 'Chưa có bản build server. Chạy lệnh build trước.'
    }
    $previousEnvironment = $env:ASPNETCORE_ENVIRONMENT
    $codes = @()
    try {
        $env:ASPNETCORE_ENVIRONMENT = 'Development'
        Push-Location (Split-Path -Parent $ServerExe)
        $output = & $ServerExe '--create-invites' ([string]$count)
        if ($LASTEXITCODE -ne 0) {
            throw ('Không tạo được mã mời, mã ' + $LASTEXITCODE + '.')
        }
        foreach ($line in $output) {
            $trimmed = ([string]$line).Trim()
            if ($trimmed -match '^[A-Z0-9]{10}$') {
                $codes += $trimmed
            }
        }
    }
    finally {
        Pop-Location
        $env:ASPNETCORE_ENVIRONMENT = $previousEnvironment
    }
    if ($codes.Count -ne $count) {
        throw ('Mong đợi ' + $count + ' mã mời, nhận được ' + $codes.Count + '.')
    }
    return $codes
}

function Invoke-Smoke {
    Write-Step 'Smoke test hai người chơi trên Chromium không giao diện'
    if (-not (Test-Path (Join-Path $SmokeDir 'node_modules\playwright-core'))) {
        throw 'Chưa cài playwright-core. Chạy npm install trong tools/smoke.'
    }
    $invites = New-Invites 2
    $env:PLAYWRIGHT_BROWSERS_PATH = $PlaywrightBrowsers
    $logPath = Join-Path $LogDir 'smoke.log'
    $smokeScript = Join-Path $SmokeDir 'smoke.mjs'
    & node $smokeScript --url ('http://localhost:' + $WebPort) --invites ($invites -join ',') --timeout-seconds 180 *> $logPath
    $code = $LASTEXITCODE
    $result = Get-Content $logPath -Raw
    if ($code -ne 0) {
        Write-Host $result
        throw 'Smoke test không đạt.'
    }
    $parsed = $result | ConvertFrom-Json
    foreach ($step in $parsed.steps) {
        Write-Ok $step
    }
}

function Invoke-All {
    $started = Get-Date
    # Server đang chạy giữ khóa file exe, làm build Release thất bại: tắt trước.
    Invoke-Down -Quiet
    Invoke-Build
    Invoke-Test
    Invoke-UnityTest
    Invoke-WebBuild
    Invoke-Migrate
    Invoke-Up
    Invoke-Smoke
    $minutes = [math]::Round(((Get-Date) - $started).TotalMinutes, 1)
    Write-Host ''
    Write-Host ('TẤT CẢ ĐẠT sau ' + $minutes + ' phút. Server vẫn chạy ngầm; tắt bằng lệnh down.') -ForegroundColor Green
}

function Show-Help {
    Write-Host 'Cách dùng: powershell -File scripts/dev.ps1 <lệnh>'
    Write-Host '  build       build .NET bản Release'
    Write-Host '  test        chạy test .NET'
    Write-Host '  unity-test  chạy test EditMode của Unity (cần đóng Unity Editor)'
    Write-Host '  web         build bản web Unity (-Profile Dev|Release, -PublishToServer đồng bộ vào wwwroot server)'
    Write-Host '  up / down   bật hoặc tắt server game (5080) và server tĩnh (8080) chạy ngầm'
    Write-Host '  migrate     cập nhật database MobaWeb theo migration (cần build trước)'
    Write-Host '  smoke       hai người chơi trên Chromium không giao diện: đăng ký, tạo phòng, vào bằng mã, chat, vào trận'
    Write-Host '  all         build, test, unity-test, web, migrate, up, smoke'
}

try {
    switch ($Command) {
        'build' { Invoke-Build }
        'test' { Invoke-Test }
        'unity-test' { Invoke-UnityTest }
        'web' { Invoke-WebBuild }
        'migrate' { Invoke-Migrate }
        'up' { Invoke-Up }
        'down' { Invoke-Down }
        'smoke' { Invoke-Smoke }
        'all' { Invoke-All }
        default { Show-Help }
    }
    exit 0
}
catch {
    Write-Host ''
    Write-Host ('LỖI: ' + $_.Exception.Message) -ForegroundColor Red
    exit 1
}
