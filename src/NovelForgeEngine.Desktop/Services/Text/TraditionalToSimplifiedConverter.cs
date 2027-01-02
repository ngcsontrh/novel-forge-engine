using OpenccNetLib;

namespace NovelForgeEngine.Desktop.Services.Text;

/// <summary>
/// Thread-safe opt-in Traditional-to-Simplified Chinese converter backed by <see cref="Opencc"/>.
/// </summary>
internal static class TraditionalToSimplifiedConverter
{
    private static readonly Lock Sync = new();
    private static Opencc? _opencc;

    /// <summary>
    /// Converts Traditional Chinese text to Simplified Chinese using <see cref="Opencc"/>.
    /// </summary>
    public static string Convert(string text)
    {
        if (string.IsNullOrEmpty(text))
            return text;

        lock (Sync)
        {
            _opencc ??= new Opencc();
            return _opencc.T2S(text);
        }
    }
}
