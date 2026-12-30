using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NovelForgeEngine.Desktop.Models;
using NovelForgeEngine.Desktop.Services.Dictionary;

namespace NovelForgeEngine.Desktop.ViewModels;

internal sealed partial class MainViewModel
{
    private readonly List<DictionaryEntryItem> _observedDictionaryEntries = [];
    private CancellationTokenSource? _dictRawAutoSaveCts;
    private CancellationTokenSource? _dictTableAutoSaveCts;
    private bool _hasPendingDictTableSave;
    private bool _suppressDictRawAutoSave;

    // ===== TRANSLATION DICTIONARY =====

    /// <summary>Gets or sets a value indicating whether the dictionary is in raw <c>source=target</c> edit mode.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDictionaryTableMode))]
    public partial bool IsDictionaryRawMode { get; set; }

    /// <summary>Gets a value indicating whether the dictionary is in 2-column table mode.</summary>
    public bool IsDictionaryTableMode => !IsDictionaryRawMode;

    /// <summary>Gets or sets the search query for filtering dictionary rows.</summary>
    [ObservableProperty]
    public partial string DictionarySearchQuery { get; set; } = string.Empty;

    /// <summary>Gets or sets the raw <c>source=target</c> dictionary text.</summary>
    [ObservableProperty]
    public partial string DictionaryRawText { get; set; } = string.Empty;

    /// <summary>Gets or sets the new source term input for quick add.</summary>
    [ObservableProperty]
    public partial string NewDictSource { get; set; } = string.Empty;

    /// <summary>Gets or sets the new target term input for quick add.</summary>
    [ObservableProperty]
    public partial string NewDictTarget { get; set; } = string.Empty;

    /// <summary>Gets or sets the dictionary footer count label.</summary>
    [ObservableProperty]
    public partial string DictionaryCountText { get; set; } = "0 mục từ điển";

    /// <summary>Gets the filtered dictionary entries shown in table mode.</summary>
    public ObservableCollection<DictionaryEntryItem> FilteredDictionaryEntries { get; } = [];

    partial void OnDictionarySearchQueryChanged(string value) => RebuildDictionaryFilter();

    partial void OnDictionaryRawTextChanged(string value)
    {
        if (_suppressDictRawAutoSave || !IsDictionaryRawMode || ActiveBook is null)
            return;

        _dictRawAutoSaveCts?.Cancel();
        _dictRawAutoSaveCts?.Dispose();
        var cts = new CancellationTokenSource();
        _dictRawAutoSaveCts = cts;
        _ = RunDictionaryRawAutoSaveAsync(cts.Token);
    }

    private async Task RunDictionaryRawAutoSaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(500, cancellationToken);
            await ApplyDictionaryRawInternalAsync(showFeedback: false, rewriteRawText: false);
        }
        catch (OperationCanceledException)
        {
            // Superseded by a newer keystroke.
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
        {
            // Keep dirty state on transient errors.
        }
    }

    [RelayCommand]
    private async Task SetDictionaryModeAsync(string? mode)
    {
        if (ActiveBook is null)
            return;

        if (string.Equals(mode, "raw", StringComparison.OrdinalIgnoreCase))
        {
            if (_hasPendingDictTableSave || _dictTableAutoSaveCts is not null)
                await FlushPendingDictionaryAutoSaveAsync();

            SetDictionaryRawTextSilently(DictionaryTextCodec.FormatRaw(ActiveBook.DictionaryEntries));
            IsDictionaryRawMode = true;
            return;
        }

        if (IsDictionaryRawMode)
        {
            _dictRawAutoSaveCts?.Cancel();
            _dictRawAutoSaveCts?.Dispose();
            _dictRawAutoSaveCts = null;
            await ApplyDictionaryRawInternalAsync(showFeedback: false);
        }

        RebuildDictionaryFilter();
        IsDictionaryRawMode = false;
    }

    [RelayCommand]
    private Task ApplyDictionaryRawAsync() => ApplyDictionaryRawInternalAsync(showFeedback: true);

    [RelayCommand]
    private async Task AddDictionaryEntryAsync()
    {
        if (ActiveBook is null)
            return;

        string source = NewDictSource.Trim();
        string target = NewDictTarget.Trim();
        if (source.Length == 0)
        {
            ShowToast("Vui lòng nhập từ gốc (source).");
            return;
        }

        var item = new DictionaryEntryItem(source, target);
        item.PropertyChanged += OnDictionaryEntryPropertyChanged;
        _observedDictionaryEntries.Add(item);

        ActiveBook.DictionaryEntries.Add(item);
        NewDictSource = string.Empty;
        NewDictTarget = string.Empty;
        SetDictionaryRawTextSilently(DictionaryTextCodec.FormatRaw(ActiveBook.DictionaryEntries));
        RebuildDictionaryFilter();
        await PersistDictionaryAsync();
        SetDirty(false, $"Đã thêm \"{source}={target}\" vào từ điển.");
        ShowToast($"Đã thêm mục từ điển: {source}={target}");
    }

    [RelayCommand]
    private async Task DeleteDictionaryEntryAsync(DictionaryEntryItem? item)
    {
        if (ActiveBook is null || item is null)
            return;

        item.PropertyChanged -= OnDictionaryEntryPropertyChanged;
        _observedDictionaryEntries.Remove(item);

        ActiveBook.DictionaryEntries.Remove(item);
        SetDictionaryRawTextSilently(DictionaryTextCodec.FormatRaw(ActiveBook.DictionaryEntries));
        RebuildDictionaryFilter();
        await PersistDictionaryAsync();
        SetDirty(false, $"Đã xóa \"{item.Source}\" khỏi từ điển.");
    }

    private async Task ApplyDictionaryRawInternalAsync(bool showFeedback, bool rewriteRawText = true)
    {
        if (ActiveBook is null)
            return;

        string currentFormatted = DictionaryTextCodec.FormatRaw(ActiveBook.DictionaryEntries);
        var parsed = DictionaryTextCodec.ParseRaw(DictionaryRawText);
        string nextFormatted = DictionaryTextCodec.FormatRaw(parsed);

        ActiveBook.DictionaryEntries.Clear();
        foreach (var entry in parsed)
            ActiveBook.DictionaryEntries.Add(entry);

        AttachDictionaryEntryListeners();

        if (rewriteRawText)
            SetDictionaryRawTextSilently(nextFormatted);

        RebuildDictionaryFilter();

        if (!string.Equals(currentFormatted, nextFormatted, StringComparison.Ordinal))
        {
            await PersistDictionaryAsync();
            SetDirty(false, $"Đã cập nhật {parsed.Count} mục từ điển.");
        }

        if (showFeedback)
            ShowToast($"Đã cập nhật {parsed.Count} mục từ điển từ chế độ Raw.");
    }

    private void AttachDictionaryEntryListeners()
    {
        DetachDictionaryEntryListeners();
        if (ActiveBook is null)
            return;

        foreach (var entry in ActiveBook.DictionaryEntries)
        {
            entry.PropertyChanged += OnDictionaryEntryPropertyChanged;
            _observedDictionaryEntries.Add(entry);
        }
    }

    private void DetachDictionaryEntryListeners()
    {
        foreach (var entry in _observedDictionaryEntries)
            entry.PropertyChanged -= OnDictionaryEntryPropertyChanged;

        _observedDictionaryEntries.Clear();
    }

    private void CancelPendingDictionaryAutoSaves()
    {
        _dictRawAutoSaveCts?.Cancel();
        _dictRawAutoSaveCts?.Dispose();
        _dictRawAutoSaveCts = null;

        _dictTableAutoSaveCts?.Cancel();
        _dictTableAutoSaveCts?.Dispose();
        _dictTableAutoSaveCts = null;

        _hasPendingDictTableSave = false;
    }

    private async Task FlushPendingDictionaryAutoSaveAsync()
    {
        if (_dictRawAutoSaveCts is not null)
        {
            _dictRawAutoSaveCts.Cancel();
            _dictRawAutoSaveCts.Dispose();
            _dictRawAutoSaveCts = null;
            await ApplyDictionaryRawInternalAsync(showFeedback: false, rewriteRawText: false);
        }

        if (_hasPendingDictTableSave || _dictTableAutoSaveCts is not null)
        {
            _dictTableAutoSaveCts?.Cancel();
            _dictTableAutoSaveCts?.Dispose();
            _dictTableAutoSaveCts = null;
            _hasPendingDictTableSave = false;

            if (ActiveBook is not null)
            {
                SetDictionaryRawTextSilently(DictionaryTextCodec.FormatRaw(ActiveBook.DictionaryEntries));
                await PersistDictionaryAsync();
            }
        }
    }

    private void OnDictionaryEntryPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (ActiveBook is null || IsDictionaryRawMode)
            return;

        if (!string.IsNullOrEmpty(e.PropertyName)
            && e.PropertyName is not (nameof(DictionaryEntryItem.Source) or nameof(DictionaryEntryItem.Target)))
        {
            return;
        }

        var targetBook = ActiveBook;
        _hasPendingDictTableSave = true;
        _dictTableAutoSaveCts?.Cancel();
        _dictTableAutoSaveCts?.Dispose();
        var cts = new CancellationTokenSource();
        _dictTableAutoSaveCts = cts;
        _ = RunDictionaryTableAutoSaveAsync(targetBook, cts.Token);
    }

    private async Task RunDictionaryTableAutoSaveAsync(BookProject targetBook, CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(500, cancellationToken);
            if (!ReferenceEquals(ActiveBook, targetBook))
                return;

            _hasPendingDictTableSave = false;
            SetDictionaryRawTextSilently(DictionaryTextCodec.FormatRaw(targetBook.DictionaryEntries));
            await PersistDictionaryAsync();
            SetDirty(false, "Đã tự động lưu từ điển.");
        }
        catch (OperationCanceledException)
        {
            // Superseded by a newer keystroke.
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
        {
            // Keep state on transient errors.
        }
    }

    private void SetDictionaryRawTextSilently(string text)
    {
        _suppressDictRawAutoSave = true;
        try
        {
            DictionaryRawText = text;
        }
        finally
        {
            _suppressDictRawAutoSave = false;
        }
    }

    /// <summary>
    /// Imports and merges one or more <c>.txt</c> (<c>source=target</c>) dictionary files into the active book,
    /// persisting to SQLite and exporting <c>Names_*.txt</c> for the CLI sidecar.
    /// </summary>
    /// <param name="filePaths">Local paths to dictionary <c>.txt</c> files.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task ImportDictionaryFilesAsync(
        IReadOnlyList<string> filePaths,
        CancellationToken cancellationToken = default)
    {
        if (ActiveBook is null)
        {
            ShowToast("Vui lòng mở một sách trước khi nhập từ điển.");
            return;
        }

        if (filePaths.Count == 0)
            return;

        var existingSnapshot = ActiveBook.DictionaryEntries
            .Select(e => (e.Source, e.Target))
            .ToList();

        try
        {
            var (merged, importedCount) = await Task.Run(() =>
            {
                var ordered = new List<DictionaryEntryItem>();
                var indexBySource = new Dictionary<string, int>(StringComparer.Ordinal);

                void Upsert(string source, string target)
                {
                    if (indexBySource.TryGetValue(source, out int existingIndex))
                    {
                        ordered[existingIndex] = new DictionaryEntryItem(source, target);
                    }
                    else
                    {
                        indexBySource[source] = ordered.Count;
                        ordered.Add(new DictionaryEntryItem(source, target));
                    }
                }

                foreach (var (source, target) in existingSnapshot)
                    Upsert(source, target);

                int addedOrUpdated = 0;
                foreach (string path in filePaths)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                        continue;

                    string content = File.ReadAllText(path);
                    var parsed = DictionaryTextCodec.ParseRaw(content);
                    foreach (var entry in parsed)
                    {
                        Upsert(entry.Source, entry.Target);
                        addedOrUpdated++;
                    }
                }

                return (ordered, addedOrUpdated);
            }, cancellationToken);

            CancelPendingDictionaryAutoSaves();
            ActiveBook.DictionaryEntries.Clear();
            foreach (var entry in merged)
                ActiveBook.DictionaryEntries.Add(entry);

            AttachDictionaryEntryListeners();
            SetDictionaryRawTextSilently(DictionaryTextCodec.FormatRaw(ActiveBook.DictionaryEntries));
            RebuildDictionaryFilter();
            await PersistDictionaryAsync();
            SetDirty(false, $"Đã gộp {importedCount} mục từ {filePaths.Count} tệp từ điển.");
            ShowToast($"Đã nhập & gộp {importedCount} mục từ {filePaths.Count} tệp (.txt).");
        }
        catch (OperationCanceledException)
        {
            StatusText = "Đã hủy nhập từ điển.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            StatusText = $"Lỗi nhập từ điển: {ex.Message}";
            ShowToast($"Không thể nhập từ điển: {ex.Message}");
        }
    }

    private async Task PersistDictionaryAsync()
    {
        if (ActiveBook is null)
            return;

        var snapshot = ActiveBook.DictionaryEntries
            .Where(e => !string.IsNullOrWhiteSpace(e.Source))
            .Select(e => new DictionaryEntryItem(e.Source.Trim(), e.Target.Trim()))
            .ToList();

        if (_dictionaryRepository is not null)
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            ActiveBook.UpdatedTimestamp = now;
            await _dictionaryRepository.SaveAllAsync(ActiveBook.Id, snapshot, now);
        }

        if (_dictionaryFileExporter is not null)
            await _dictionaryFileExporter.SyncBookDictionaryAsync(ActiveBook.Id, ActiveBook.Title, snapshot);
    }

    private void RebuildDictionaryFilter()
    {
        FilteredDictionaryEntries.Clear();
        if (ActiveBook is null)
        {
            DictionaryCountText = "0 mục từ điển";
            return;
        }

        string q = DictionarySearchQuery.Trim();
        foreach (var entry in ActiveBook.DictionaryEntries)
        {
            if (q.Length > 0
                && !entry.Source.Contains(q, StringComparison.OrdinalIgnoreCase)
                && !entry.Target.Contains(q, StringComparison.OrdinalIgnoreCase))
                continue;

            FilteredDictionaryEntries.Add(entry);
        }

        int total = ActiveBook.DictionaryEntries.Count;
        DictionaryCountText = q.Length > 0
            ? $"{FilteredDictionaryEntries.Count}/{total} mục từ điển"
            : $"{total} mục từ điển";
    }
}
