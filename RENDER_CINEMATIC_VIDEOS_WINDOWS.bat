@echo off
setlocal
title Ravanhatta Photorealistic Cinema Render (Tandav + Happy Birthday)
cd /d "%~dp0"

REM === Photorealistic Cinema Settings (1080p @ 30fps NVENC GPU, Multi-Angle Director's Cut + Macro Close-Ups) ===
REM === Supported REELS: master, closeup, pov, low_hero, ots_pov, crane_sweep (comma-separated, e.g. master,closeup,pov) ===
set "SONG=both"
set "REELS=master,closeup"
set "WIDTH=1920"
set "HEIGHT=1080"
set "FPS=30"
set "ENCODER=auto"

powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0render_cinematic_videos_win.ps1" -Song "%SONG%" -Reels "%REELS%" -Width %WIDTH% -Height %HEIGHT% -Fps %FPS% -Encoder "%ENCODER%" %*
set "EXIT_CODE=%errorlevel%"

echo.
if not "%EXIT_CODE%"=="0" (
    echo [FAILED] Render exited with code %EXIT_CODE%. See messages above.
) else (
    echo [DONE] Cinematic videos saved in: %~dp0CinematicVideos\
)
pause
exit /b %EXIT_CODE%
