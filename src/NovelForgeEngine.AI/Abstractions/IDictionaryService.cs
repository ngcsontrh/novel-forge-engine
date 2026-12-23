namespace NovelForgeEngine.AI;

/// <summary>
/// Loads external <c>source=target</c> proper-noun dictionary files and extracts entries
/// present in supplied chapter text.
/// </summary>
public interface IDictionaryService
{
    /// <summary>
    /// Returns the current availability, total entry count, and loaded file names from the dictionary directory.
    /// </summary>
    DictionaryStatus GetStatus();

    /// <summary>
    /// Extracts all dictionary entries occurring in <paramref name="text"/>, preserving order of first appearance
    /// and preferring the longest match when entries overlap.
    /// </summary>
    /// <param name="text">Chapter text to scan for matching dictionary keys.</param>
    /// <returns>Deduplicated list of matching <see cref="GlossaryEntry"/> items.</returns>
    IReadOnlyList<GlossaryEntry> ExtractMatches(string text);
}
