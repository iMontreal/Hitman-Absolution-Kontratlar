param(
    [string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Hitman Absolution',
    [switch]$Uninstall,
    [switch]$Force
)

$ErrorActionPreference = 'Stop'
$ExpectedSha256 = '4F3800010FF8EB85A16B100E2B27F2DFD28F43A8B2F02AD9D683D2C190D96F46'

if (-not (Test-Path $GameDir)) {
    throw "Game directory not found: $GameDir"
}

$HmaExe = Join-Path $GameDir 'HMA.exe'
if (-not (Test-Path $HmaExe)) {
    throw "HMA.exe not found in: $GameDir"
}

$DstDll = Join-Path $GameDir 'dinput8.dll'
$DstIni = Join-Path $GameDir 'hook.ini'
$DstLog = Join-Path $GameDir 'hook.log'

if ($Uninstall) {
    foreach ($p in @($DstDll, $DstIni, $DstLog)) {
        if (Test-Path $p) {
            Remove-Item $p -Force
            Write-Host "Removed: $p"
        }
    }
    Write-Host 'Hook uninstalled cleanly. Original game files were untouched.'
    exit 0
}

$Hash = (Get-FileHash $HmaExe -Algorithm SHA256).Hash
if ($Hash -ne $ExpectedSha256) {
    Write-Warning "HMA.exe SHA256 ($Hash) differs from verified build 1.0.447.0 ($ExpectedSha256)."
    Write-Warning 'The hook verifies unique AOB patterns at startup and will abort safely if they do not match.'
}

# Locate built hook files either next to dist/ or in scratch build/
$HookSourceDir = Join-Path $PSScriptRoot 'Hook'
if (-not (Test-Path (Join-Path $HookSourceDir 'dinput8.dll'))) {
    $Root = Split-Path -Parent $PSScriptRoot
    $HookSourceDir = Join-Path $Root 'dist\Hook'
}
$SrcDll = Join-Path $HookSourceDir 'dinput8.dll'
$SrcIni = Join-Path $HookSourceDir 'hook.ini'

if (-not (Test-Path $SrcDll)) {
    throw "dinput8.dll not found at $SrcDll. Run scripts\build_all.ps1 first."
}

if ((Test-Path $DstDll) -and (-not $Force)) {
    $SrcHash = (Get-FileHash $SrcDll -Algorithm SHA256).Hash
    $CurHash = (Get-FileHash $DstDll -Algorithm SHA256).Hash
    if ($SrcHash -ne $CurHash) {
        throw "A different dinput8.dll already exists in $GameDir. Re-run with -Force to replace it."
    }
}

Copy-Item $SrcDll $DstDll -Force
if ((Test-Path $DstIni) -and (-not $Force)) {
    Write-Host "Keeping existing $DstIni (pass -Force to overwrite)."
} else {
    Copy-Item $SrcIni $DstIni -Force
}

Write-Host "Installed dinput8.dll and hook.ini into: $GameDir"
Write-Host 'Note: No original game files were modified or overwritten.'
