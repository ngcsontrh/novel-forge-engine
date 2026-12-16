using NovelForgeEngine.API.Endpoints;

namespace NovelForgeEngine.API.Extensions;

/// <summary>
/// Endpoint pipeline registration helpers for <see cref="WebApplication"/>.
/// </summary>
internal static class WebApplicationExtensions
{
    /// <summary>
    /// Maps OpenAPI (in Development) and all NovelForge Engine API endpoint groups.
    /// </summary>
    public static WebApplication MapNovelForgeEndpoints(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
        }

        app.MapSystemEndpoints();
        app.MapTranslateEndpoints();

        return app;
    }
}
