using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NovelForgeEngine.Desktop.Models;
using NovelForgeEngine.Desktop.Services.Mock;

namespace NovelForgeEngine.Desktop.ViewModels;

internal sealed partial class MainViewModel
{
    // ===== AI TRANSLATION VIEW =====

    /// <summary>Gets or sets a value indicating whether the local engine indicator is online.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusBarEngineText))]
    public partial bool IsEngineOnline { get; set; } = true;

    /// <summary>Gets or sets the engine badge text in the AI translation header.</summary>
    [ObservableProperty]
    public partial string EngineStatusText { get; set; } = "Sẵn sàng";

    /// <summary>Gets the bottom status bar engine text.</summary>
    public string StatusBarEngineText => IsEngineOnline ? "Engine: Đang chạy" : "Engine: Đang kiểm tra";

    /// <summary>Gets or sets the source language dropdown index.</summary>
    [ObservableProperty]
    public partial int SelectedSrcLangIndex { get; set; }

    /// <summary>Gets or sets the target language dropdown index.</summary>
    [ObservableProperty]
    public partial int SelectedTgtLangIndex { get; set; }

    /// <summary>Gets or sets the selected AI model index.</summary>
    [ObservableProperty]
    public partial int SelectedAiModelIndex { get; set; }

    /// <summary>Gets the list of mock AI model display names.</summary>
    public IReadOnlyList<string> AvailableAiModels { get; } = MockNovelData.AvailableAiModels;

    /// <summary>Gets or sets the batch size slider value (1–20).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BatchSizeText))]
    public partial int BatchSize { get; set; } = 5;

    /// <summary>Gets the formatted batch size badge label.</summary>
    public string BatchSizeText => $"{BatchSize} chương / batch";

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

    partial void OnEditorFontSizeChanged(double value) => OnPropertyChanged(nameof(EditorLineHeightPixels));

    partial void OnExportIncludeCoverChanged(bool value) => UpdateExportSummary();

    partial void OnExportCompressCoverChanged(bool value) => UpdateExportSummary();

    partial void OnSelectedMaxWidthIndexChanged(int value) => UpdateExportSummary();

    partial void OnSelectedJpegQualityIndexChanged(int value) => UpdateExportSummary();

    partial void OnSelectedZipCompressionIndexChanged(int value) => UpdateExportSummary();

    partial void OnSelectedSplitModeIndexChanged(int value) => UpdateExportSummary();

    partial void OnExportSplitValueChanged(int value) => UpdateExportSummary();

    partial void OnIsBatchRunningChanged(bool value) => OnPropertyChanged(nameof(CanRunBatchUntranslated));

    // ===== AI TRANSLATION COMMANDS =====

    [RelayCommand]
    private void ClearLogs() => TranslationLogs.Clear();

    [RelayCommand]
    private async Task CheckEngineUiAsync()
    {
        IsEngineOnline = false;
        EngineStatusText = "Đang kiểm tra…";
        await Task.Delay(300);

        if (_sidecarClient is not null)
            await CheckHealthAsync(CancellationToken.None);

        IsEngineOnline = true;
        EngineStatusText = "Sẵn sàng";
        AppendLog("Kiểm tra tiến trình Novel Forge Engine qua stdin/stdout: OK.", "ok");
        ShowToast("Novel Forge Engine (stdin) sẵn sàng.");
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

        IsBatchRunning = true;
        BatchProgressPercent = 0;
        AppendLog($"Bắt đầu dịch hàng loạt {targets.Count} chương (batch size: {BatchSize})…", "info");
        try
        {
            int done = 0;
            foreach (var ch in targets)
            {
                await Task.Delay(250);
                var draft = MockNovelData.TryGetAiDraft(ch.Id);
                if (draft is not null)
                {
                    ch.TransTitle = draft.Title;
                    ch.TransContent = draft.Content;
                }

                ch.Status = ch.Status == ChapterStatus.Edited ? ChapterStatus.Edited : ChapterStatus.Translated;
                if (ch.Id == ActiveChapter?.Id)
                    LoadEditorChapter(ch);

                done++;
                BatchProgressPercent = Math.Round((double)done / targets.Count * 100);
                BatchProgressLabel = $"Đang dịch {done}/{targets.Count}: {ch.DisplayTitle}";
                AppendLog($"Đã dịch: {ch.DisplayTitle}", "normal");
            }

            BatchProgressLabel = $"Hoàn tất {targets.Count}/{targets.Count} chương";
            SetDirty(true, $"Đã dịch xong {targets.Count} chương. Hãy lưu biên tập.");
            RebuildChapterTree();
            UpdateStats();
            AppendLog($"Hoàn tất batch {targets.Count} chương.", "ok");
            ShowToast($"Đã dịch xong {targets.Count} chương.");
        }
        finally
        {
            IsBatchRunning = false;
        }
    }

    // ===== EXPORT COMMANDS =====

    [RelayCommand]
    private void ExportEpub()
    {
        int selected = ActiveBook?.Chapters.Count(c => c.IsSelected) ?? 0;
        ShowToast($"Đã tạo gói mô phỏng \"{ActiveBookTitle}.epub\" (EPUB 3 không CSS).");
        StatusText = $"Hoàn tất đóng gói EPUB ({selected} chương).";
    }

    [RelayCommand]
    private void ExportZip() => ShowToast($"Đã tạo gói mô phỏng \"{ActiveBookTitle}.zip\" (.txt).");

    /// <summary>
    /// Recomputes export preview summary fields from current export settings and chapter selection.
    /// </summary>
    public void UpdateExportSummary()
    {
        int selected = ActiveBook?.Chapters.Count(c => c.IsSelected) ?? 0;
        int trans = ActiveBook?.Chapters.Count(c => c.IsSelected && c.Status != ChapterStatus.Untranslated) ?? 0;
        bool hasCover = ActiveBook?.HasCover == true && ExportIncludeCover;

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
        int zipLevel = SelectedZipCompressionIndex switch
        {
            1 => 6,
            2 => 1,
            _ => 9,
        };

        ExportCountSummary = $"{selected} chương";
        ExportTranslatedSummary = $"{trans}/{selected}";
        ExportCoverSummary = !hasCover
            ? "Không nhúng"
            : ExportCompressCover
                ? $"JPEG {maxWidth}px ({quality}%)"
                : "Ảnh gốc";
        ExportZipSummary = $"Mức {zipLevel}";

        IsSplitValueEnabled = SelectedSplitModeIndex != 0;
        SplitValueLabel = SelectedSplitModeIndex == 2 ? "Số phần muốn chia" : "Số chương mỗi phần";

        int val = Math.Max(1, ExportSplitValue);
        if (SelectedSplitModeIndex == 0 || selected <= 1)
        {
            SplitPreviewText = $"{selected} chương đã chọn sẽ được xuất thành 1 tệp EPUB duy nhất.";
        }
        else if (SelectedSplitModeIndex == 1)
        {
            int parts = (int)Math.Ceiling((double)selected / val);
            int perPart = (int)Math.Ceiling((double)selected / parts);
            SplitPreviewText = $"Sẽ xuất {parts} tệp EPUB (~{perPart} chương/phần).";
        }
        else
        {
            int parts = Math.Min(val, selected);
            int perPart = (int)Math.Ceiling((double)selected / parts);
            SplitPreviewText = $"Sẽ xuất {parts} tệp EPUB (~{perPart} chương/phần).";
        }
    }

    // ===== HISTORY COMMANDS =====

    [RelayCommand]
    private void OpenHistory(HistoryEntry? entry)
    {
        if (entry is null)
            return;

        ShowToast("Đã nạp lại bản biên tập từ lịch sử.");
        SelectedPage = NavPage.Workspace;
    }

    [RelayCommand]
    private void RequestOverwriteHistory(HistoryEntry? entry)
    {
        if (entry is null)
            return;

        OpenConfirmDialog(
            "Ghi đè bản biên tập",
            "Ghi đè bản biên tập này bằng nội dung hiện tại?",
            "Ghi đè",
            () => ShowToast("Đã ghi đè bản biên tập."));
    }

    [RelayCommand]
    private void RequestDeleteHistory(HistoryEntry? entry)
    {
        if (entry is null)
            return;

        OpenConfirmDialog(
            "Xóa bản biên tập",
            "Xóa bản biên tập này khỏi lịch sử cục bộ?",
            "Xóa",
            () =>
            {
                HistoryEntries.Remove(entry);
                ShowToast("Đã xóa khỏi lịch sử.");
            });
    }

    private void AppendLog(string message, string level)
    {
        string ts = DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
        TranslationLogs.Add(new TranslationLogEntry(ts, message, level));
    }
}
