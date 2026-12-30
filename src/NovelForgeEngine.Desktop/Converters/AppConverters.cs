using Avalonia.Data.Converters;

namespace NovelForgeEngine.Desktop.Converters;

/// <summary>
/// AOT-friendly static value converters used across compiled AXAML bindings.
/// </summary>
internal static class AppConverters
{
    /// <summary>
    /// Converts <c>IsNavCollapsed</c> to the Fluent NavigationView width (52px collapsed, 236px expanded).
    /// </summary>
    public static readonly IValueConverter NavWidthConverter =
        new FuncValueConverter<bool, double>(collapsed => collapsed ? 52d : 236d);

    /// <summary>
    /// Converts <c>IsEinkPreview</c> to cover image opacity to simulate subtle E-Ink wash when toggled.
    /// </summary>
    public static readonly IValueConverter BoolToEinkOpacity =
        new FuncValueConverter<bool, double>(eink => eink ? 0.82d : 1.0d);
}
