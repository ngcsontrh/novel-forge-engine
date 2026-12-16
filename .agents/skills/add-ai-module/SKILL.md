---
name: add-ai-module
description: >-
  Use this skill when adding a new AI model, processor, or core service to
  NovelForgeEngine.AI while keeping NativeAOT compatibility, minimal visibility,
  and full unit test coverage.
---

# Add AI Module Runbook

Follow these rules when extending `NovelForgeEngine.AI`:

## Steps

1. **Choose the right folder** (keep root namespace `NovelForgeEngine.AI` for ergonomic consumption):
   - `Abstractions/` — Public interfaces consumed by `NovelForgeEngine.API`.
   - `Models/` — Public request/result/option records, or `internal` internal-only options.
   - `Services/` — `internal sealed` implementations of public abstractions.
   - `Inference/`, `Tokenization/`, `TextProcessing/` — `internal` core logic.
2. **Keep NativeAOT & InvariantGlobalization safe**:
   - Avoid reflection (`JsonSerializer.Deserialize<T>`, `Activator.CreateInstance`, etc.).
   - Avoid ICU-dependent `string.Normalize` when targeting `InvariantGlobalization=true`.
   - Keep native ONNX handles (`InferenceSession`, `RunOptions`, `OrtValue`) explicitly disposed.
3. **Register via DI**:
   - Wire into `src/NovelForgeEngine.AI/Extensions/ServiceCollectionExtensions.cs` using `TryAddSingleton` so tests can override dependencies.
4. **Add XML docs**:
   - Document public/internal types and members with `/// <summary>`, and use `/// <inheritdoc />` on implementations.
5. **Add unit tests** in `tests/NovelForgeEngine.AI.Tests/` mirroring the folder structure:
   - Use xUnit v3 (`[Fact]`, `[Theory]`).
   - Any test requiring external model weights MUST live in `Integration/` and call `Assert.Skip(...)` when weights are missing.
6. **Verify** using the `verify-engine` skill.
