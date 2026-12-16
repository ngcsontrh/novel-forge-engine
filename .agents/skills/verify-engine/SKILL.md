---
name: verify-engine
description: >-
  Use this skill to run the full verification harness for NovelForge Engine:
  strict Roslyn analyzer build, xUnit v3 test suite, NativeAOT publish check,
  and optional Linux container test via Podman in WSL.
---

# Verification Harness

Run these checks after code changes to guarantee zero warnings, passing tests, and clean NativeAOT builds.

## 1. Strict Analyzer Build (Windows PowerShell)
```powershell
dotnet build NovelForgeEngine.slnx -c Release -p:AnalysisLevel=latest-recommended -p:EnforceCodeStyleInBuild=true --no-incremental
```
- `NovelForgeEngine.AI` and `NovelForgeEngine.API` MUST compile with **0 warnings, 0 errors**.

## 2. Run xUnit v3 Test Suite
```powershell
dotnet test --project NovelForgeEngine.AI.Tests/NovelForgeEngine.AI.Tests.csproj -c Release
```
- All unit tests must pass. Integration tests automatically run if `HachimiMT-60-QT-ONNX-FP32` exists locally (or `NOVELFORGE_MODEL_DIR` is set) and skip cleanly otherwise.

## 3. Verify NativeAOT Publish (Zero AOT/Trim Warnings)
```powershell
dotnet publish NovelForgeEngine.API/NovelForgeEngine.API.csproj -c Release -o "$env:TEMP\novelforge-aot-check"
```
- Confirm **0 IL2xxx / IL3xxx trim or AOT warnings**.

## 4. Optional: Verify Linux Container (WSL + Podman)
```powershell
wsl -d AlmaLinux-10 -- bash -lc "cd /mnt/d/Projects/novel-forge-engine && podman build -f NovelForgeEngine.API/Dockerfile -t novelforge-engine:test ."
```
- Mount the ONNX model directory to `/app/models/HachimiMT-60-QT-ONNX-FP32:ro` and verify `GET /api/health` and `POST /api/translate`.
