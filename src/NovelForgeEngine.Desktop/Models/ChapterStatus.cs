namespace NovelForgeEngine.Desktop.Models;

/// <summary>
/// Translation and editing status of a novel chapter.
/// </summary>
internal enum ChapterStatus
{
    /// <summary>Chapter has not been translated yet.</summary>
    Untranslated,

    /// <summary>Chapter has been translated by AI.</summary>
    Translated,

    /// <summary>Chapter has been manually edited and saved.</summary>
    Edited,
}
