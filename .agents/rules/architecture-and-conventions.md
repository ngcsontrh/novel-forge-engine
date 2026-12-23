---
description: Core architecture, NativeAOT constraints, visibility, DI, and coding conventions for NovelForge Engine.
---

# NovelForge Engine — Architecture & Coding Conventions

## Project Overview
`NovelForgeEngine` is a cross-platform **.NET 11 NativeAOT** companion engine (sidecar/microservice) for `novel-forge` (`https://github.com/ngcsontrh/novel-forge`).
Currently it provides offline Chinese → Vietnamese novel translation powered by ONNX Runtime (`HachimiMT-60-QT`) with cross-platform CPU and GPU/accelerator execution providers (CUDA, TensorRT, WebGPU, OpenVINO).

## Solution Layout
- `src/NovelForgeEngine.AI/` — Core AI & processing class library (`IsAotCompatible=true`).
  - `Abstractions/` — Public service interfaces (`ITranslatorManager`, `ITranslationService`).
  - `Extensions/` — DI registration (`AddNovelForgeAI`).
  - `Inference/` — ONNX sessions, greedy/beam search, tensor math (`internal`).
  - `Models/` — Public contracts/options and internal options.
  - `Services/` — Concrete implementations (`internal sealed`).
  - `TextProcessing/` — Chunking, glossary split/join, dialogue quote post-processing (`internal`).
  - `Tokenization/` — SentencePiece MarianMT tokenizer (`internal`).
- `src/NovelForgeEngine.API/` — Minimal API executable (`PublishAot=true`, `InvariantGlobalization=true`, Linux Docker).
  - `BackgroundServices/` — `BackgroundService` implementations (e.g., `ModelPreloadHostedService`).
  - `Dtos/` — Request/response records grouped by endpoint + `AppJsonSerializerContext`.
  - `Endpoints/` — Thin route-group mappers (`SystemEndpoints`, `TranslateEndpoints`). No business logic here.
  - `Extensions/` — `ServiceCollectionExtensions` (`AddNovelForgeApi`) and `WebApplicationExtensions` (`MapNovelForgeEndpoints`).
  - `Services/Interfaces/` & `Services/Implementations/` — API validation, DTO mapping, orchestration.
- `tests/NovelForgeEngine.AI.Tests/` — xUnit v3 (`xunit.v3.mtp-v2` + `Microsoft.Testing.Platform`). Uses `InternalsVisibleTo` to test internal AI classes.

## Mandatory Engineering Rules
1. **NativeAOT & Zero Reflection**:
   - NEVER use reflection-based `JsonSerializer.Deserialize<T>` / `Serialize<T>` or `IConfiguration.Bind<T>()`.
   - Register every top-level API Request/Response DTO in `src/NovelForgeEngine.API/Dtos/AppJsonSerializerContext.cs`.
   - Use `JsonDocument.Parse` for ad-hoc JSON parsing inside `NovelForgeEngine.AI`.
2. **InvariantGlobalization Safety**:
   - `NovelForgeEngine.API` runs with `<InvariantGlobalization>true</InvariantGlobalization>` (no ICU).
   - NEVER rely on `string.Normalize(NormalizationForm.FormKC)` for CJK fullwidth punctuation; use explicit character mapping (`MarianTokenizer.NormalizeForSentencePiece`).
3. **Minimal Visibility**:
   - Default to `internal` (and `sealed` for classes/records).
   - Only mark types `public` in `NovelForgeEngine.AI` if consumed by another assembly (`NovelForgeEngine.API`).
   - Keep all types in `NovelForgeEngine.API` `internal`.
4. **Dependency Injection**:
   - All services must be injected via DI (never `new` services inside endpoints or `Program.cs`).
   - Keep `ITranslatorManager`, `ITranslationService`, and stateless API services registered as **Singleton** (`TryAddSingleton` in AI library).
   - Use **Scoped** only when per-request stateful resources (e.g., `DbContext`) are introduced.
5. **Logging & Performance**:
   - Always use `[LoggerMessage]` source-generated partial methods (avoids `CA1873` array allocations and is AOT-friendly).
   - Never pass an inline `new RunOptions()` to ONNX `InferenceSession.Run(...)`; reuse a managed, disposed `RunOptions` instance to prevent GC finalizer crashes (`0xC0000005`).
6. **Code Style & Documentation**:
   - Follow `.editorconfig` (file-scoped namespaces enforced as warning; 4-space indent for `.cs`, 2-space for `.json`/`.csproj`/`.slnx`; LF for `Dockerfile`).
   - Document all public and internal types/members with XML `/// <summary>` and use `/// <inheritdoc />` on interface implementations and overrides.
   - Use **Conventional Commits** (`feat`, `fix`, `refactor`, `test`, `docs`, `chore`, `build`).
7. **Large Model Assets**:
   - NEVER commit `*.onnx`, `*.onnx.data`, or `HachimiMT-60-QT-ONNX-FP32/` to Git.
   - Integration tests depending on local ONNX weights MUST call `Assert.Skip(...)` when weights are absent so CI stays green.
