using System.Text.Json;
using NovelForgeEngine.AI;
using NovelForgeEngine.API.Dtos;
using NovelForgeEngine.API.Services;

namespace NovelForgeEngine.API.Middleware;

/// <summary>
/// Validates on every translation request that the requested <c>(model, dtype)</c>
/// is registered and its required ONNX files currently exist on disk.
/// </summary>
internal sealed class ModelAvailabilityMiddleware(
    RequestDelegate next,
    ITranslatorManager manager,
    ModelSelectionOptions selectionOptions)
{
    /// <summary>
    /// Inspects <c>/api/translate*</c> requests and short-circuits with HTTP 422 or 503
    /// when the requested model/dtype is unknown or missing from the models directory.
    /// </summary>
    public async Task InvokeAsync(HttpContext context)
    {
        if (!context.Request.Path.StartsWithSegments("/api/translate", StringComparison.OrdinalIgnoreCase))
        {
            await next(context);
            return;
        }

        var (reqModel, reqDtype) = await ExtractModelAndDtypeAsync(context);
        var (model, dtype, key) = selectionOptions.Resolve(reqModel, reqDtype);

        if (!manager.HasModel(key))
        {
            await WriteErrorAsync(
                context,
                StatusCodes.Status422UnprocessableEntity,
                $"Unknown model or dtype: model='{model}', dtype='{dtype}'.");
            return;
        }

        if (!manager.IsModelAvailable(key))
        {
            await WriteErrorAsync(
                context,
                StatusCodes.Status503ServiceUnavailable,
                $"Model '{model}' (dtype: '{dtype}') is not available in the configured models folder.");
            return;
        }

        await next(context);
    }

    private static async Task<(string? Model, string? Dtype)> ExtractModelAndDtypeAsync(HttpContext context)
    {
        string? model = context.Request.Query.TryGetValue("model", out var qModel) && !string.IsNullOrWhiteSpace(qModel)
            ? qModel.ToString()
            : null;
        string? dtype = context.Request.Query.TryGetValue("dtype", out var qDtype) && !string.IsNullOrWhiteSpace(qDtype)
            ? qDtype.ToString()
            : null;

        if (context.Request.ContentType?.Contains("application/json", StringComparison.OrdinalIgnoreCase) == true &&
            context.Request.ContentLength is null or > 0)
        {
            context.Request.EnableBuffering();
            try
            {
                using var doc = await JsonDocument.ParseAsync(context.Request.Body, cancellationToken: context.RequestAborted);
                if (doc.RootElement.ValueKind == JsonValueKind.Object)
                {
                    foreach (var prop in doc.RootElement.EnumerateObject())
                    {
                        if (string.IsNullOrWhiteSpace(model) &&
                            prop.Name.Equals("model", StringComparison.OrdinalIgnoreCase) &&
                            prop.Value.ValueKind == JsonValueKind.String)
                        {
                            model = prop.Value.GetString();
                        }
                        else if (string.IsNullOrWhiteSpace(dtype) &&
                            prop.Name.Equals("dtype", StringComparison.OrdinalIgnoreCase) &&
                            prop.Value.ValueKind == JsonValueKind.String)
                        {
                            dtype = prop.Value.GetString();
                        }
                    }
                }
            }
            catch (JsonException)
            {
                // Let Minimal API model binding report malformed JSON bodies
            }
            finally
            {
                context.Request.Body.Position = 0;
            }
        }

        return (model, dtype);
    }

    private static async Task WriteErrorAsync(HttpContext context, int statusCode, string message)
    {
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json; charset=utf-8";
        await JsonSerializer.SerializeAsync(
            context.Response.Body,
            new ApiError(message),
            AppJsonSerializerContext.Default.ApiError,
            context.RequestAborted);
    }
}
