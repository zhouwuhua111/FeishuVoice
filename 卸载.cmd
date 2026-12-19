@echo off
setlocal
chcp 65001 >nul
cd /d "%~dp0"
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0uninstall.ps1"
set "RC=%ERRORLEVEL%"
echo.
if "%RC%"=="0" (
  echo [OK] FeishuVoice uninstalled.
) else (
  echo [NOTICE] Uninstall finished with warnings or errors. Exit code %RC%.
)
echo.
pause
exit /b %RC%
