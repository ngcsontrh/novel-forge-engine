# GitHub Copilot Instructions — NovelForge Engine

Follow the full project rules in [AGENTS.md](../AGENTS.md) and [.agents/rules/architecture-and-conventions.md](../.agents/rules/architecture-and-conventions.md).

## Key Constraints
- **Stack**: .NET 11, Minimal API with `<PublishAot>true</PublishAot>` and `<InvariantGlobalization>true</InvariantGlobalization>`, ONNX Runtime CPU (`Microsoft.ML.OnnxRuntime`), xUnit v3 (`xunit.v3.mtp-v2`).
- **NativeAOT**: Never use reflection-based JSON serialization or `IConfiguration.Bind`. Register every new API DTO in `NovelForgeEngine.API/Dtos/AppJsonSerializerContext.cs`.
- **Visibility**: Default to `internal sealed`. Only keep cross-assembly contracts `public` in `NovelForgeEngine.AI`; keep all types in `NovelForgeEngine.API` `internal`.
- **API structure**: `Dtos/` (request & response paired per endpoint), `Endpoints/` (thin route mapping only), `Services/Interfaces/` + `Services/Implementations/` (all validation & logic), `BackgroundServices/`, `Extensions/`.
- **Logging & Docs**: Use `[LoggerMessage]` source-generated logging, file-scoped namespaces, XML `/// <summary>`, and `/// <inheritdoc />`.
- **Verification**: Ensure `dotnet build NovelForgeEngine.slnx -c Release` has 0 warnings and `dotnet test --project NovelForgeEngine.AI.Tests/NovelForgeEngine.AI.Tests.csproj -c Release` passes.
