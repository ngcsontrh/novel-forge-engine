@echo off
setlocal
chcp 65001 >nul
title NovelForge Engine - Download ONNX Model

echo ============================================================
echo   NovelForge Engine - Download Prebuilt ONNX Model
echo ============================================================
echo.
echo   [1] HachimiMT-60-QT - FP32  (~467 MB, Default)
echo   [2] HachimiMT-60-QT - INT8  (~240 MB)
echo   [3] HachimiMT-40-QT - FP32  (~406 MB)
echo   [4] HachimiMT-40-QT - INT8  (~286 MB)
echo   [5] Both 60-QT + 40-QT (FP32)
echo.
set "CHOICE=1"
set /p "CHOICE=Select option [1-5] (default 1): "

set "PS_SCRIPT=%~dp0download-model.ps1"
echo.

if "%CHOICE%"=="1" (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%PS_SCRIPT%" -Model hachimi60 -Dtype fp32
) else if "%CHOICE%"=="2" (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%PS_SCRIPT%" -Model hachimi60 -Dtype int8
) else if "%CHOICE%"=="3" (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%PS_SCRIPT%" -Model hachimi40 -Dtype fp32
) else if "%CHOICE%"=="4" (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%PS_SCRIPT%" -Model hachimi40 -Dtype int8
) else if "%CHOICE%"=="5" (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%PS_SCRIPT%" -Model hachimi60 -Dtype fp32
    if errorlevel 1 goto :done
    echo.
    powershell -NoProfile -ExecutionPolicy Bypass -File "%PS_SCRIPT%" -Model hachimi40 -Dtype fp32
) else (
    echo Invalid choice: %CHOICE%
)

:done
echo.
pause
endlocal
