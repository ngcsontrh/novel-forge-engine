namespace NovelForgeEngine.AI;

/// <summary>
/// Represents the runtime availability and loaded metadata of the external dictionary directory.
/// </summary>
/// <param name="Available"><c>true</c> if a dictionary directory was found on disk.</param>
/// <param name="EntryCount">Total number of unique <c>source=target</c> entries currently loaded.</param>
/// <param name="Files">Ordered list of <c>names*.txt</c> dictionary file names currently loaded.</param>
public sealed record DictionaryStatus(
    bool Available,
    int EntryCount,
    IReadOnlyList<string> Files);
