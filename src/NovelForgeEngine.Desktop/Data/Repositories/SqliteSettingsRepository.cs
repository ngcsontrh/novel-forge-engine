using System.Globalization;
using Microsoft.EntityFrameworkCore;
using NovelForgeEngine.Desktop.Entities;
using NovelForgeEngine.Desktop.Models;

namespace NovelForgeEngine.Desktop.Data.Repositories;

/// <summary>
/// EF Core SQLite implementation of <see cref="ISettingsRepository"/>.
/// </summary>
internal sealed class SqliteSettingsRepository(INovelDbContextFactory contextFactory) : ISettingsRepository
{
    private const string KeyIsDarkTheme = "ui.isDarkTheme";
    private const string KeyLanguageIndex = "ui.languageIndex";
    private const string KeyIsNavCollapsed = "ui.isNavCollapsed";
    private const string KeyEditorFontSize = "editor.fontSize";
    private const string KeyEditorLineHeightSlider = "editor.lineHeightSlider";
    private const string KeyBatchSize = "translation.batchSize";
    private const string KeyExportIncludeCover = "export.includeCover";
    private const string KeyExportCompressCover = "export.compressCover";
    private const string KeySelectedMaxWidthIndex = "export.maxWidthIndex";
    private const string KeySelectedJpegQualityIndex = "export.jpegQualityIndex";
    private const string KeySelectedZipCompressionIndex = "export.zipCompressionIndex";
    private const string KeySelectedSplitModeIndex = "export.splitModeIndex";
    private const string KeyExportSplitValue = "export.splitValue";
    private const string KeyLastActiveBookId = "workspace.lastActiveBookId";

    /// <inheritdoc />
    public Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default) =>
        Task.Run(async () =>
        {
            await using var db = await contextFactory.CreateContextAsync(cancellationToken).ConfigureAwait(false);
            var map = await db.AppSettings
                .AsNoTracking()
                .ToDictionaryAsync(s => s.Key, s => s.Value, StringComparer.Ordinal, cancellationToken)
                .ConfigureAwait(false);

            var defaults = new AppSettings();
            return new AppSettings(
                IsDarkTheme: ParseBool(map, KeyIsDarkTheme, defaults.IsDarkTheme),
                LanguageIndex: ParseInt(map, KeyLanguageIndex, defaults.LanguageIndex),
                EditorFontSize: ParseDouble(map, KeyEditorFontSize, defaults.EditorFontSize),
                EditorLineHeightSlider: ParseDouble(map, KeyEditorLineHeightSlider, defaults.EditorLineHeightSlider),
                IsNavCollapsed: ParseBool(map, KeyIsNavCollapsed, defaults.IsNavCollapsed),
                BatchSize: ParseInt(map, KeyBatchSize, defaults.BatchSize),
                ExportIncludeCover: ParseBool(map, KeyExportIncludeCover, defaults.ExportIncludeCover),
                ExportCompressCover: ParseBool(map, KeyExportCompressCover, defaults.ExportCompressCover),
                SelectedMaxWidthIndex: ParseInt(map, KeySelectedMaxWidthIndex, defaults.SelectedMaxWidthIndex),
                SelectedJpegQualityIndex: ParseInt(map, KeySelectedJpegQualityIndex, defaults.SelectedJpegQualityIndex),
                SelectedZipCompressionIndex: ParseInt(map, KeySelectedZipCompressionIndex, defaults.SelectedZipCompressionIndex),
                SelectedSplitModeIndex: ParseInt(map, KeySelectedSplitModeIndex, defaults.SelectedSplitModeIndex),
                ExportSplitValue: ParseInt(map, KeyExportSplitValue, defaults.ExportSplitValue),
                LastActiveBookId: map.TryGetValue(KeyLastActiveBookId, out string? lastId) && !string.IsNullOrWhiteSpace(lastId)
                    ? lastId
                    : null);
        }, cancellationToken);

    /// <inheritdoc />
    public Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);

        return Task.Run(async () =>
        {
            await using var db = await contextFactory.CreateContextAsync(cancellationToken).ConfigureAwait(false);
            await using var tx = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var pairs = new (string Key, string Value)[]
            {
                (KeyIsDarkTheme, settings.IsDarkTheme ? "true" : "false"),
                (KeyLanguageIndex, settings.LanguageIndex.ToString(CultureInfo.InvariantCulture)),
                (KeyIsNavCollapsed, settings.IsNavCollapsed ? "true" : "false"),
                (KeyEditorFontSize, settings.EditorFontSize.ToString(CultureInfo.InvariantCulture)),
                (KeyEditorLineHeightSlider, settings.EditorLineHeightSlider.ToString(CultureInfo.InvariantCulture)),
                (KeyBatchSize, settings.BatchSize.ToString(CultureInfo.InvariantCulture)),
                (KeyExportIncludeCover, settings.ExportIncludeCover ? "true" : "false"),
                (KeyExportCompressCover, settings.ExportCompressCover ? "true" : "false"),
                (KeySelectedMaxWidthIndex, settings.SelectedMaxWidthIndex.ToString(CultureInfo.InvariantCulture)),
                (KeySelectedJpegQualityIndex, settings.SelectedJpegQualityIndex.ToString(CultureInfo.InvariantCulture)),
                (KeySelectedZipCompressionIndex, settings.SelectedZipCompressionIndex.ToString(CultureInfo.InvariantCulture)),
                (KeySelectedSplitModeIndex, settings.SelectedSplitModeIndex.ToString(CultureInfo.InvariantCulture)),
                (KeyExportSplitValue, settings.ExportSplitValue.ToString(CultureInfo.InvariantCulture)),
                (KeyLastActiveBookId, settings.LastActiveBookId ?? string.Empty),
            };

            var existing = await db.AppSettings
                .ToDictionaryAsync(s => s.Key, StringComparer.Ordinal, cancellationToken)
                .ConfigureAwait(false);

            foreach (var (key, value) in pairs)
            {
                if (existing.TryGetValue(key, out var entity))
                {
                    entity.Value = value;
                    entity.UpdatedTimestamp = now;
                }
                else
                {
                    db.AppSettings.Add(new AppSettingEntity
                    {
                        Key = key,
                        Value = value,
                        UpdatedTimestamp = now,
                    });
                }
            }

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
        }, cancellationToken);
    }

    /// <inheritdoc />
    public Task<string?> GetRawAsync(string key, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        return Task.Run(async () =>
        {
            await using var db = await contextFactory.CreateContextAsync(cancellationToken).ConfigureAwait(false);
            var entity = await db.AppSettings
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Key == key, cancellationToken)
                .ConfigureAwait(false);
            return entity?.Value;
        }, cancellationToken);
    }

    /// <inheritdoc />
    public Task SetRawAsync(string key, string value, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(value);

        return Task.Run(async () =>
        {
            await using var db = await contextFactory.CreateContextAsync(cancellationToken).ConfigureAwait(false);
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var entity = await db.AppSettings
                .FirstOrDefaultAsync(s => s.Key == key, cancellationToken)
                .ConfigureAwait(false);

            if (entity is null)
            {
                db.AppSettings.Add(new AppSettingEntity
                {
                    Key = key,
                    Value = value,
                    UpdatedTimestamp = now,
                });
            }
            else
            {
                entity.Value = value;
                entity.UpdatedTimestamp = now;
            }

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }, cancellationToken);
    }

    private static bool ParseBool(Dictionary<string, string> map, string key, bool fallback) =>
        map.TryGetValue(key, out string? raw) && bool.TryParse(raw, out bool value)
            ? value
            : fallback;

    private static int ParseInt(Dictionary<string, string> map, string key, int fallback) =>
        map.TryGetValue(key, out string? raw)
        && int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
            ? value
            : fallback;

    private static double ParseDouble(Dictionary<string, string> map, string key, double fallback) =>
        map.TryGetValue(key, out string? raw)
        && double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
            ? value
            : fallback;
}
