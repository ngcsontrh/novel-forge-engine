namespace NovelForgeEngine.AI;

/// <summary>
/// Represents a single custom term or proper-noun mapping applied during translation.
/// </summary>
/// <param name="Source">The source-language term to match.</param>
/// <param name="Target">The target-language replacement text.</param>
/// <param name="Enabled">Whether this glossary entry is active.</param>
public sealed record GlossaryEntry(string Source, string Target, bool Enabled = true);
