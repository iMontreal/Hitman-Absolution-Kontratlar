param(
    [switch]$SkipTests
)

$ErrorActionPreference = 'Stop'

$Root = Split-Path -Parent $PSScriptRoot
$HookSrc = Join-Path $Root 'src\Hook'
$HookBuild = Join-Path $Root 'build\hook-x86'
$ServerProj = Join-Path $Root 'src\Server\HMA.ContractsServer.csproj'
$TestProj = Join-Path $Root 'tests\ServerIntegrationTests\HMA.ContractsServer.Tests.csproj'
$DistDir = Join-Path $Root 'dist'
$DistHook = Join-Path $DistDir 'Hook'
$DistServer = Join-Path $DistDir 'Server'

$CMake = 'C:\Program Files\Microsoft Visual Studio\18\Community\Common7\IDE\CommonExtensions\Microsoft\CMake\CMake\bin\cmake.exe'
if (-not (Test-Path $CMake)) {
    $found = Get-Command cmake -ErrorAction SilentlyContinue
    if (-not $found) { throw 'CMake not found.' }
    $CMake = $found.Source
}

Write-Host '[1/4] Configuring and building HMA.Hook (x86 Release)...'
& $CMake -S $HookSrc -B $HookBuild -A Win32
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
& $CMake --build $HookBuild --config Release
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

if (-not $SkipTests) {
    Write-Host '[2/4] Running C++ hook unit tests...'
    & (Join-Path $HookBuild 'Release\hook_tests.exe')
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

Write-Host '[3/4] Publishing HMA.ContractsServer (.NET 8 Release)...'
$RunningServer = Get-Process -Name 'HMA.ContractsServer' -ErrorAction SilentlyContinue | Where-Object {
    $_.Path -and ($_.Path -like "$DistServer*")
}
if ($RunningServer) {
    throw "HMA.ContractsServer.exe (PID $($RunningServer.Id -join ',')) is running inside $DistServer. Close it before rebuilding dist."
}

$BackupData = $null
$ExistingData = Join-Path $DistServer 'Data'
if (Test-Path $ExistingData) {
    $BackupData = Join-Path $env:TEMP ("hma_data_keep_" + [guid]::NewGuid().ToString('N'))
    Move-Item -Path $ExistingData -Destination $BackupData
}
if (Test-Path $DistDir) { Remove-Item -Recurse -Force $DistDir }
New-Item -ItemType Directory -Path $DistHook -Force | Out-Null
New-Item -ItemType Directory -Path $DistServer -Force | Out-Null

& dotnet publish $ServerProj -c Release -o $DistServer --no-self-contained --nologo
if ($LASTEXITCODE -ne 0) {
    if ($BackupData -and (Test-Path $BackupData)) { Move-Item -Path $BackupData -Destination $ExistingData }
    exit $LASTEXITCODE
}
if ($BackupData -and (Test-Path $BackupData)) {
    Move-Item -Path $BackupData -Destination $ExistingData
}

if (-not $SkipTests) {
    Write-Host '[4/4] Running HTTP server integration tests...'
    & dotnet run --project $TestProj -c Release --nologo
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

Copy-Item (Join-Path $HookBuild 'Release\dinput8.dll') (Join-Path $DistHook 'dinput8.dll') -Force
Copy-Item (Join-Path $HookSrc 'hook.ini') (Join-Path $DistHook 'hook.ini') -Force
Copy-Item (Join-Path $PSScriptRoot 'install_hook.ps1') (Join-Path $DistDir 'install_hook.ps1') -Force
Copy-Item (Join-Path $PSScriptRoot 'start_contracts.ps1') (Join-Path $DistDir 'start_contracts.ps1') -Force
Copy-Item (Join-Path $PSScriptRoot 'Start-Contracts.bat') (Join-Path $DistDir 'Start-Contracts.bat') -Force

Write-Host ''
Write-Host "Build complete! Output ready in: $DistDir"
