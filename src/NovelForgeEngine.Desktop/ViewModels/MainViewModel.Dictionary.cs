using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NovelForgeEngine.Desktop.Models;
using NovelForgeEngine.Desktop.Services.Dictionary;

namespace NovelForgeEngine.Desktop.ViewModels;

internal sealed partial class MainViewModel
{
    private readonly List<DictionaryEntryItem> _observedDictionaryEntries = [];
    private bool _suppressDictRawDirty;
    private bool _isDictionaryRawDirty;
    private bool _isDictionaryRawSynced;

    // ===== TRANSLATION DICTIONARY =====

    /// <summary>Gets or sets a value indicating whether the dictionary is in raw <c>source=target</c> edit mode.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDictionaryTableMode))]
    public partial bool IsDictionaryRawMode { get; set; }

    /// <summary>Gets a value indicating whether the dictionary is in 2-column table mode.</summary>
    public bool IsDictionaryTableMode => !IsDictionaryRawMode;

    /// <summary>Gets or sets a value indicating whether the dictionary has unsaved changes.</summary>
    [ObservableProperty]
    public partial bool IsDictionaryDirty { get; set; }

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
    public partial string DictionaryCountText { get; set; } = string.Empty;

    /// <summary>Gets the filtered dictionary entries shown in the virtualized table mode list.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<DictionaryEntryItem> FilteredDictionaryEntries { get; set; } = [];

    partial void OnDictionarySearchQueryChanged(string value) => RebuildDictionaryFilter();

    partial void OnDictionaryRawTextChanged(string value)
    {
        if (_suppressDictRawDirty || !IsDictionaryRawMode || ActiveBook is null)
            return;

        _isDictionaryRawDirty = true;
        IsDictionaryDirty = true;
    }

    [RelayCommand]
    private async Task SetDictionaryModeAsync(string? mode)
    {
        if (ActiveBook is null)
            return;

        if (string.Equals(mode, "raw", StringComparison.OrdinalIgnoreCase))
        {
            if (!_isDictionaryRawSynced)
            {
                var snapshot = ActiveBook.DictionaryEntries
                    .Select(e => new DictionaryEntryItem(e.Source, e.Target))
                    .ToList();
                string formatted = await Task.Run(() => DictionaryTextCodec.FormatRaw(snapshot));
                SetDictionaryRawTextSilently(formatted);
                _isDictionaryRawSynced = true;
                _isDictionaryRawDirty = false;
            }

            IsDictionaryRawMode = true;
            return;
        }

        if (IsDictionaryRawMode && _isDictionaryRawDirty)
        {
            await ParseRawIntoActiveBookAsync();
            RebuildDictionaryFilter();
        }

        IsDictionaryRawMode = false;
    }

    [RelayCommand]
    private async Task SaveDictionaryAsync()
    {
        if (ActiveBook is null)
            return;

        if (IsDictionaryRawMode && _isDictionaryRawDirty)
        {
            await ParseRawIntoActiveBookAsync();
            RebuildDictionaryFilter();
        }
        else if (!_isDictionaryRawSynced && IsDictionaryRawMode)
        {
            await ParseRawIntoActiveBookAsync();
            RebuildDictionaryFilter();
        }

        await PersistDictionaryAsync();
        IsDictionaryDirty = false;
        _isDictionaryRawDirty = false;

        int count = ActiveBook.DictionaryEntries.Count;
        SetDirty(false, Loc.FormatDictUpdatedStatus(count));
        ShowToast(Loc.FormatDictSavedToast(count));
    }

    [RelayCommand]
    private void AddDictionaryEntry()
    {
        if (ActiveBook is null)
            return;

        string source = NewDictSource.Trim();
        string target = NewDictTarget.Trim();
        if (source.Length == 0)
        {
            ShowToast(Loc.DictEmptySourceToast);
            return;
        }

        var item = new DictionaryEntryItem(source, target);
        item.PropertyChanged += OnDictionaryEntryPropertyChanged;
        _observedDictionaryEntries.Add(item);

        ActiveBook.DictionaryEntries.Add(item);
        NewDictSource = string.Empty;
        NewDictTarget = string.Empty;
        _isDictionaryRawSynced = false;
        IsDictionaryDirty = true;
        RebuildDictionaryFilter();
        StatusText = Loc.DictUnsavedStatus;
        ShowToast(Loc.FormatDictAddedToast(source, target));
    }

    [RelayCommand]
    private void DeleteDictionaryEntry(DictionaryEntryItem? item)
    {
        if (ActiveBook is null || item is null)
            return;

        item.PropertyChanged -= OnDictionaryEntryPropertyChanged;
        _observedDictionaryEntries.Remove(item);

        ActiveBook.DictionaryEntries.Remove(item);
        _isDictionaryRawSynced = false;
        IsDictionaryDirty = true;
        RebuildDictionaryFilter();
        StatusText = Loc.DictUnsavedStatus;
    }

    private async Task ParseRawIntoActiveBookAsync()
    {
        if (ActiveBook is null)
            return;

        string rawSnapshot = DictionaryRawText;
        var parsed = await Task.Run(() => DictionaryTextCodec.ParseRaw(rawSnapshot));

        DetachDictionaryEntryListeners();
        ActiveBook.DictionaryEntries.Clear();
        foreach (var entry in parsed)
            ActiveBook.DictionaryEntries.Add(entry);

        AttachDictionaryEntryListeners();
        _isDictionaryRawDirty = false;
        _isDictionaryRawSynced = true;
    }

    private void ResetDictionaryStateForBook(BookProject? book)
    {
        DetachDictionaryEntryListeners();
        _isDictionaryRawDirty = false;
        _isDictionaryRawSynced = false;
        IsDictionaryDirty = false;
        SetDictionaryRawTextSilently(string.Empty);

        if (book is not null)
        {
            AttachDictionaryEntryListeners();
            if (IsDictionaryRawMode)
            {
                SetDictionaryRawTextSilently(DictionaryTextCodec.FormatRaw(book.DictionaryEntries));
                _isDictionaryRawSynced = true;
            }
        }

        RebuildDictionaryFilter();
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

    private void OnDictionaryEntryPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (ActiveBook is null || IsDictionaryRawMode)
            return;

        if (!string.IsNullOrEmpty(e.PropertyName)
            && e.PropertyName is not (nameof(DictionaryEntryItem.Source) or nameof(DictionaryEntryItem.Target)))
        {
            return;
        }

        _isDictionaryRawSynced = false;
        IsDictionaryDirty = true;
    }

    private void SetDictionaryRawTextSilently(string text)
    {
        _suppressDictRawDirty = true;
        try
        {
            DictionaryRawText = text;
        }
        finally
        {
            _suppressDictRawDirty = false;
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
            ShowToast(Loc.DictOpenBookFirstToast);
            return;
        }

        if (filePaths.Count == 0)
            return;

        var existingSnapshot = ActiveBook.DictionaryEntries
            .Select(e => (e.Source, e.Target))
            .ToList();
        bool formatRawNow = IsDictionaryRawMode;

        try
        {
            var (merged, importedCount, formattedRaw) = await Task.Run(() =>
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

                string? rawText = formatRawNow ? DictionaryTextCodec.FormatRaw(ordered) : null;
                return (ordered, addedOrUpdated, rawText);
            }, cancellationToken);

            DetachDictionaryEntryListeners();
            ActiveBook.DictionaryEntries.Clear();
            foreach (var entry in merged)
                ActiveBook.DictionaryEntries.Add(entry);

            AttachDictionaryEntryListeners();
            _isDictionaryRawDirty = false;
            if (formattedRaw is not null)
            {
                SetDictionaryRawTextSilently(formattedRaw);
                _isDictionaryRawSynced = true;
            }
            else
            {
                _isDictionaryRawSynced = false;
            }

            RebuildDictionaryFilter();
            await PersistDictionaryAsync();
            IsDictionaryDirty = false;
            SetDirty(false, Loc.FormatDictMergedStatus(importedCount, filePaths.Count));
            ShowToast(Loc.FormatDictMergedToast(importedCount, filePaths.Count));
        }
        catch (OperationCanceledException)
        {
            StatusText = Loc.DictImportCancelledStatus;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            StatusText = Loc.FormatDictImportErrorStatus(ex.Message);
            ShowToast(Loc.FormatDictImportErrorToast(ex.Message));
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
        if (ActiveBook is null)
        {
            FilteredDictionaryEntries = [];
            DictionaryCountText = Loc.FormatDictionaryCount(0, 0, isFiltered: false);
            return;
        }

        string q = DictionarySearchQuery.Trim();
        List<DictionaryEntryItem> filtered;
        if (q.Length == 0)
        {
            filtered = [.. ActiveBook.DictionaryEntries];
        }
        else
        {
            filtered = [];
            foreach (var entry in ActiveBook.DictionaryEntries)
            {
                if (entry.Source.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || entry.Target.Contains(q, StringComparison.OrdinalIgnoreCase))
                {
                    filtered.Add(entry);
                }
            }
        }

        FilteredDictionaryEntries = filtered;
        DictionaryCountText = Loc.FormatDictionaryCount(filtered.Count, ActiveBook.DictionaryEntries.Count, q.Length > 0);
    }
}
