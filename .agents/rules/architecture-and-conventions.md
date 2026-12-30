---
description: Core architecture, NativeAOT constraints, visibility, DI, and coding conventions for NovelForge Engine.
---

# NovelForge Engine — Architecture & Coding Conventions

## Project Overview
`NovelForgeEngine` is a cross-platform **.NET 11 NativeAOT** companion engine (sidecar/microservice) for `novel-forge` (`https://github.com/ngcsontrh/novel-forge`).
Currently it provides offline Chinese → Vietnamese novel translation powered by ONNX Runtime (`HachimiMT-60-QT`) on CPU.

## Solution Layout
- `src/NovelForgeEngine.AI/` — Core AI & processing class library (`IsAotCompatible=true`).
  - `Abstractions/` — Public service interfaces (`ITranslatorManager`, `ITranslationService`, `IDictionaryService`).
  - `Extensions/` — DI registration (`AddNovelForgeAI`).
  - `Inference/` — ONNX sessions, greedy/beam search, tensor math (`internal`).
  - `Models/` — Public contracts/options and internal options.
  - `Services/` — Concrete implementations (`internal sealed`).
  - `TextProcessing/` — Chunking, glossary split/join, dialogue quote post-processing (`internal`).
  - `Tokenization/` — SentencePiece MarianMT tokenizer (`internal`).
- `src/NovelForgeEngine.API/` — Minimal API executable (`PublishAot=true`, `InvariantGlobalization=true`, Linux Docker).
  - `BackgroundServices/` — `BackgroundService` implementations (e.g., `ModelPreloadHostedService`).
  - `Dtos/` — Request/response records grouped by endpoint + `AppJsonSerializerContext`.
  - `Endpoints/` — Thin route-group mappers (`SystemEndpoints`, `TranslateEndpoints`, `DictionaryEndpoints`). No business logic here.
  - `Extensions/` — `ServiceCollectionExtensions` (`AddNovelForgeApi`) and `WebApplicationExtensions` (`MapNovelForgeEndpoints`).
  - `Services/Interfaces/` & `Services/Implementations/` — API validation, DTO mapping, orchestration.
- `src/NovelForgeEngine.Cli/` — NativeAOT stdio sidecar executable (`PublishAot=true`, `InvariantGlobalization=true`).
  - `Configuration/` — CLI argument parsing and model storage/selection options.
  - `Dtos/` — Sidecar protocol DTOs + `CliJsonSerializerContext`.
  - `Extensions/` — DI registration for CLI services.
  - `Services/` — Model downloader, preload runner, stdio dispatcher/server.
- `src/NovelForgeEngine.Desktop/` — Cross-platform Avalonia 12 MVVM desktop app (self-contained release; launches `NovelForgeEngine.Cli` sidecar).
  - `Services/Sidecar/` — `ISidecarClient`, `SidecarProcessClient`, `SidecarBinaryLocator`, `DesktopJsonSerializerContext`.
  - `ViewModels/` & `Views/` — `CommunityToolkit.Mvvm` source-generated ViewModels + compiled-binding AXAML views.
- `tests/NovelForgeEngine.AI.Tests/`, `tests/NovelForgeEngine.Cli.Tests/`, `tests/NovelForgeEngine.Desktop.Tests/` — xUnit v3 (`xunit.v3.mtp-v2` + `Microsoft.Testing.Platform`). Each uses `InternalsVisibleTo` to test internal types of its target assembly.

## Mandatory Engineering Rules
1. **NativeAOT & Zero Reflection**:
   - NEVER use reflection-based `JsonSerializer.Deserialize<T>` / `Serialize<T>` or `IConfiguration.Bind<T>()`.
   - Register every top-level DTO in its assembly's source-generated JSON context:
     - API: `src/NovelForgeEngine.API/Dtos/AppJsonSerializerContext.cs`
     - CLI: `src/NovelForgeEngine.Cli/Dtos/CliJsonSerializerContext.cs`
     - Desktop sidecar client: `src/NovelForgeEngine.Desktop/Services/Sidecar/DesktopJsonSerializerContext.cs`
   - Use `JsonDocument.Parse` for ad-hoc JSON parsing inside `NovelForgeEngine.AI`.
2. **InvariantGlobalization Safety**:
   - `NovelForgeEngine.API` and `NovelForgeEngine.Cli` run with `<InvariantGlobalization>true</InvariantGlobalization>` (no ICU).
   - NEVER rely on `string.Normalize(NormalizationForm.FormKC)` for CJK fullwidth punctuation; use explicit character mapping (`MarianTokenizer.NormalizeForSentencePiece`).
3. **Minimal Visibility**:
   - Default to `internal` (and `sealed` for classes/records).
   - Only mark types `public` in `NovelForgeEngine.AI` if consumed by another assembly (`NovelForgeEngine.API` or `NovelForgeEngine.Cli`).
   - Keep executable application types in `API`, `Cli`, and `Desktop` `internal` unless required by XAML/Avalonia tooling.
4. **Dependency Injection**:
   - All services must be injected via DI (never `new` services inside endpoints or `Program.cs`).
   - Keep `ITranslatorManager`, `ITranslationService`, and stateless API/CLI services registered as **Singleton** (`TryAddSingleton` in AI library).
   - Use **Scoped** only when per-request stateful resources (e.g., `DbContext`) are introduced.
5. **Desktop App Conventions**:
   - Do **not** add a reflection-based `ViewLocator`; use compiled bindings (`x:DataType`) and `CommunityToolkit.Mvvm` source generators.
   - Keep `AvaloniaUI.DiagnosticsSupport` and `XamlMcp.Avalonia` excluded from `Release` builds (`#if DEBUG` in startup hooks).
   - Locate the bundled CLI sidecar via `SidecarBinaryLocator.Resolve()` (supports beside-exe, `sidecar/` subfolder, and repo dev fallback).
6. **Logging & Performance**:
   - Always use `[LoggerMessage]` source-generated partial methods (avoids `CA1873` array allocations and is AOT-friendly).
   - Never pass an inline `new RunOptions()` to ONNX `InferenceSession.Run(...)`; reuse a managed, disposed `RunOptions` instance to prevent GC finalizer crashes (`0xC0000005`).
7. **Code Style & Documentation**:
   - Follow `.editorconfig` (file-scoped namespaces enforced as warning; 4-space indent for `.cs`, 2-space for `.json`/`.csproj`/`.slnx`; LF for `Dockerfile`).
   - Document all public and internal types/members with XML `/// <summary>` and use `/// <inheritdoc />` on interface implementations and overrides.
   - Use **Conventional Commits** (`feat`, `fix`, `refactor`, `test`, `docs`, `chore`, `build`).
8. **Large Model Assets**:
   - NEVER commit `*.onnx`, `*.onnx.data`, or `HachimiMT-60-QT-ONNX-FP32/` to Git.
   - Integration tests depending on local ONNX weights MUST call `Assert.Skip(...)` when weights are absent so CI stays green.

## CI/CD & Release Conventions
- **CI (`.github/workflows/ci.yml`)** runs 4 independent parallel jobs on `ubuntu-latest` for every push/PR to `main`:
  - `ai` — builds & tests `NovelForgeEngine.AI.Tests` (`-warnaserror`).
  - `api` — builds `NovelForgeEngine.API` (`-warnaserror`) and verifies NativeAOT publish (`linux-x64`).
  - `cli` — builds & tests `NovelForgeEngine.Cli.Tests` (`-warnaserror`) and verifies NativeAOT publish (`linux-x64`).
  - `desktop` — builds `NovelForgeEngine.Desktop` in `Debug` and builds & tests `NovelForgeEngine.Desktop.Tests` in `Release` (`-warnaserror`).
- **CD uses independent workflows per component with separate semantic versions** (each also supports `workflow_dispatch`):
  - **API (`.github/workflows/cd-api.yml`, tag `api-v*`)** — builds & pushes `linux/amd64` Docker image to `ghcr.io/<owner>/<repo>-api` (tags `<ver>`, `<major>.<minor>`, `<major>`, `latest` for stable releases).
  - **CLI (`.github/workflows/cd-cli.yml`, tag `cli-v*`)** — builds NativeAOT binaries for `linux-x64`, `win-x64`, `osx-arm64`, archives as `novelforge-engine-cli-<version>-<rid>.(tar.gz|zip)` with `SHA256SUMS.txt`, and publishes a GitHub Release (`cli-v*`).
  - **Desktop (`.github/workflows/cd-desktop.yml`, tag `desktop-v*`)** — builds the matching CLI NativeAOT sidecar from the same commit into `sidecar/` + self-contained Avalonia Desktop app for `linux-x64`, `win-x64`, `osx-arm64`, archives as `novelforge-engine-desktop-<version>-<rid>.(tar.gz|zip)` with `SHA256SUMS.txt`, and publishes a GitHub Release (`desktop-v*`).
  - Pre-release tags containing `-` (e.g., `api-v1.2.0-beta.1`, `desktop-v0.2.0-rc.1`) do not update `latest` / moving Docker tags and mark GitHub Releases with `--prerelease`.
- Keep local verification (`scripts/verify.ps1`) aligned with CI whenever adding a new project, test suite, or publish target.
