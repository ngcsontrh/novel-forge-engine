namespace NovelForgeEngine.AI;

/// <summary>
/// <see cref="ITranslatorProvider"/> for Hachimi2 incremental 2-graph ONNX models (INT8 CPU).
/// </summary>
internal sealed class Hachimi2TranslatorProvider : ITranslatorProvider
{
    private static readonly string[] RequiredModelFiles =
    [
        "encoder.onnx",
        "decoder.onnx",
        "config.json",
        "vocab.json",
        "source.spm",
        "target.spm",
    ];

    /// <inheritdoc />
    public string Architecture => ModelArchitectures.Hachimi2;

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
    public ITranslator Create(TranslationOptions options) => new OnnxHachimi2Translator(options);
}
