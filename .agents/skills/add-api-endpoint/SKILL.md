---
name: add-api-endpoint
description: >-
  Use this skill when adding a new Minimal API endpoint or endpoint group to
  NovelForgeEngine.API while preserving NativeAOT compatibility, DI layering,
  and DTO organization.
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
4. **Create thin Endpoint mapper** in `src/NovelForgeEngine.API/Endpoints/<Group>Endpoints.cs`:
   - Mark `internal static class`.
   - Use `endpoints.MapGroup("/api/<group>").WithTags("<Group>")`.
   - Delegate directly to `I<Group>ApiService` and call `.WithName(...)`.
   - Wire `app.Map<Group>Endpoints();` in `src/NovelForgeEngine.API/Extensions/WebApplicationExtensions.cs`.
5. **Update `.http` samples** in `src/NovelForgeEngine.API/NovelForgeEngine.API.http`.
6. **Verify** using the `verify-engine` skill (strict build + NativeAOT publish).
