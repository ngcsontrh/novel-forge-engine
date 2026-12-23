using NovelForgeEngine.API.Endpoints;
using NovelForgeEngine.API.Middleware;

namespace NovelForgeEngine.API.Extensions;

/// <summary>
/// Endpoint pipeline registration helpers for <see cref="WebApplication"/>.
/// </summary>
internal static class WebApplicationExtensions
{
    /// <summary>
    /// Registers model availability middleware, OpenAPI (in Development),
    /// and all NovelForge Engine API endpoint groups.
    /// </summary>
    public static WebApplication MapNovelForgeEndpoints(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
        }

        app.UseMiddleware<ModelAvailabilityMiddleware>();

        app.MapSystemEndpoints();
        app.MapTranslateEndpoints();
        app.MapDictionaryEndpoints();

        return app;
    }
}
