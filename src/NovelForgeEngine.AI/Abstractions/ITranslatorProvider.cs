namespace NovelForgeEngine.AI;

/// <summary>
/// Registers a model architecture backend capable of validating model files and instantiating an <see cref="ITranslator"/>.
/// </summary>
internal interface ITranslatorProvider
{
    /// <summary>
    /// Gets the canonical architecture identifier matched against <see cref="ModelDefinition.Architecture"/>.
    /// </summary>
    string Architecture { get; }

    /// <summary>
    /// Determines whether <paramref name="directory"/> contains all files required by this architecture.
    /// </summary>
    /// <param name="directory">Candidate model directory path on disk.</param>
    /// <returns><c>true</c> if all required files exist; otherwise, <c>false</c>.</returns>
    bool HasRequiredFiles(string directory);

    /// <summary>
    /// Creates and loads an <see cref="ITranslator"/> instance for the specified <paramref name="options"/>.
    /// </summary>
    /// <param name="options">Model directory and decoding configuration options.</param>
    /// <returns>A loaded <see cref="ITranslator"/> ready for inference.</returns>
    ITranslator Create(TranslationOptions options);
}
