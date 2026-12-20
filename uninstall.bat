@echo off
setlocal EnableExtensions
chcp 65001 >nul
title Vexora Explorer - Deinstallation
set "PS1=%TEMP%\VexoraExplorer-uninstall-run.ps1"
set "HELPER=%TEMP%\VexoraExplorer-explorer-replacement-run.ps1"
set "LOCAL_PS1=%~dp0uninstall.ps1"
set "LOCAL_HELPER=%~dp0explorer-replacement.ps1"
if not exist "%LOCAL_HELPER%" set "LOCAL_HELPER=%~dp0scripts\explorer-replacement.ps1"

if exist "%LOCAL_PS1%" (
    copy /y "%LOCAL_PS1%" "%PS1%" >nul
    if exist "%LOCAL_HELPER%" copy /y "%LOCAL_HELPER%" "%HELPER%" >nul
) else (
    echo Deinstallationsskript wird geladen...
    powershell -NoProfile -ExecutionPolicy Bypass -Command "$ProgressPreference='SilentlyContinue'; try { [Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12; Invoke-WebRequest -UseBasicParsing -Uri 'https://raw.githubusercontent.com/Max11954/Vexora-Explorer/main/scripts/uninstall.ps1' -OutFile $env:PS1 } catch { Write-Host ('Download fehlgeschlagen: ' + $_.Exception.Message) -ForegroundColor Red; exit 1 }"
    if errorlevel 1 exit /b 1
)

powershell -NoProfile -ExecutionPolicy Bypass -File "%PS1%" %*
set "RC=%ERRORLEVEL%"
del "%PS1%" >nul 2>nul
del "%HELPER%" >nul 2>nul
exit /b %RC%
