@echo off
setlocal
title Bella Ciao - render ALL videos (Windows GPU)
cd /d "%~dp0"

REM ================================================================
REM  Renders all three Bella Ciao videos one after another:
REM    bella_ciao_performance.mp4  (cinematic multi-camera cut)
REM    bella_ciao_front.mp4        (locked front view)
REM    bella_ciao_pov.mp4          (first-person VR POV)
REM ================================================================
set "FAILED=0"
for %%A in (auto front pov) do (
    echo.
    echo ===== Rendering camera: %%A =====
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0render_bella_ciao_win.ps1" -Angle "%%A" -Posture stand -Width 1920 -Height 1080 -Fps 30 -Encoder auto %*
    if errorlevel 1 set "FAILED=1"
)
echo.
if "%FAILED%"=="1" (echo [FAILED] At least one render failed. See messages above.) else (echo [DONE] bella_ciao_performance.mp4, bella_ciao_front.mp4, bella_ciao_pov.mp4)
pause
