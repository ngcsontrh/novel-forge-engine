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
- **Zero reflection** in `src/NovelForgeEngine.API`, `src/NovelForgeEngine.Cli`, and `src/NovelForgeEngine.AI` (`PublishAot=true`, `InvariantGlobalization=true`). Register DTOs in `AppJsonSerializerContext.cs` (API), `CliJsonSerializerContext.cs` (CLI), and `DesktopJsonSerializerContext.cs` (Desktop sidecar client).
- **Minimal visibility**: default to `internal sealed`; only expose `public` contracts in `NovelForgeEngine.AI` that `NovelForgeEngine.API` or `NovelForgeEngine.Cli` actually consumes.
- **Strict layering**: API endpoints only map routes and delegate to DI services under `src/NovelForgeEngine.API/Services/`; Desktop uses compiled bindings (`x:DataType`), `CommunityToolkit.Mvvm` source generators, and Debug-only diagnostic agents.
- **Source-generated logging**: use `[LoggerMessage]` partial methods (`CA1873`).
- **XML docs**: document types/members with `/// <summary>` and use `/// <inheritdoc />` on implementations.
- **CI/CD alignment**: CI runs separate jobs for `ai`, `api`, `cli`, and `desktop`; CD uses independent workflows & versions (`cd-api.yml` on `api-v*` → GHCR, `cd-cli.yml` on `cli-v*` → GitHub Release, `cd-desktop.yml` on `desktop-v*` → GitHub Release with bundled CLI in `sidecar/`). Keep `scripts/verify.ps1` in sync.
- **No ONNX weights in Git**: never commit `*.onnx` or `HachimiMT-60-QT-ONNX-FP32/`.
- **Conventional Commits**: `feat`, `fix`, `refactor`, `test`, `docs`, `chore`, `build`.
