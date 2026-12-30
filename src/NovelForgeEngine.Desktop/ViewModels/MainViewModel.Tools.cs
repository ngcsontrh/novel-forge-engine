using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NovelForgeEngine.Desktop.Data;
using NovelForgeEngine.Desktop.Models;
using NovelForgeEngine.Desktop.Services.Export;
using NovelForgeEngine.Desktop.Services.Sidecar;

namespace NovelForgeEngine.Desktop.ViewModels;

internal sealed partial class MainViewModel
{
    private CancellationTokenSource? _downloadModelCts;

    // ===== AI TRANSLATION VIEW =====

    /// <summary>Gets or sets a value indicating whether the local engine indicator is online.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusBarEngineText))]
    public partial bool IsEngineOnline { get; set; }

    /// <summary>Gets or sets the engine badge text in the AI translation header.</summary>
    [ObservableProperty]
    public partial string EngineStatusText { get; set; } = "Chưa kiểm tra";

    /// <summary>Gets the bottom status bar engine text.</summary>
    public string StatusBarEngineText => IsEngineOnline ? Loc.StatusBarEngineOnline : Loc.StatusBarEngineOffline;

    /// <summary>Gets or sets the source language dropdown index.</summary>
    [ObservableProperty]
    public partial int SelectedSrcLangIndex { get; set; }

    /// <summary>Gets or sets the target language dropdown index.</summary>
    [ObservableProperty]
    public partial int SelectedTgtLangIndex { get; set; }

    /// <summary>Gets or sets the selected AI model index.</summary>
    [ObservableProperty]
    public partial int SelectedAiModelIndex { get; set; }

    /// <summary>Gets the list of AI model display names reported by the sidecar.</summary>
    public ObservableCollection<string> AvailableAiModels { get; } = [];

    /// <summary>Gets the catalog of supported downloadable model variants and their installation status.</summary>
    public ObservableCollection<ModelVariantItem> ModelCatalog { get; } =
    [
        new("hachimi60", "int8", "HachimiMT-60 (zh→vi)", "INT8", "Nhẹ, nhanh"),
        new("hachimi60", "fp32", "HachimiMT-60 (zh→vi)", "FP32", "Chất lượng cao"),
        new("hachimi40", "int8", "HachimiMT-40 (zh→vi)", "INT8", "Siêu nhẹ"),
        new("hachimi40", "fp32", "HachimiMT-40 (zh→vi)", "FP32", "Cân bằng"),
    ];

    /// <summary>Gets or sets the model preset index to download (<c>0</c>=hachimi60, <c>1</c>=hachimi40).</summary>
    [ObservableProperty]
    public partial int SelectedDownloadModelIndex { get; set; }

    /// <summary>Gets or sets the precision index to download (<c>0</c>=int8, <c>1</c>=fp32).</summary>
    [ObservableProperty]
    public partial int SelectedDownloadDtypeIndex { get; set; }

    /// <summary>Gets or sets a value indicating whether a model download is currently running.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanDownloadModel))]
    [NotifyPropertyChangedFor(nameof(ShowModelDownloadProgress))]
    [NotifyCanExecuteChangedFor(nameof(DownloadModelCommand))]
    public partial bool IsDownloadingModel { get; set; }

    /// <summary>Gets a value indicating whether a new model download can start.</summary>
    public bool CanDownloadModel => !IsDownloadingModel;

    /// <summary>Gets or sets the overall model download progress percentage (0–100).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ModelDownloadPercentText))]
    public partial double ModelDownloadPercent { get; set; }

    /// <summary>Gets the formatted model download percentage text.</summary>
    public string ModelDownloadPercentText => $"{(int)Math.Round(ModelDownloadPercent)}%";

    /// <summary>Gets or sets the current model download status message.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowModelDownloadProgress))]
    public partial string ModelDownloadStatusText { get; set; } = string.Empty;

    /// <summary>Gets a value indicating whether the model download progress panel is visible.</summary>
    public bool ShowModelDownloadProgress =>
        IsDownloadingModel || !string.IsNullOrWhiteSpace(ModelDownloadStatusText);

    /// <summary>Gets or sets the batch size slider value (1–20).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BatchSizeText))]
    public partial int BatchSize { get; set; } = 5;

    /// <summary>Gets the formatted batch size badge label.</summary>
    public string BatchSizeText => Loc.FormatBatchSize(BatchSize);

    /// <summary>Gets or sets the batch translation progress percentage (0–100).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BatchProgressPercentText))]
    public partial double BatchProgressPercent { get; set; }

    /// <summary>Gets the formatted batch progress percentage label.</summary>
    public string BatchProgressPercentText => $"{(int)Math.Round(BatchProgressPercent)}%";

    /// <summary>Gets or sets the batch progress description label.</summary>
    [ObservableProperty]
    public partial string BatchProgressLabel { get; set; } = "Sẵn sàng khởi chạy";

    /// <summary>Gets or sets a value indicating whether batch translation is running.</summary>
    [ObservableProperty]
    public partial bool IsBatchRunning { get; set; }

    /// <summary>Gets the log entries shown in the AI translation console.</summary>
    public ObservableCollection<TranslationLogEntry> TranslationLogs { get; } = [];

    // ===== EXPORT OPTIONS =====

    /// <summary>Gets or sets a value indicating whether to embed the cover image in exported EPUBs.</summary>
    [ObservableProperty]
    public partial bool ExportIncludeCover { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether to compress the cover image to JPEG.</summary>
    [ObservableProperty]
    public partial bool ExportCompressCover { get; set; } = true;

    /// <summary>Gets or sets the max cover width dropdown index (0=400, 1=600, 2=800, 3=1000).</summary>
    [ObservableProperty]
    public partial int SelectedMaxWidthIndex { get; set; } = 1;

    /// <summary>Gets or sets the JPEG quality dropdown index (0=55, 1=70, 2=85).</summary>
    [ObservableProperty]
    public partial int SelectedJpegQualityIndex { get; set; } = 1;

    /// <summary>Gets or sets the ZIP compression dropdown index (0=9, 1=6, 2=1).</summary>
    [ObservableProperty]
    public partial int SelectedZipCompressionIndex { get; set; }

    /// <summary>Gets or sets the split mode dropdown index (0=none, 1=chapters, 2=parts).</summary>
    [ObservableProperty]
    public partial int SelectedSplitModeIndex { get; set; }

    /// <summary>Gets or sets the split numeric parameter.</summary>
    [ObservableProperty]
    public partial int ExportSplitValue { get; set; } = 4;

    /// <summary>Gets or sets a value indicating whether the split numeric input is enabled.</summary>
    [ObservableProperty]
    public partial bool IsSplitValueEnabled { get; set; }

    /// <summary>Gets or sets the label for the split numeric input.</summary>
    [ObservableProperty]
    public partial string SplitValueLabel { get; set; } = "Số chương mỗi phần";

    /// <summary>Gets or sets the human-readable split export preview sentence.</summary>
    [ObservableProperty]
    public partial string SplitPreviewText { get; set; } = string.Empty;

    /// <summary>Gets or sets the export cover summary value.</summary>
    [ObservableProperty]
    public partial string ExportCoverSummary { get; set; } = "JPEG 600px (70%)";

    /// <summary>Gets or sets the export ZIP compression summary value.</summary>
    [ObservableProperty]
    public partial string ExportZipSummary { get; set; } = "Mức 9";

    /// <summary>Gets or sets the export chapter count summary value.</summary>
    [ObservableProperty]
    public partial string ExportCountSummary { get; set; } = "8 chương";

    /// <summary>Gets or sets the export translated ratio summary value.</summary>
    [ObservableProperty]
    public partial string ExportTranslatedSummary { get; set; } = "5/8";

    /// <summary>Gets or sets a value indicating whether an EPUB or ZIP export is currently running.</summary>
    [ObservableProperty]
    public partial bool IsExporting { get; set; }

    // ===== HISTORY =====

    /// <summary>Gets the saved edition history rows.</summary>
    public ObservableCollection<HistoryEntry> HistoryEntries { get; } = [];

    // ===== SETTINGS =====

    /// <summary>Gets or sets the editor font size (12–20px).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EditorFontSizeDisplay))]
    public partial double EditorFontSize { get; set; } = 14;

    /// <summary>Gets the formatted editor font size label.</summary>
    public string EditorFontSizeDisplay => $"{(int)Math.Round(EditorFontSize)}px";

    /// <summary>Gets or sets the editor line height slider value (14–22 representing 1.4–2.2).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EditorLineHeightDisplay))]
    [NotifyPropertyChangedFor(nameof(EditorLineHeightPixels))]
    public partial double EditorLineHeightSlider { get; set; } = 17;

    /// <summary>Gets the formatted editor line height multiplier.</summary>
    public string EditorLineHeightDisplay => (EditorLineHeightSlider / 10.0).ToString("0.0", CultureInfo.InvariantCulture);

    /// <summary>Gets the computed editor line height in pixels.</summary>
    public double EditorLineHeightPixels => EditorFontSize * (EditorLineHeightSlider / 10.0);

    // ===== HOOKS =====

    partial void OnEditorFontSizeChanged(double value)
    {
        OnPropertyChanged(nameof(EditorLineHeightPixels));
        ScheduleSettingsAutoSave();
    }

    partial void OnEditorLineHeightSliderChanged(double value) => ScheduleSettingsAutoSave();

    partial void OnBatchSizeChanged(int value) => ScheduleSettingsAutoSave();

    partial void OnExportIncludeCoverChanged(bool value)
    {
        UpdateExportSummary();
        ScheduleSettingsAutoSave();
    }

    partial void OnExportCompressCoverChanged(bool value)
    {
        UpdateExportSummary();
        ScheduleSettingsAutoSave();
    }

    partial void OnSelectedMaxWidthIndexChanged(int value)
    {
        UpdateExportSummary();
        ScheduleSettingsAutoSave();
    }

    partial void OnSelectedJpegQualityIndexChanged(int value)
    {
        UpdateExportSummary();
        ScheduleSettingsAutoSave();
    }

    partial void OnSelectedZipCompressionIndexChanged(int value)
    {
        UpdateExportSummary();
        ScheduleSettingsAutoSave();
    }

    partial void OnSelectedSplitModeIndexChanged(int value)
    {
        UpdateExportSummary();
        ScheduleSettingsAutoSave();
    }

    partial void OnExportSplitValueChanged(int value)
    {
        UpdateExportSummary();
        ScheduleSettingsAutoSave();
    }

    partial void OnIsBatchRunningChanged(bool value) => OnPropertyChanged(nameof(CanRunBatchUntranslated));

    // ===== AI TRANSLATION COMMANDS =====

    [RelayCommand]
    private void ClearLogs() => TranslationLogs.Clear();

    [RelayCommand]
    private async Task CheckEngineUiAsync()
    {
        if (_sidecarClient is null)
        {
            IsEngineOnline = false;
            EngineStatusText = Loc.EngineDisconnected;
            AppendLog("Chưa kết nối Novel Forge Engine sidecar.", "warn");
            ShowToast("Chưa kết nối Novel Forge Engine.");
            return;
        }

        IsEngineOnline = false;
        EngineStatusText = Loc.EngineChecking;
        try
        {
            var health = await _sidecarClient.GetHealthAsync(CancellationToken.None);
            DetailText = _sidecarClient.ExecutablePath ?? string.Empty;
            UpdateModelsList(health.Models);

            if (health.Ok)
            {
                IsEngineOnline = true;
                EngineStatusText = Loc.EngineReady;
                StatusText = $"Healthy · default={health.DefaultModel} ({health.DefaultDtype}) · loaded={health.InferenceLoadedModels.Count}";
                AppendLog($"Kiểm tra Novel Forge Engine: OK ({health.Models.Count} model).", "ok");
                ShowToast("Novel Forge Engine (stdin) sẵn sàng.");
            }
            else
            {
                IsEngineOnline = false;
                EngineStatusText = Loc.EngineUnhealthy;
                StatusText = "Sidecar reported unhealthy";
                AppendLog("Novel Forge Engine phản hồi không khỏe mạnh.", "warn");
                ShowToast("Novel Forge Engine không sẵn sàng.");
            }
        }
        catch (Exception ex) when (ex is SidecarException or OperationCanceledException)
        {
            IsEngineOnline = false;
            EngineStatusText = Loc.EngineError;
            StatusText = ex is OperationCanceledException
                ? "Health check cancelled."
                : $"Error: {ex.Message}";
            DetailText = _sidecarClient.ExecutablePath ?? string.Empty;
            AppendLog($"Lỗi kết nối Novel Forge Engine: {ex.Message}", "warn");
            ShowToast($"Không thể kết nối Engine: {ex.Message}");
        }
    }

    [RelayCommand]
    private Task RunBatchUntranslatedAsync() => RunBatchAsync(onlyUntranslated: true);

    [RelayCommand]
    private Task RunBatchSelectedAsync() => RunBatchAsync(onlyUntranslated: false);

    private async Task RunBatchAsync(bool onlyUntranslated)
    {
        if (ActiveBook is null || IsBatchRunning)
            return;

        var targets = ActiveBook.Chapters
            .Where(c => onlyUntranslated ? c.Status == ChapterStatus.Untranslated : c.IsSelected)
            .ToList();

        if (targets.Count == 0)
        {
            ShowToast("Không có chương nào cần dịch.");
            return;
        }

        if (_sidecarClient is null)
        {
            ShowToast("Chưa kết nối Novel Forge Engine để dịch hàng loạt.");
            return;
        }

        var glossary = ActiveBook.DictionaryEntries
            .Where(e => !string.IsNullOrWhiteSpace(e.Source))
            .Select(e => new GlossaryItemDto(e.Source, e.Target))
            .ToList();

        IsBatchRunning = true;
        BatchProgressPercent = 0;
        AppendLog($"Bắt đầu dịch hàng loạt {targets.Count} chương (batch size: {BatchSize})…", "info");
        try
        {
            int done = 0;
            foreach (var ch in targets)
            {
                var result = await _sidecarClient.TranslateAsync(
                    new TranslateParamsDto(
                        Text: ch.OrigContent,
                        Title: ch.OrigTitle,
                        Glossary: glossary.Count > 0 ? glossary : null));

                if (!string.IsNullOrWhiteSpace(result.Title))
                    ch.TransTitle = result.Title;

                ch.TransContent = result.Translation;
                ch.Status = ch.Status == ChapterStatus.Edited ? ChapterStatus.Edited : ChapterStatus.Translated;

                long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                ActiveBook.UpdatedTimestamp = now;
                if (_chapterRepository is not null)
                    await _chapterRepository.SaveAsync(ActiveBook.Id, ch, now);

                if (ch.Id == ActiveChapter?.Id)
                    LoadEditorChapter(ch);

                done++;
                BatchProgressPercent = Math.Round((double)done / targets.Count * 100);
                BatchProgressLabel = $"Đang dịch {done}/{targets.Count}: {ch.DisplayTitle}";
                AppendLog($"Đã dịch: {ch.DisplayTitle}", "normal");
            }

            BatchProgressLabel = $"Hoàn tất {targets.Count}/{targets.Count} chương";
            SetDirty(false, $"Đã dịch và lưu {targets.Count} chương.");
            RebuildChapterTree();
            UpdateStats();
            AppendLog($"Hoàn tất batch {targets.Count} chương.", "ok");
            ShowToast($"Đã dịch xong {targets.Count} chương.");
        }
        catch (Exception ex) when (ex is SidecarException or OperationCanceledException)
        {
            AppendLog($"Lỗi dịch hàng loạt: {ex.Message}", "warn");
            ShowToast($"Không thể dịch hàng loạt: {ex.Message}");
        }
        finally
        {
            IsBatchRunning = false;
        }
    }

    // ===== EXPORT OPERATIONS =====

    /// <summary>
    /// Builds the normalized <see cref="EpubExportOptions"/> matching the current UI controls.
    /// </summary>
    internal EpubExportOptions BuildCurrentEpubOptions()
    {
        int maxWidth = SelectedMaxWidthIndex switch
        {
            0 => 400,
            2 => 800,
            3 => 1000,
            _ => 600,
        };
        int quality = SelectedJpegQualityIndex switch
        {
            0 => 55,
            2 => 85,
            _ => 70,
        };
        var splitMode = SelectedSplitModeIndex switch
        {
            1 => EpubSplitMode.Chapters,
            2 => EpubSplitMode.Parts,
            _ => EpubSplitMode.None,
        };
        int splitValue = Math.Max(1, ExportSplitValue);
        string language = string.IsNullOrWhiteSpace(ActiveBook?.Language) ? "vi" : ActiveBook.Language;

        return new EpubExportOptions(
            Language: language,
            IncludeCover: ExportIncludeCover,
            CompressCover: ExportCompressCover,
            CoverMaxWidth: maxWidth,
            CoverQuality: quality,
            CompressionLevel: GetSelectedZipCompressionLevel(),
            SplitMode: splitMode,
            ChaptersPerPart: splitMode == EpubSplitMode.Chapters ? splitValue : 500,
            PartCount: splitMode == EpubSplitMode.Parts ? splitValue : 2).Normalize();
    }

    /// <summary>
    /// Gets the estimated number of EPUB parts that will be produced for the currently selected chapters.
    /// </summary>
    public int GetEstimatedEpubPartCount()
    {
        int selected = ActiveBook?.Chapters.Count(c => c.IsSelected) ?? 0;
        return EpubChapterSplitter.EstimatePartCount(selected, BuildCurrentEpubOptions());
    }

    /// <summary>
    /// Gets the suggested filename for a single-file EPUB export.
    /// </summary>
    public string GetSuggestedEpubFileName() =>
        EpubFilenameHelper.SafeEpubFilename(
            ActiveBook?.Title,
            string.IsNullOrWhiteSpace(ActiveBook?.SourceFile)
                ? null
                : Path.GetFileNameWithoutExtension(ActiveBook.SourceFile));

    /// <summary>
    /// Gets the suggested filename for a plain-text ZIP export.
    /// </summary>
    public string GetSuggestedZipFileName() =>
        EpubFilenameHelper.SafeZipFilename(
            ActiveBook?.Title,
            string.IsNullOrWhiteSpace(ActiveBook?.SourceFile)
                ? null
                : Path.GetFileNameWithoutExtension(ActiveBook.SourceFile));

    /// <summary>
    /// Exports the currently selected chapters as a single EPUB 3 file written to <paramref name="filePath"/>.
    /// </summary>
    /// <param name="filePath">Destination <c>.epub</c> file path.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task ExportEpubToFileAsync(string filePath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (ActiveBook is null || IsExporting)
            return;

        var chapters = BuildSelectedExportChapters(ActiveBook);
        if (chapters.Count == 0)
        {
            ShowToast("Vui lòng chọn ít nhất 1 chương để xuất.");
            return;
        }

        var metadata = BuildExportMetadata(ActiveBook);
        var options = BuildCurrentEpubOptions();

        IsExporting = true;
        StatusText = "Đang đóng gói EPUB 3…";
        try
        {
            var parts = await _ebookExportService.BuildEpubPartsAsync(
                metadata,
                chapters,
                options,
                progress: null,
                cancellationToken);

            if (parts.Count == 0)
            {
                ShowToast("Không có dữ liệu chương để xuất EPUB.");
                return;
            }

            if (parts.Count == 1)
            {
                await File.WriteAllBytesAsync(filePath, parts[0].Data, cancellationToken);
                string fileName = Path.GetFileName(filePath);
                StatusText = $"Đã xuất EPUB: {fileName} ({parts[0].ChapterCount} chương).";
                ShowToast($"Đã xuất \"{fileName}\" ({parts[0].ChapterCount} chương).");
            }
            else
            {
                string targetDir = Path.GetDirectoryName(filePath) ?? Directory.GetCurrentDirectory();
                Directory.CreateDirectory(targetDir);
                foreach (var part in parts)
                    await File.WriteAllBytesAsync(Path.Combine(targetDir, part.Filename), part.Data, cancellationToken);

                StatusText = $"Đã xuất {parts.Count} phần EPUB vào {targetDir}.";
                ShowToast($"Đã xuất {parts.Count} tệp EPUB ({chapters.Count} chương).");
            }
        }
        catch (OperationCanceledException)
        {
            StatusText = "Đã hủy xuất EPUB.";
            ShowToast("Đã hủy xuất EPUB.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            StatusText = $"Lỗi xuất EPUB: {ex.Message}";
            ShowToast($"Không thể xuất EPUB: {ex.Message}");
        }
        finally
        {
            IsExporting = false;
        }
    }

    /// <summary>
    /// Exports the currently selected chapters as one or more split EPUB 3 files inside <paramref name="folderPath"/>.
    /// </summary>
    /// <param name="folderPath">Destination directory path.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task ExportEpubPartsToFolderAsync(string folderPath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folderPath);
        if (ActiveBook is null || IsExporting)
            return;

        var chapters = BuildSelectedExportChapters(ActiveBook);
        if (chapters.Count == 0)
        {
            ShowToast("Vui lòng chọn ít nhất 1 chương để xuất.");
            return;
        }

        var metadata = BuildExportMetadata(ActiveBook);
        var options = BuildCurrentEpubOptions();

        IsExporting = true;
        StatusText = "Đang đóng gói các phần EPUB 3…";
        try
        {
            var progress = new InlineProgress<(int PartNumber, int TotalParts)>(p =>
            {
                string msg = $"Đang tạo EPUB phần {p.PartNumber}/{p.TotalParts}…";
                if (Dispatcher.UIThread.CheckAccess())
                    StatusText = msg;
                else
                    Dispatcher.UIThread.Post(() => StatusText = msg);
            });

            var parts = await _ebookExportService.BuildEpubPartsAsync(
                metadata,
                chapters,
                options,
                progress,
                cancellationToken);

            if (parts.Count == 0)
            {
                ShowToast("Không có dữ liệu chương để xuất EPUB.");
                return;
            }

            Directory.CreateDirectory(folderPath);
            foreach (var part in parts)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await File.WriteAllBytesAsync(Path.Combine(folderPath, part.Filename), part.Data, cancellationToken);
            }

            StatusText = $"Đã xuất {parts.Count} phần EPUB ({chapters.Count} chương).";
            ShowToast($"Đã xuất {parts.Count} tệp EPUB vào thư mục đã chọn.");
        }
        catch (OperationCanceledException)
        {
            StatusText = "Đã hủy xuất EPUB.";
            ShowToast("Đã hủy xuất EPUB.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            StatusText = $"Lỗi xuất EPUB: {ex.Message}";
            ShowToast($"Không thể xuất EPUB: {ex.Message}");
        }
        finally
        {
            IsExporting = false;
        }
    }

    /// <summary>
    /// Exports the currently selected chapters as numbered UTF-8 <c>.txt</c> files inside a ZIP archive.
    /// </summary>
    /// <param name="filePath">Destination <c>.zip</c> file path.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task ExportZipToFileAsync(string filePath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (ActiveBook is null || IsExporting)
            return;

        var chapters = BuildSelectedExportChapters(ActiveBook);
        if (chapters.Count == 0)
        {
            ShowToast("Vui lòng chọn ít nhất 1 chương để xuất.");
            return;
        }

        int compressionLevel = GetSelectedZipCompressionLevel();

        IsExporting = true;
        StatusText = "Đang đóng gói ZIP (.txt)…";
        try
        {
            byte[] zipBytes = await _ebookExportService.BuildTextArchiveAsync(
                chapters,
                compressionLevel,
                cancellationToken);

            await File.WriteAllBytesAsync(filePath, zipBytes, cancellationToken);
            string fileName = Path.GetFileName(filePath);
            StatusText = $"Đã xuất ZIP: {fileName} ({chapters.Count} chương).";
            ShowToast($"Đã xuất \"{fileName}\" ({chapters.Count} chương .txt).");
        }
        catch (OperationCanceledException)
        {
            StatusText = "Đã hủy xuất ZIP.";
            ShowToast("Đã hủy xuất ZIP.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            StatusText = $"Lỗi xuất ZIP: {ex.Message}";
            ShowToast($"Không thể xuất ZIP: {ex.Message}");
        }
        finally
        {
            IsExporting = false;
        }
    }

    private int GetSelectedZipCompressionLevel() => SelectedZipCompressionIndex switch
    {
        1 => 6,
        2 => 1,
        _ => 9,
    };

    private static ExportBookMetadata BuildExportMetadata(BookProject book) => new(
        Title: string.IsNullOrWhiteSpace(book.Title) ? "Chưa đặt tên" : book.Title,
        Author: book.Author,
        Tags: book.Tags,
        Description: book.Description,
        SourceUrl: book.SourceFile,
        CoverBytes: book.CoverBytes);

    private static List<ExportChapter> BuildSelectedExportChapters(BookProject book)
    {
        var volumeNames = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var vol in book.Volumes)
            volumeNames[vol.Id] = vol.Name;

        var list = new List<ExportChapter>();
        foreach (var chapter in book.Chapters)
        {
            if (!chapter.IsSelected)
                continue;

            string volumeTitle = volumeNames.GetValueOrDefault(chapter.VolumeId) ?? string.Empty;
            string title = string.IsNullOrWhiteSpace(chapter.TransTitle) ? chapter.OrigTitle : chapter.TransTitle;
            string content = string.IsNullOrWhiteSpace(chapter.TransContent) ? chapter.OrigContent : chapter.TransContent;
            list.Add(new ExportChapter(volumeTitle, title, content));
        }

        return list;
    }

    /// <summary>
    /// Recomputes export preview summary fields from current export settings and chapter selection.
    /// </summary>
    public void UpdateExportSummary()
    {
        int selected = ActiveBook?.Chapters.Count(c => c.IsSelected) ?? 0;
        int trans = ActiveBook?.Chapters.Count(c => c.IsSelected && c.Status != ChapterStatus.Untranslated) ?? 0;
        bool hasCover = ActiveBook?.HasCover == true && ExportIncludeCover;
        var options = BuildCurrentEpubOptions();

        ExportCountSummary = Loc.FormatExportCount(selected);
        ExportTranslatedSummary = $"{trans}/{selected}";
        ExportCoverSummary = !hasCover
            ? Loc.ExportCoverNone
            : ExportCompressCover
                ? $"JPEG {options.CoverMaxWidth}px ({options.CoverQuality}%)"
                : Loc.ExportCoverOriginal;
        ExportZipSummary = Loc.FormatExportZipLevel(options.CompressionLevel);

        IsSplitValueEnabled = options.SplitMode != EpubSplitMode.None;
        SplitValueLabel = options.SplitMode == EpubSplitMode.Parts ? Loc.SplitValueLabelParts : Loc.SplitValueLabelChapters;

        int parts = EpubChapterSplitter.EstimatePartCount(selected, options);
        if (options.SplitMode == EpubSplitMode.None || selected <= 1 || parts <= 1)
        {
            SplitPreviewText = Loc.FormatSplitSingle(selected);
        }
        else
        {
            int perPart = (int)Math.Ceiling((double)selected / parts);
            SplitPreviewText = Loc.FormatSplitMultiple(parts, perPart);
        }
    }

    // ===== HISTORY COMMANDS =====

    [RelayCommand]
    private async Task OpenHistoryAsync(HistoryEntry? entry)
    {
        if (entry is null)
            return;

        byte[]? snapshotData = _historyRepository is not null
            ? await _historyRepository.LoadSnapshotAsync(entry.Id)
            : null;
        if (snapshotData is not { Length: > 0 })
            _inMemoryHistorySnapshots.TryGetValue(entry.Id, out snapshotData);

        var snapshot = BookSnapshotCodec.Decode(snapshotData);
        if (snapshot is not null)
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            string targetId = string.IsNullOrWhiteSpace(snapshot.BookId) ? (entry.BookId ?? string.Empty) : snapshot.BookId;
            var existing = !string.IsNullOrWhiteSpace(targetId)
                ? Books.FirstOrDefault(b => string.Equals(b.Id, targetId, StringComparison.Ordinal))
                : null;

            BookProject targetBook;
            if (existing is not null)
            {
                ApplySnapshotToBook(existing, snapshot, now);
                targetBook = existing;
            }
            else
            {
                targetBook = CreateBookFromSnapshot(snapshot, now);
                Books.Insert(0, targetBook);
            }

            if (_bookRepository is not null)
                await _bookRepository.SaveAsync(targetBook);
            if (_dictionaryFileExporter is not null)
                await _dictionaryFileExporter.SyncBookDictionaryAsync(targetBook.Id, targetBook.Title, targetBook.DictionaryEntries);

            SwitchToBook(targetBook, notifyToast: false);
            RebuildLibraryFilter();
            EditorDirtyText = Loc.EditorSaved;
            SetDirty(false, Loc.FormatHistoryRestoredStatus(entry.Title));
            SelectedPage = NavPage.Workspace;
            ShowToast(Loc.FormatHistoryRestoredToast(entry.Title));
            return;
        }

        if (!string.IsNullOrWhiteSpace(entry.BookId))
        {
            var existingBook = Books.FirstOrDefault(b => string.Equals(b.Id, entry.BookId, StringComparison.Ordinal));
            if (existingBook is not null)
            {
                SwitchToBook(existingBook, notifyToast: false);
                SelectedPage = NavPage.Workspace;
                ShowToast(Loc.FormatHistoryLegacyOpened(existingBook.Title));
                return;
            }
        }

        ShowToast(Loc.ToastHistoryUnavailable);
    }

    [RelayCommand]
    private void RequestOverwriteHistory(HistoryEntry? entry)
    {
        if (entry is null || ActiveBook is null)
            return;

        OpenConfirmDialog(
            Loc.DialogOverwriteHistoryTitle,
            Loc.DialogOverwriteHistoryMessage,
            Loc.HistoryOverwrite,
            () => _ = OverwriteHistoryAsync(entry));
    }

    [RelayCommand]
    private void RequestDeleteHistory(HistoryEntry? entry)
    {
        if (entry is null)
            return;

        OpenConfirmDialog(
            Loc.DialogDeleteHistoryTitle,
            Loc.DialogDeleteHistoryMessage,
            Loc.Delete,
            () => _ = DeleteHistoryAsync(entry),
            isDanger: true);
    }

    private async Task OverwriteHistoryAsync(HistoryEntry entry)
    {
        if (ActiveBook is null)
            return;

        await CommitActiveChapterIfModifiedAsync();
        await FlushPendingDictionaryAutoSaveAsync();

        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        int selected = ActiveBook.Chapters.Count(c => c.IsSelected);
        string ext = Path.GetExtension(ActiveBook.SourceFile).TrimStart('.').ToUpperInvariant();
        string source = string.IsNullOrWhiteSpace(ext) ? "EPUB" : ext;
        string title = $"{ActiveBook.Title} — {DateTime.Now.ToString("dd/MM HH:mm", CultureInfo.InvariantCulture)}";
        byte[] snapshotData = CreateBookSnapshotBytes(ActiveBook);

        if (_historyRepository is not null)
            await _historyRepository.UpdateAsync(entry.Id, title, selected, now, ActiveBook.Id, snapshotData);

        _inMemoryHistorySnapshots[entry.Id] = snapshotData;

        int index = HistoryEntries.IndexOf(entry);
        if (index >= 0)
        {
            HistoryEntries[index] = entry with
            {
                Title = title,
                Source = source,
                Chapters = selected,
                Date = SqliteNovelDbContextFactory.FormatTimestamp(now),
                BookId = ActiveBook.Id,
            };
        }

        ShowToast(Loc.ToastHistoryOverwritten);
    }

    private async Task DeleteHistoryAsync(HistoryEntry entry)
    {
        if (_historyRepository is not null)
            await _historyRepository.DeleteAsync(entry.Id);

        _inMemoryHistorySnapshots.Remove(entry.Id);
        HistoryEntries.Remove(entry);
        ShowToast(Loc.ToastHistoryDeleted);
    }

    private static byte[] CreateBookSnapshotBytes(BookProject book)
    {
        var dto = new BookSnapshotDto(
            BookId: book.Id,
            Title: book.Title,
            Author: book.Author,
            Language: book.Language,
            Tags: book.Tags,
            Description: book.Description,
            SourceFile: book.SourceFile,
            ActiveChapterId: book.ActiveChapterId,
            Volumes: [.. book.Volumes.Select(v => new VolumeSnapshotDto(v.Id, v.Name, v.IsExpanded))],
            Chapters: [.. book.Chapters.Select(c => new ChapterSnapshotDto(
                c.Id,
                c.VolumeId,
                c.IsSelected,
                c.Status,
                c.OrigTitle,
                c.TransTitle,
                c.TransContent))],
            DictionaryEntries: [.. book.DictionaryEntries.Select(d => new DictionaryEntrySnapshotDto(d.Source, d.Target))]);

        return BookSnapshotCodec.Encode(dto);
    }

    private static void ApplySnapshotToBook(BookProject target, BookSnapshotDto snapshot, long updatedTimestamp)
    {
        var origContentById = target.Chapters.ToDictionary(c => c.Id, c => c.OrigContent, StringComparer.Ordinal);

        target.Title = snapshot.Title;
        target.Author = snapshot.Author;
        target.Language = snapshot.Language;
        target.Tags = snapshot.Tags;
        target.Description = snapshot.Description;
        target.SourceFile = snapshot.SourceFile;
        target.ActiveChapterId = snapshot.ActiveChapterId;
        target.UpdatedTimestamp = updatedTimestamp;
        target.UpdatedDisplay = SqliteNovelDbContextFactory.FormatTimestamp(updatedTimestamp);

        target.Volumes.Clear();
        foreach (var v in snapshot.Volumes)
            target.Volumes.Add(new VolumeItem(v.Id, v.Name, v.IsExpanded));

        target.Chapters.Clear();
        foreach (var c in snapshot.Chapters)
        {
            string origContent = origContentById.GetValueOrDefault(c.Id) ?? string.Empty;
            target.Chapters.Add(new ChapterItem(c.Id, c.VolumeId, c.IsSelected, c.Status, c.OrigTitle, origContent, c.TransTitle, c.TransContent));
        }

        target.ChapterCount = target.Chapters.Count;

        target.DictionaryEntries.Clear();
        foreach (var d in snapshot.DictionaryEntries)
            target.DictionaryEntries.Add(new DictionaryEntryItem(d.Source, d.Target));
    }

    private static BookProject CreateBookFromSnapshot(BookSnapshotDto snapshot, long updatedTimestamp)
    {
        var volumes = new ObservableCollection<VolumeItem>(
            snapshot.Volumes.Select(v => new VolumeItem(v.Id, v.Name, v.IsExpanded)));
        var chapters = new ObservableCollection<ChapterItem>(
            snapshot.Chapters.Select(c => new ChapterItem(
                c.Id,
                c.VolumeId,
                c.IsSelected,
                c.Status,
                c.OrigTitle,
                origContent: string.Empty,
                c.TransTitle,
                c.TransContent)));
        var dictionary = snapshot.DictionaryEntries
            .Select(d => new DictionaryEntryItem(d.Source, d.Target));

        string bookId = string.IsNullOrWhiteSpace(snapshot.BookId)
            ? "b" + DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture)
            : snapshot.BookId;

        return new BookProject(
            id: bookId,
            title: snapshot.Title,
            author: snapshot.Author,
            language: snapshot.Language,
            tags: snapshot.Tags,
            description: snapshot.Description,
            sourceFile: snapshot.SourceFile,
            updatedDisplay: SqliteNovelDbContextFactory.FormatTimestamp(updatedTimestamp),
            updatedTimestamp: updatedTimestamp,
            displayChapterCount: chapters.Count,
            hasCover: false,
            coverBitmap: null,
            volumes: volumes,
            chapters: chapters,
            activeChapterId: snapshot.ActiveChapterId,
            dictionaryEntries: dictionary);
    }

    [RelayCommand(CanExecute = nameof(CanDownloadModel))]
    private async Task DownloadModelAsync(ModelVariantItem? variant = null)
    {
        if (_sidecarClient is null)
        {
            ModelDownloadStatusText = "Chưa kết nối Novel Forge Engine.";
            ShowToast("Chưa kết nối Novel Forge Engine để tải model.");
            return;
        }

        string model = variant?.ModelId ?? (SelectedDownloadModelIndex == 1 ? "hachimi40" : "hachimi60");
        string dtype = variant?.Dtype ?? (SelectedDownloadDtypeIndex == 1 ? "fp32" : "int8");

        _downloadModelCts?.Cancel();
        _downloadModelCts?.Dispose();
        var cts = new CancellationTokenSource();
        _downloadModelCts = cts;

        IsDownloadingModel = true;
        ModelDownloadPercent = 0;
        ModelDownloadStatusText = $"Đang chuẩn bị tải {model} ({dtype})…";
        AppendLog($"Bắt đầu tải model {model} ({dtype}) từ Hugging Face…", "info");

        var progress = new InlineProgress<DownloadProgressEventDto>(evt =>
        {
            double overall = evt.FileCount > 0
                ? (((evt.FileIndex - 1) + (evt.Percent / 100.0)) / evt.FileCount) * 100.0
                : evt.Percent;
            string detail = evt.Skipped
                ? $"Bỏ qua (đã có): {evt.File} ({evt.FileIndex}/{evt.FileCount})"
                : $"Đang tải {evt.File} ({evt.FileIndex}/{evt.FileCount}) — {evt.Percent}%";

            if (Dispatcher.UIThread.CheckAccess())
            {
                ModelDownloadPercent = Math.Clamp(overall, 0, 100);
                ModelDownloadStatusText = detail;
            }
            else
            {
                Dispatcher.UIThread.Post(() =>
                {
                    ModelDownloadPercent = Math.Clamp(overall, 0, 100);
                    ModelDownloadStatusText = detail;
                });
            }
        });

        try
        {
            var result = await _sidecarClient.DownloadModelAsync(
                new DownloadModelParamsDto(Model: model, Dtype: dtype),
                progress,
                cts.Token);

            ModelDownloadPercent = 100;
            ModelDownloadStatusText = $"Hoàn tất: {result.Model} ({result.Dtype}) — tải {result.DownloadedFiles}, bỏ qua {result.SkippedFiles} tệp.";
            AppendLog($"Đã tải xong model {result.Model} ({result.Dtype}) vào {result.Directory}.", "ok");

            var modelsResult = await _sidecarClient.GetModelsAsync(CancellationToken.None);
            UpdateModelsList(modelsResult.Models);
            ShowToast($"Đã tải xong model {result.Model} ({result.Dtype}).");
        }
        catch (OperationCanceledException)
        {
            ModelDownloadStatusText = "Đã hủy tải model.";
            AppendLog($"Đã hủy tải model {model} ({dtype}).", "warn");
            ShowToast("Đã hủy tải model.");
        }
        catch (SidecarException ex)
        {
            ModelDownloadStatusText = $"Lỗi tải model: {ex.Message}";
            AppendLog($"Lỗi tải model {model} ({dtype}): {ex.Message}", "warn");
            ShowToast($"Không thể tải model: {ex.Message}");
        }
        finally
        {
            IsDownloadingModel = false;
            if (ReferenceEquals(_downloadModelCts, cts))
            {
                _downloadModelCts.Dispose();
                _downloadModelCts = null;
            }
        }
    }

    [RelayCommand]
    private void CancelDownloadModel() => _downloadModelCts?.Cancel();

    private void AppendLog(string message, string level)
    {
        string ts = DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
        TranslationLogs.Add(new TranslationLogEntry(ts, message, level));
    }

    private sealed class InlineProgress<T>(Action<T> handler) : IProgress<T>
    {
        public void Report(T value) => handler(value);
    }
}
