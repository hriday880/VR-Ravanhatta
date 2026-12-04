@echo off
setlocal
title Bella Ciao Ravanhatta Render (Windows GPU)
cd /d "%~dp0"

REM ================================================================
REM  Double-click to render bella_ciao_performance.mp4
REM  (standing Rajasthani avatar playing Bella Ciao on the Ravanhatta,
REM   no app UI, hands mounted on the wrists, synced Bhopa audio)
REM
REM  Needs: Unity 6000.x (Unity Hub default install path is auto-found)
REM         ffmpeg is auto-downloaded on first run; NVIDIA NVENC auto-used
REM ================================================================
set "ANGLE=auto"
set "POSTURE=stand"
set "WIDTH=1920"
set "HEIGHT=1080"
set "FPS=30"
set "ENCODER=auto"

powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0render_bella_ciao_win.ps1" -Angle "%ANGLE%" -Posture "%POSTURE%" -Width %WIDTH% -Height %HEIGHT% -Fps %FPS% -Encoder "%ENCODER%" %*
set "EXIT_CODE=%errorlevel%"

echo.
if not "%EXIT_CODE%"=="0" (
    echo [FAILED] Render exited with code %EXIT_CODE%. See messages above.
) else (
    echo [DONE] Video saved: %~dp0bella_ciao_performance.mp4
)
pause
exit /b %EXIT_CODE%
