namespace NovelForgeEngine.AI;

/// <summary>
/// <see cref="ITranslatorProvider"/> for Optimum-exported MarianMT ONNX models.
/// </summary>
internal sealed class MarianOptimumTranslatorProvider : ITranslatorProvider
{
    private static readonly string[] RequiredModelFiles =
    [
        "encoder_model.onnx",
        "decoder_model.onnx",
        "decoder_with_past_model.onnx",
        "config.json",
        "vocab.json",
        "source.spm",
        "target.spm",
    ];

    /// <inheritdoc />
    public string Architecture => ModelArchitectures.MarianOptimum;

    /// <inheritdoc />
    public bool HasRequiredFiles(string directory)
    {
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
            return false;

        foreach (var file in RequiredModelFiles)
        {
            if (!File.Exists(Path.Combine(directory, file)))
                return false;
        }

        return true;
    }

    /// <inheritdoc />
    public ITranslator Create(TranslationOptions options) => new OnnxMarianTranslator(options);
}
