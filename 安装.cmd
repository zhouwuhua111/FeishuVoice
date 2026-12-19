@echo off
setlocal
chcp 65001 >nul
cd /d "%~dp0"
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0install.ps1"
set "RC=%ERRORLEVEL%"
echo.
if "%RC%"=="0" (
  echo [OK] FeishuVoice installed successfully.
) else if "%RC%"=="2" (
  echo [NOTICE] FeishuVoice installed, but there are warnings above. Read install-last.log or hand it to an Agent.
) else (
  echo [ERROR] Installation failed. Exit code %RC%. Read the messages above.
)
echo.
pause
exit /b %RC%
