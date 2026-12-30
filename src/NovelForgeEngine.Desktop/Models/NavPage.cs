namespace NovelForgeEngine.Desktop.Models;

/// <summary>
/// Top-level navigation destinations in the desktop shell.
/// </summary>
internal enum NavPage
{
    /// <summary>Import EPUB and library browser.</summary>
    Import,

    /// <summary>Unified book workspace (TOC, metadata, and side-by-side chapter editor).</summary>
    Workspace,

    /// <summary>AI translation engine controls, batch runner, and log console.</summary>
    Translation,

    /// <summary>EPUB 3 and ZIP export configuration and summary.</summary>
    Export,

    /// <summary>Local edition save history.</summary>
    History,

    /// <summary>Application theme and editor preferences.</summary>
    Settings,
}
