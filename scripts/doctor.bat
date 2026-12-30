@echo off
setlocal
chcp 65001 >nul 2>&1
title ChatGPT-proxy Doctor

set "SCRIPT=%~dp0doctor.ps1"
if not exist "%SCRIPT%" (
    echo [ERROR] doctor.ps1 not found in this folder: %~dp0
    echo         Keep doctor.bat and doctor.ps1 together.
    if not defined CI pause
    exit /b 2
)

powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%SCRIPT%" %*
set "RC=%ERRORLEVEL%"

set "SKIP_PAUSE="
if defined CI set "SKIP_PAUSE=1"
echo %* | findstr /i /c:"-Json" /c:"-NoPause" >nul 2>&1 && set "SKIP_PAUSE=1"

if not defined SKIP_PAUSE (
    echo.
    echo Exit code %RC%: 0 = healthy/ok, 1 = failed/needs repair, 2 = invalid arguments
    echo %cmdcmdline% | findstr /i /c:"/c" >nul 2>&1 && (
        if /i "%~1"=="" pause
    )
)

endlocal & exit /b %RC%
