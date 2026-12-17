---
name: add-api-endpoint
description: >-
  Use this skill when adding or updating a Minimal API endpoint, DTO, or endpoint
  group in NovelForgeEngine.API while preserving NativeAOT compatibility, DI layering,
  DTO organization, and up-to-date OpenAPI documentation.
---

# Add API Endpoint Runbook

Follow this exact structure when adding a new endpoint or route group to `NovelForgeEngine.API`:

## Steps

1. **Create or update DTOs** in `src/NovelForgeEngine.API/Dtos/<Group>Dtos.cs`:
   - Mark all records `internal sealed record`.
   - Place Request and Response records side-by-side under a route comment (e.g., `// POST /api/<group>/<action>`).
   - Add XML `/// <summary>` and `<param>` docs.
2. **Register DTOs for NativeAOT JSON** in `src/NovelForgeEngine.API/Dtos/AppJsonSerializerContext.cs`:
   - Add `[JsonSerializable(typeof(YourRequestDto))]` and `[JsonSerializable(typeof(YourResponseDto))]` under the matching group comment.
3. **Create Service interface & implementation**:
   - Interface: `src/NovelForgeEngine.API/Services/Interfaces/I<Group>ApiService.cs` (`internal interface`, namespace `NovelForgeEngine.API.Services`).
   - Implementation: `src/NovelForgeEngine.API/Services/Implementations/<Group>ApiService.cs` (`internal sealed class`, `/// <inheritdoc />`).
   - Put all input validation, byte-size guards, DTO mapping, and orchestration in the service — NEVER inside the endpoint file.
   - Register the service in `src/NovelForgeEngine.API/Extensions/ServiceCollectionExtensions.cs` (`AddSingleton` if stateless).
4. **Create or update thin Endpoint mapper** in `src/NovelForgeEngine.API/Endpoints/<Group>Endpoints.cs`:
   - Mark `internal static class`.
   - Use `endpoints.MapGroup("/api/<group>").WithTags("<Group>")`.
   - Delegate directly to `I<Group>ApiService` and attach complete OpenAPI metadata: `.WithName(...)`, `.WithSummary(...)`, `.WithDescription(...)`, and `.Produces<...>(...)` for every possible response status code (`200`, `413`, `422`, `503`, etc.).
   - Wire `app.Map<Group>Endpoints();` in `src/NovelForgeEngine.API/Extensions/WebApplicationExtensions.cs`.
5. **Update `.http` samples** in `src/NovelForgeEngine.API/NovelForgeEngine.API.http`.
6. **Regenerate OpenAPI documentation (Mandatory on every API add/update)**:
   - Run the API in `Development` mode and export `/openapi/v1.json` to `docs/openapi.json`:
     ```powershell
     .\scripts\export-openapi.ps1
     ```
   - Verify `docs/openapi.json` reflects all new/updated routes, tags, summaries, descriptions, status codes, and DTO schemas.
7. **Verify** using the `verify-engine` skill (strict build + NativeAOT publish).
