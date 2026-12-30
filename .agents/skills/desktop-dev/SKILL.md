---
name: desktop-dev
description: >-
  Use this skill when developing, modifying, or verifying the Avalonia UI
  desktop application (src/NovelForgeEngine.Desktop). Covers MVVM conventions,
  Central Package Management, Debug-only diagnostic agents, using the
  avalonia-docs and xamlmcp MCP servers, and running the live UI smoke test.
---

# Desktop Development Harness (Avalonia UI)

`src/NovelForgeEngine.Desktop` is a **Desktop MVVM** app built with **Avalonia `12.2.2`** and **`CommunityToolkit.Mvvm` `8.4.2`**, targeting `net11.0` via `Directory.Build.props`.

## 1. Architecture & Invariants
- **Centralized packages**: add or bump NuGet versions in `Directory.Packages.props` only (never put `Version="..."` in `.csproj`).
- **Debug-only diagnostic packages**: keep both `AvaloniaUI.DiagnosticsSupport` and `XamlMcp.Avalonia` excluded from `Release` builds (`IncludeAssets="None"`, `PrivateAssets="All"` when `'$(Configuration)' != 'Debug'`), and keep startup hooks (`WithDeveloperTools()`, `this.AttachXamlMcp()`) wrapped in `#if DEBUG`.
- **Trimming / AOT-friendly MVVM**:
  - Do **not** add a reflection-based `ViewLocator` (scaffolded with `--remove-view-locator`).
  - Use `CommunityToolkit.Mvvm` source generators (`[ObservableProperty]`, `[RelayCommand]`) on `partial` ViewModel classes inheriting `ViewModelBase`.
  - Use compiled bindings (`x:DataType`) in AXAML views.
- **Documentation & analyzers**: `Directory.Build.props` enforces `AnalysisLevel=latest-recommended` and `EnforceCodeStyleInBuild=true`. Verify both `Debug` and `Release` builds pass with `-warnaserror` (or zero warnings).

## 2. MCP Workflow (`.vscode/mcp.json`)
Two MCP servers are configured for desktop development:

1. **`avalonia-docs`** (remote HTTP: `https://docs-mcp.avaloniaui.net/mcp`, free):
   - Call `get_avalonia_expert_rules` before writing non-trivial AXAML/MVVM code.
   - Use `search_avalonia_docs` and `lookup_avalonia_api` for Avalonia `12.x` APIs instead of guessing from older 11.x patterns.
2. **`xamlmcp`** (local stdio: `XamlMcp.Server@1.0.0`, Apache-2.0):
   - Launch `NovelForgeEngine.Desktop` in **Debug** mode (`AttachXamlMcp()` is active only in Debug).
   - Call `list-apps` → `attach(instanceId)` → inspect with `tree`, `search`, `ancestors`, `props`, `styles`, `bindings`, `failures`, `resources`, `assets`.
   - Visually verify changes with `screenshot` (returns a PNG image).
   - Test interactions with `input`, `action`, `set-prop`, `pseudo-class`, and `wait-for`, then check `failures` for binding or dispatcher errors.
   - Call `detach` when finished.

### Runtime Gotcha (`net10.0` vs `net11.0`)
- `NovelForgeEngine.Desktop` builds/runs on **.NET 11** (e.g. `~/.dotnet` on Linux devboxes).
- `XamlMcp.Server` `1.0.0` targets **.NET 10**. If `DOTNET_ROOT` only contains .NET 11, launch `xamlmcp` with `DOTNET_ROOT=/usr/lib/dotnet` (where .NET 10 is installed) or `DOTNET_ROLL_FORWARD=Major`.
- On headless Linux environments, ensure `DISPLAY` is set (e.g. `DISPLAY=:99` via Xvfb) before launching the app.

## 3. Build & Live MCP Verification
```bash
# Build both Debug (with XamlMcp) and Release (without diagnostic agents)
dotnet build src/NovelForgeEngine.Desktop/NovelForgeEngine.Desktop.csproj -c Debug
dotnet build src/NovelForgeEngine.Desktop/NovelForgeEngine.Desktop.csproj -c Release

# Automated end-to-end smoke test (launches app in Debug, verifies xamlmcp attach, tree, screenshot)
python3 scripts/verify-desktop-mcp.py
```

Pass `--build` to `scripts/verify-desktop-mcp.py` to build Debug before running the smoke test, or `--save-screenshot <path.png>` to inspect the rendered PNG manually.
