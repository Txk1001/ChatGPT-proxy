@echo off
setlocal
chcp 65001 >nul 2>&1
title ChatGPT-proxy Setup Wizard

set "SCRIPT=%~dp0doctor.ps1"
if not exist "%SCRIPT%" (
    echo [ERROR] doctor.ps1 not found in this folder: %~dp0
    echo         Keep setup.bat and doctor.ps1 together.
    if not defined CI pause
    exit /b 2
)

echo ============================================================================
echo   ChatGPT-proxy Setup Wizard
echo ============================================================================
echo.

powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%SCRIPT%" -Action Setup %*
set "RC=%ERRORLEVEL%"

if %RC% equ 0 (
    echo.
    echo [DONE] Setup completed. You can now launch ChatGPTProxy.exe or open START-HERE.html.
) else (
    echo.
    echo [WARN] Setup finished with warnings or errors (exit code %RC%).
)

set "SKIP_PAUSE="
if defined CI set "SKIP_PAUSE=1"
echo %* | findstr /i /c:"-Json" /c:"-NoPause" >nul 2>&1 && set "SKIP_PAUSE=1"

if not defined SKIP_PAUSE (
    echo %cmdcmdline% | findstr /i /c:"/c" >nul 2>&1 && (
        if /i "%~1"=="" pause
    )
)

endlocal & exit /b %RC%
