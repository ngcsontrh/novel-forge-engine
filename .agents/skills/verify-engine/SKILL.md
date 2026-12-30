---
name: verify-engine
description: >-
  Use this skill to run the full verification harness for NovelForge Engine:
  strict Roslyn analyzer build, xUnit v3 test suite, NativeAOT publish check,
  and optional Linux container test via Podman in WSL.
---

# Verification Harness

Run these checks after code changes to guarantee zero warnings, passing tests, and clean NativeAOT builds.

## 1. Run Full Verification Script (Recommended)
```powershell
.\scripts\verify.ps1
```
This runs in order with `-warnaserror`:
1. `dotnet build NovelForgeEngine.slnx -c Release --no-incremental -warnaserror` and `dotnet build src/NovelForgeEngine.Desktop/NovelForgeEngine.Desktop.csproj -c Debug --no-incremental -warnaserror` (analyzers enforced via `Directory.Build.props`)
2. Unit tests:
   - `dotnet test --project tests/NovelForgeEngine.AI.Tests/NovelForgeEngine.AI.Tests.csproj -c Release --no-build`
   - `dotnet test --project tests/NovelForgeEngine.Cli.Tests/NovelForgeEngine.Cli.Tests.csproj -c Release --no-build`
   - `dotnet test --project tests/NovelForgeEngine.Desktop.Tests/NovelForgeEngine.Desktop.Tests.csproj -c Release --no-build`
3. NativeAOT publish checks:
   - `dotnet publish src/NovelForgeEngine.API/NovelForgeEngine.API.csproj -c Release -warnaserror`
   - `dotnet publish src/NovelForgeEngine.Cli/NovelForgeEngine.Cli.csproj -c Release -warnaserror`

Use `.\scripts\verify.ps1 -SkipAot` during rapid iteration.

## 2. Optional: Verify Linux Container (WSL + Podman)
```powershell
wsl -d AlmaLinux-10 -- bash -lc "cd /mnt/d/Projects/novel-forge-engine && podman build -f src/NovelForgeEngine.API/Dockerfile -t novelforge-engine:test ."
```
- Mount the local `models/` directory to `/app/models:ro` (e.g. `-v "$PWD/models:/app/models:ro"`) and verify `GET /api/health` and `POST /api/translate`.
