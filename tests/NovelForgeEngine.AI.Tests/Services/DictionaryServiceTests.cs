using System.Text;

namespace NovelForgeEngine.AI.Tests.Services;

public sealed class DictionaryServiceTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(
        Path.GetTempPath(),
        $"novelforge-dict-tests-{Guid.NewGuid():N}");

    [Fact]
    public void GetStatus_ReturnsUnavailableWhenDirectoryMissing()
    {
        var service = new DictionaryService([Path.Combine(_tempDir, "does-not-exist")]);

        var status = service.GetStatus();

        Assert.False(status.Available);
        Assert.Equal(0, status.EntryCount);
        Assert.Empty(status.Files);
        Assert.Empty(service.ExtractMatches("杨继勇"));
    }

    [Fact]
    public void ExtractMatches_LoadsNamesTxtFilesOnly_AndReloadsOnChange()
    {
        Directory.CreateDirectory(_tempDir);
        string namesFile = Path.Combine(_tempDir, "names.txt");
        File.WriteAllText(namesFile, "杨继勇=Dương Kế Dũng\n花如玉=Hoa Như Ngọc\n", Encoding.UTF8);

        // Non-names dictionary file should be ignored
        string otherFile = Path.Combine(_tempDir, "other.txt");
        File.WriteAllText(otherFile, "沈守行=Thẩm Thủ Hành\n", Encoding.UTF8);

        var service = new DictionaryService([_tempDir]);

        var initialStatus = service.GetStatus();
        Assert.True(initialStatus.Available);
        Assert.Equal(2, initialStatus.EntryCount);
        Assert.Equal(["names.txt"], initialStatus.Files);

        var initialMatches = service.ExtractMatches("杨继勇与陆铭和沈守行同行。");
        Assert.Equal([new GlossaryEntry("杨继勇", "Dương Kế Dũng")], initialMatches);

        // Add a second names* file and verify automatic reload
        string extraFile = Path.Combine(_tempDir, "names_extra.txt");
        File.WriteAllText(extraFile, "陆铭=Lục Minh\n", Encoding.UTF8);

        var updatedStatus = service.GetStatus();
        Assert.True(updatedStatus.Available);
        Assert.Equal(3, updatedStatus.EntryCount);
        Assert.Equal(["names.txt", "names_extra.txt"], updatedStatus.Files);

        var updatedMatches = service.ExtractMatches("杨继勇与陆铭和沈守行同行。");
        Assert.Equal(
        [
            new GlossaryEntry("杨继勇", "Dương Kế Dũng"),
            new GlossaryEntry("陆铭", "Lục Minh"),
        ], updatedMatches);
    }

    [Fact]
    public void ExtractMatches_DoesNotImplicitlyConvertTraditionalOrSimplifiedChinese()
    {
        Directory.CreateDirectory(_tempDir);
        string namesFile = Path.Combine(_tempDir, "names.txt");
        File.WriteAllText(namesFile, "杨继勇=Dương Kế Dũng\n陆铭=Lục Minh\n结束=kết thúc\n", Encoding.UTF8);

        var service = new DictionaryService([_tempDir]);

        Assert.Empty(service.ExtractMatches("楊繼勇看向陸銘。"));
        Assert.Equal(
        [
            new GlossaryEntry("杨继勇", "Dương Kế Dũng"),
            new GlossaryEntry("结束", "kết thúc"),
        ], service.ExtractMatches("杨继勇宣布战斗结束。"));
    }

    [Fact]
    public void ExtractMatches_LoadsUppercaseNamesFilesCaseInsensitively()
    {
        Directory.CreateDirectory(_tempDir);
        string namesFile = Path.Combine(_tempDir, "Names_Fin.txt");
        File.WriteAllText(namesFile, "林尘=Lâm Trần\n", Encoding.UTF8);

        var service = new DictionaryService([_tempDir]);

        var status = service.GetStatus();
        Assert.True(status.Available);
        Assert.Equal(1, status.EntryCount);
        Assert.Equal(["Names_Fin.txt"], status.Files);
        Assert.Equal([new GlossaryEntry("林尘", "Lâm Trần")], service.ExtractMatches("林尘拔剑。"));
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }
}
