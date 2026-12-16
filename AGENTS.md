# AGENTS.md — NovelForge Engine

Companion sidecar engine for [`novel-forge`](https://github.com/ngcsontrh/novel-forge), built with **.NET 11 NativeAOT** and **ONNX Runtime CPU** (currently providing offline ZH → VI novel translation via `HachimiMT-60-QT`).

## Source of Truth
- **Architecture & coding rules**: [.agents/rules/architecture-and-conventions.md](.agents/rules/architecture-and-conventions.md)
- **Project skills (runbooks)**:
  - [.agents/skills/add-api-endpoint/SKILL.md](.agents/skills/add-api-endpoint/SKILL.md) — adding Minimal API endpoints, DTOs, and DI services
  - [.agents/skills/add-ai-module/SKILL.md](.agents/skills/add-ai-module/SKILL.md) — adding AI modules and tests in `NovelForgeEngine.AI`
  - [.agents/skills/verify-engine/SKILL.md](.agents/skills/verify-engine/SKILL.md) — build, test, NativeAOT, and container verification harness

## Quick Commands
```powershell
# Build with recommended Roslyn analyzers
dotnet build NovelForgeEngine.slnx -c Release -p:AnalysisLevel=latest-recommended -p:EnforceCodeStyleInBuild=true

# Run xUnit v3 test suite
dotnet test --project NovelForgeEngine.AI.Tests/NovelForgeEngine.AI.Tests.csproj -c Release

# Verify NativeAOT publish (zero IL2xxx/IL3xxx warnings)
dotnet publish NovelForgeEngine.API/NovelForgeEngine.API.csproj -c Release -o "$env:TEMP\novelforge-aot-check"
```

## Non-Negotiable Invariants
- **Zero reflection** in `NovelForgeEngine.API` and `NovelForgeEngine.AI` (`PublishAot=true`, `InvariantGlobalization=true`). Register all API DTOs in `NovelForgeEngine.API/Dtos/AppJsonSerializerContext.cs`.
- **Minimal visibility**: default to `internal sealed`; only expose `public` contracts in `NovelForgeEngine.AI` that `NovelForgeEngine.API` actually consumes.
- **Strict layering**: endpoints only map routes and delegate to DI services under `NovelForgeEngine.API/Services/`.
- **Source-generated logging**: use `[LoggerMessage]` partial methods (`CA1873`).
- **XML docs**: document types/members with `/// <summary>` and use `/// <inheritdoc />` on implementations.
- **No ONNX weights in Git**: never commit `*.onnx` or `HachimiMT-60-QT-ONNX-FP32/`.
- **Conventional Commits**: `feat`, `fix`, `refactor`, `test`, `docs`, `chore`, `build`.
