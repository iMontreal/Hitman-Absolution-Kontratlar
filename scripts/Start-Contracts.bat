@echo off
setlocal
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0start_contracts.ps1" -LaunchGame
endlocal
