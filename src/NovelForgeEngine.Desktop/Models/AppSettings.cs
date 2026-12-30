namespace NovelForgeEngine.Desktop.Models;

/// <summary>
/// Strongly typed snapshot of persisted desktop application settings.
/// </summary>
internal sealed record AppSettings(
    bool IsDarkTheme = false,
    int LanguageIndex = 0,
    double EditorFontSize = 14,
    double EditorLineHeightSlider = 17,
    bool IsNavCollapsed = false,
    int BatchSize = 5,
    bool ExportIncludeCover = true,
    bool ExportCompressCover = true,
    int SelectedMaxWidthIndex = 1,
    int SelectedJpegQualityIndex = 1,
    int SelectedZipCompressionIndex = 0,
    int SelectedSplitModeIndex = 0,
    int ExportSplitValue = 4,
    string? LastActiveBookId = null);
