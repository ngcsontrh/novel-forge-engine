# GitHub Copilot Instructions — NovelForge Engine

Follow the full project rules in [AGENTS.md](../AGENTS.md) and [.agents/rules/architecture-and-conventions.md](../.agents/rules/architecture-and-conventions.md).

## Key Constraints
- **Stack**: .NET 11 (`API` & `CLI` with `<PublishAot>true</PublishAot>` and `<InvariantGlobalization>true</InvariantGlobalization>`, `Desktop` Avalonia 12 MVVM self-contained), ONNX Runtime CPU (`Microsoft.ML.OnnxRuntime`), xUnit v3 (`xunit.v3.mtp-v2`).
- **NativeAOT**: Never use reflection-based JSON serialization or `IConfiguration.Bind`. Register DTOs in `AppJsonSerializerContext.cs` (API), `CliJsonSerializerContext.cs` (CLI), and `DesktopJsonSerializerContext.cs` (Desktop sidecar client).
- **Visibility**: Default to `internal sealed`. Only keep cross-assembly contracts `public` in `NovelForgeEngine.AI`; keep executable app types `internal`.
- **API structure**: `Dtos/` (request & response paired per endpoint), `Endpoints/` (thin route mapping only), `Services/Interfaces/` + `Services/Implementations/` (all validation & logic), `BackgroundServices/`, `Extensions/`.
- **Desktop**: No reflection `ViewLocator`; use compiled bindings (`x:DataType`), `CommunityToolkit.Mvvm` source generators, and keep `AvaloniaUI.DiagnosticsSupport`/`XamlMcp.Avalonia` Debug-only.
- **Logging & Docs**: Use `[LoggerMessage]` source-generated logging, file-scoped namespaces, XML `/// <summary>`, and `/// <inheritdoc />`.
- **CI/CD & Verification**: CI runs separate jobs for `ai`, `api`, `cli`, and `desktop`; CD uses separate workflows & versions (`cd-api.yml` on `api-v*`, `cd-cli.yml` on `cli-v*`, `cd-desktop.yml` on `desktop-v*` bundling CLI in `sidecar/`). Run `.\scripts\verify.ps1` locally.
