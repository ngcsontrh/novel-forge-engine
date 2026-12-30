# AGENTS.md — NovelForge Engine

Companion sidecar engine for [`novel-forge`](https://github.com/ngcsontrh/novel-forge), built with **.NET 11 NativeAOT** and **ONNX Runtime** (CPU; currently providing offline ZH → VI novel translation via `HachimiMT-60-QT`).

## Source of Truth
- **Architecture & coding rules**: [.agents/rules/architecture-and-conventions.md](.agents/rules/architecture-and-conventions.md)
- **Project skills (runbooks)**:
  - [.agents/skills/add-api-endpoint/SKILL.md](.agents/skills/add-api-endpoint/SKILL.md) — adding Minimal API endpoints, DTOs, and DI services
  - [.agents/skills/add-ai-module/SKILL.md](.agents/skills/add-ai-module/SKILL.md) — adding AI modules and tests in `NovelForgeEngine.AI`
  - [.agents/skills/desktop-dev/SKILL.md](.agents/skills/desktop-dev/SKILL.md) — developing and visually verifying `NovelForgeEngine.Desktop` with Avalonia 12 & `avalonia-docs`/`xamlmcp` MCP
  - [.agents/skills/verify-engine/SKILL.md](.agents/skills/verify-engine/SKILL.md) — build, test, NativeAOT, and container verification harness

## Quick Commands
```powershell
# Full verification harness (strict build -warnaserror, xUnit v3 tests, NativeAOT publish)
.\scripts\verify.ps1

# Fast build + tests only (skip NativeAOT link)
.\scripts\verify.ps1 -SkipAot
```

## Non-Negotiable Invariants
- **Centralized build & packages**: manage all NuGet versions in `Directory.Packages.props` (never put `Version="..."` in `.csproj`) and shared MSBuild/analyzer settings in `Directory.Build.props`.
- **Zero reflection** in `src/NovelForgeEngine.API` and `src/NovelForgeEngine.AI` (`PublishAot=true`, `InvariantGlobalization=true`). Register all API DTOs in `src/NovelForgeEngine.API/Dtos/AppJsonSerializerContext.cs`.
- **Minimal visibility**: default to `internal sealed`; only expose `public` contracts in `NovelForgeEngine.AI` that `NovelForgeEngine.API` actually consumes.
- **Strict layering**: endpoints only map routes and delegate to DI services under `src/NovelForgeEngine.API/Services/`.
- **Source-generated logging**: use `[LoggerMessage]` partial methods (`CA1873`).
- **XML docs**: document types/members with `/// <summary>` and use `/// <inheritdoc />` on implementations.
- **No ONNX weights in Git**: never commit `*.onnx` or `HachimiMT-60-QT-ONNX-FP32/`.
- **Conventional Commits**: `feat`, `fix`, `refactor`, `test`, `docs`, `chore`, `build`.
