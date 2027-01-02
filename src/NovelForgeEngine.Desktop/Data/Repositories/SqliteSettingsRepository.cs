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
    private const string KeyUiLanguage = "ui.language";
    private const string KeyIsNavCollapsed = "ui.isNavCollapsed";
    private const string KeyEditorFontSize = "editor.fontSize";
    private const string KeyEditorLineHeightSlider = "editor.lineHeightSlider";
    private const string KeyBatchSize = "translation.batchSize";
    private const string KeySelectedModelKey = "translation.selectedModelKey";
    private const string KeySourceLanguage = "translation.sourceLanguage";
    private const string KeyTargetLanguage = "translation.targetLanguage";
    private const string KeyEnableT2S = "translation.enableT2S";
    private const string KeyExportIncludeCover = "export.includeCover";
    private const string KeyExportCompressCover = "export.compressCover";
    private const string KeyExportMaxWidth = "export.maxWidth";
    private const string KeyExportJpegQuality = "export.jpegQuality";
    private const string KeyExportZipCompressionLevel = "export.zipCompressionLevel";
    private const string KeyExportSplitMode = "export.splitMode";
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
                UiLanguage: ParseString(map, KeyUiLanguage, defaults.UiLanguage),
                EditorFontSize: ParseDouble(map, KeyEditorFontSize, defaults.EditorFontSize),
                EditorLineHeightSlider: ParseDouble(map, KeyEditorLineHeightSlider, defaults.EditorLineHeightSlider),
                IsNavCollapsed: ParseBool(map, KeyIsNavCollapsed, defaults.IsNavCollapsed),
                BatchSize: ParseInt(map, KeyBatchSize, defaults.BatchSize),
                ExportIncludeCover: ParseBool(map, KeyExportIncludeCover, defaults.ExportIncludeCover),
                ExportCompressCover: ParseBool(map, KeyExportCompressCover, defaults.ExportCompressCover),
                ExportMaxWidth: ParseInt(map, KeyExportMaxWidth, defaults.ExportMaxWidth),
                ExportJpegQuality: ParseInt(map, KeyExportJpegQuality, defaults.ExportJpegQuality),
                ExportZipCompressionLevel: ParseInt(map, KeyExportZipCompressionLevel, defaults.ExportZipCompressionLevel),
                ExportSplitMode: ParseString(map, KeyExportSplitMode, defaults.ExportSplitMode),
                ExportSplitValue: ParseInt(map, KeyExportSplitValue, defaults.ExportSplitValue),
                LastActiveBookId: map.TryGetValue(KeyLastActiveBookId, out string? lastId) && !string.IsNullOrWhiteSpace(lastId)
                    ? lastId
                    : null,
                SelectedModelKey: map.TryGetValue(KeySelectedModelKey, out string? modelKey) && !string.IsNullOrWhiteSpace(modelKey)
                    ? modelKey
                    : null,
                SourceLanguage: ParseString(map, KeySourceLanguage, defaults.SourceLanguage),
                TargetLanguage: ParseString(map, KeyTargetLanguage, defaults.TargetLanguage),
                EnableT2S: ParseBool(map, KeyEnableT2S, defaults.EnableT2S));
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
                (KeyUiLanguage, settings.UiLanguage),
                (KeyIsNavCollapsed, settings.IsNavCollapsed ? "true" : "false"),
                (KeyEditorFontSize, settings.EditorFontSize.ToString(CultureInfo.InvariantCulture)),
                (KeyEditorLineHeightSlider, settings.EditorLineHeightSlider.ToString(CultureInfo.InvariantCulture)),
                (KeyBatchSize, settings.BatchSize.ToString(CultureInfo.InvariantCulture)),
                (KeyExportIncludeCover, settings.ExportIncludeCover ? "true" : "false"),
                (KeyExportCompressCover, settings.ExportCompressCover ? "true" : "false"),
                (KeyExportMaxWidth, settings.ExportMaxWidth.ToString(CultureInfo.InvariantCulture)),
                (KeyExportJpegQuality, settings.ExportJpegQuality.ToString(CultureInfo.InvariantCulture)),
                (KeyExportZipCompressionLevel, settings.ExportZipCompressionLevel.ToString(CultureInfo.InvariantCulture)),
                (KeyExportSplitMode, settings.ExportSplitMode),
                (KeyExportSplitValue, settings.ExportSplitValue.ToString(CultureInfo.InvariantCulture)),
                (KeyLastActiveBookId, settings.LastActiveBookId ?? string.Empty),
                (KeySelectedModelKey, settings.SelectedModelKey ?? string.Empty),
                (KeySourceLanguage, settings.SourceLanguage),
                (KeyTargetLanguage, settings.TargetLanguage),
                (KeyEnableT2S, settings.EnableT2S ? "true" : "false"),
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

    private static string ParseString(Dictionary<string, string> map, string key, string fallback) =>
        map.TryGetValue(key, out string? raw) && !string.IsNullOrWhiteSpace(raw)
            ? raw
            : fallback;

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
