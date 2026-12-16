param(
    [switch]$LaunchGame,
    [switch]$OpenDashboard
)

$ErrorActionPreference = 'Stop'

$ServerExe = Join-Path $PSScriptRoot 'Server\HMA.ContractsServer.exe'
if (-not (Test-Path $ServerExe)) {
    $ServerExe = Join-Path $PSScriptRoot '..\dist\Server\HMA.ContractsServer.exe'
}
if (-not (Test-Path $ServerExe)) {
    throw "HMA.ContractsServer.exe not found. Run scripts\build_all.ps1 first."
}

$DataDir = Join-Path (Split-Path -Parent $ServerExe) 'Data'
$StatusUrl = 'http://127.0.0.1:40147/hm5/os_getStatus'

Write-Host "Starting HMA.ContractsServer ($ServerExe)..."
$proc = Start-Process -FilePath $ServerExe -ArgumentList @('--data-dir', $DataDir) -NoNewWindow -PassThru

try {
    $ready = $false
    for ($i = 0; $i -lt 30; $i++) {
        if ($proc.HasExited) {
            throw "Server exited prematurely with code $($proc.ExitCode)."
        }
        try {
            $resp = Invoke-WebRequest -Uri $StatusUrl -UseBasicParsing -TimeoutSec 2
            if ($resp.StatusCode -eq 200) {
                $ready = $true
                break
            }
        } catch {
            Start-Sleep -Milliseconds 300
        }
    }

    if (-not $ready) {
        throw 'Timed out waiting for HMA.ContractsServer to respond on http://127.0.0.1:40147.'
    }

    Write-Host 'Server is READY at http://127.0.0.1:40147/hm5'
    Write-Host 'Web dashboard: http://127.0.0.1:40147/'

    if ($OpenDashboard) {
        Start-Process 'http://127.0.0.1:40147/'
    }
    if ($LaunchGame) {
        Write-Host 'Launching Hitman: Absolution via Steam...'
        Start-Process 'steam://rungameid/203140'
    }

    Write-Host 'Keep this window open while playing Contracts mode. Press Ctrl+C or close window when done.'
    $proc.WaitForExit()
} finally {
    if ($proc -and -not $proc.HasExited) {
        Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
    }
}
