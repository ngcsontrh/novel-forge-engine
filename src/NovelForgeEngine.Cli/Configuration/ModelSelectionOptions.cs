namespace NovelForgeEngine.Cli.Configuration;

/// <summary>
/// Holds the configured default model and precision (<c>dtype</c>) selection,
/// and maps external <c>(model, dtype)</c> parameters to canonical internal keys.
/// </summary>
/// <param name="DefaultModel">Default model identifier (e.g. <c>hachimi60</c>).</param>
/// <param name="DefaultDtype">Default ONNX precision/quantization (e.g. <c>int8</c> or <c>fp32</c>).</param>
internal sealed record ModelSelectionOptions(string DefaultModel, string DefaultDtype)
{
    /// <summary>
    /// Resolves external <paramref name="model"/> and <paramref name="dtype"/> parameters
    /// to a canonical key (<c>&lt;model&gt;:&lt;dtype&gt;</c>).
    /// </summary>
    public (string Model, string Dtype, string Key) Resolve(string? model, string? dtype)
    {
        string rawModel = string.IsNullOrWhiteSpace(model) ? DefaultModel : model.Trim();
        string rawDtype = string.IsNullOrWhiteSpace(dtype) ? DefaultDtype : dtype.Trim();

        // Allow callers to pass composite keys like "hachimi60:fp32" directly in `model`.
        int sep = rawModel.IndexOf(':', StringComparison.Ordinal);
        if (sep > 0 && sep < rawModel.Length - 1)
        {
            string m = rawModel[..sep].Trim().ToLowerInvariant();
            string d = string.IsNullOrWhiteSpace(dtype)
                ? rawModel[(sep + 1)..].Trim().ToLowerInvariant()
                : rawDtype.ToLowerInvariant();
            return (m, d, $"{m}:{d}");
        }

        string normalizedModel = rawModel.ToLowerInvariant();
        string normalizedDtype = rawDtype.ToLowerInvariant();
        return (normalizedModel, normalizedDtype, $"{normalizedModel}:{normalizedDtype}");
    }

    /// <summary>
    /// Splits a canonical key (<c>&lt;model&gt;:&lt;dtype&gt;</c>) back into model and dtype parts.
    /// </summary>
    public static (string Model, string Dtype) ParseKey(string key)
    {
        int sep = key.IndexOf(':', StringComparison.Ordinal);
        return sep > 0 && sep < key.Length - 1
            ? (key[..sep], key[(sep + 1)..])
            : (key, string.Empty);
    }
}
