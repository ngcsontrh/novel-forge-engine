using Microsoft.Data.Sqlite;
using NovelForgeEngine.Desktop.Data;
using NovelForgeEngine.Desktop.Data.Repositories;
using NovelForgeEngine.Desktop.Models;

namespace NovelForgeEngine.Desktop.Tests;

public sealed class SqliteSettingsRepositoryTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _dbPath;

    public SqliteSettingsRepositoryTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"novelforge-settings-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        _dbPath = Path.Combine(_tempDir, "settings.db");
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    [Fact]
    public async Task LoadAsync_OnEmptyDb_ReturnsDefaults()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new SqliteNovelDbContextFactory(_dbPath);
        var repo = new SqliteSettingsRepository(factory);

        var loaded = await repo.LoadAsync(ct);

        Assert.Equal(new AppSettings(), loaded);
    }

    [Fact]
    public async Task SaveAndLoadAsync_RoundTripsAllAppSettings()
    {
        var ct = TestContext.Current.CancellationToken;
        var expected = new AppSettings(
            IsDarkTheme: true,
            UiLanguage: "en",
            EditorFontSize: 16,
            EditorLineHeightSlider: 19,
            IsNavCollapsed: true,
            BatchSize: 10,
            ExportIncludeCover: false,
            ExportCompressCover: false,
            ExportMaxWidth: 1000,
            ExportJpegQuality: 85,
            ExportZipCompressionLevel: 6,
            ExportSplitMode: "parts",
            ExportSplitValue: 6,
            LastActiveBookId: "b123",
            SelectedModelKey: "hachimi60:fp32",
            SourceLanguage: "en",
            TargetLanguage: "zh");

        using (var factory = new SqliteNovelDbContextFactory(_dbPath))
        {
            var repo = new SqliteSettingsRepository(factory);
            await repo.SaveAsync(expected, ct);
        }

        using (var reloadedFactory = new SqliteNovelDbContextFactory(_dbPath))
        {
            var reloadedRepo = new SqliteSettingsRepository(reloadedFactory);
            var actual = await reloadedRepo.LoadAsync(ct);
            Assert.Equal(expected, actual);
        }
    }

    [Fact]
    public async Task SetAndGetRawAsync_PersistsAndUpdatesArbitraryKeys()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new SqliteNovelDbContextFactory(_dbPath);
        var repo = new SqliteSettingsRepository(factory);

        Assert.Null(await repo.GetRawAsync("custom.key", ct));

        await repo.SetRawAsync("custom.key", "first", ct);
        Assert.Equal("first", await repo.GetRawAsync("custom.key", ct));

        await repo.SetRawAsync("custom.key", "second", ct);
        Assert.Equal("second", await repo.GetRawAsync("custom.key", ct));
    }

    [Fact]
    public async Task ExistingDatabaseWithoutAppSettingsTable_UpgradesAutomatically()
    {
        var ct = TestContext.Current.CancellationToken;

        // Simulate an older DB created before AppSettings existed.
        await using (var conn = new SqliteConnection($"Data Source={_dbPath}"))
        {
            await conn.OpenAsync(ct);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """CREATE TABLE "Books" ("Id" TEXT NOT NULL PRIMARY KEY, "Title" TEXT NOT NULL);""";
            await cmd.ExecuteNonQueryAsync(ct);
        }

        using var factory = new SqliteNovelDbContextFactory(_dbPath);
        var repo = new SqliteSettingsRepository(factory);

        await repo.SetRawAsync("ui.isDarkTheme", "true", ct);
        var loaded = await repo.LoadAsync(ct);
        Assert.True(loaded.IsDarkTheme);
    }
}
