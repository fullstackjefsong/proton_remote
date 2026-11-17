@echo off
setlocal
if not exist "%~dp0bin\ProtonVpnWidget.exe" (
    powershell.exe -NoProfile -File "%~dp0Build.ps1"
    if errorlevel 1 (
        echo Build failed. See the error above.
        pause
        exit /b 1
    )
)
start "" "%~dp0bin\ProtonVpnWidget.exe"
