namespace NovelForgeEngine.Desktop.Models;

/// <summary>
/// Strongly typed snapshot of persisted desktop application settings.
/// </summary>
internal sealed record AppSettings(
    bool IsDarkTheme = false,
    string UiLanguage = "vi",
    double EditorFontSize = 14,
    double EditorLineHeightSlider = 17,
    bool IsNavCollapsed = false,
    int BatchSize = 5,
    bool ExportIncludeCover = true,
    bool ExportCompressCover = true,
    int ExportMaxWidth = 600,
    int ExportJpegQuality = 70,
    int ExportZipCompressionLevel = 9,
    string ExportSplitMode = "none",
    int ExportSplitValue = 4,
    string? LastActiveBookId = null,
    string? SelectedModelKey = null,
    string SourceLanguage = "zh",
    string TargetLanguage = "vi",
    bool EnableT2S = false);
