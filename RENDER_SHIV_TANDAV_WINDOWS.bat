@echo off
setlocal
title Shiv Tandav VR Render (Windows GPU)
cd /d "%~dp0"

REM === Optional Quick Settings (double-click runs 720p24 NVENC/auto both POV + Avatar Cam) ===
set "MODE=both"
set "ANGLE=auto"
set "WIDTH=1280"
set "HEIGHT=720"
set "FPS=24"
set "ENCODER=auto"

powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0render_shiv_tandav_win.ps1" -Mode "%MODE%" -Angle "%ANGLE%" -Width %WIDTH% -Height %HEIGHT% -Fps %FPS% -Encoder "%ENCODER%" %*
set "EXIT_CODE=%errorlevel%"

echo.
if not "%EXIT_CODE%"=="0" (
    echo [FAILED] Render exited with code %EXIT_CODE%. See messages above.
) else (
    echo [DONE] Videos saved in: %~dp0
)
pause
exit /b %EXIT_CODE%
