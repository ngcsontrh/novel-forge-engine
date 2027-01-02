using NovelForgeEngine.Desktop.Models;
using NovelForgeEngine.Desktop.Services.Text;

namespace NovelForgeEngine.Desktop.Tests;

public sealed class TraditionalToSimplifiedConverterTests
{
    [Fact]
    public void AppSettings_EnableT2S_DefaultsToFalse()
    {
        var settings = new AppSettings();
        Assert.False(settings.EnableT2S);
    }

    [Fact]
    public void Convert_ConvertsTraditionalToSimplified()
    {
        Assert.Equal("问道宗闭关", TraditionalToSimplifiedConverter.Convert("問道宗閉關"));
        Assert.Equal("战斗", TraditionalToSimplifiedConverter.Convert("戰鬥"));
    }

    [Fact]
    public void Convert_EmptyOrNull_ReturnsUnchanged()
    {
        Assert.Equal(string.Empty, TraditionalToSimplifiedConverter.Convert(string.Empty));
    }
}
