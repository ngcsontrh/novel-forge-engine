using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NovelForgeEngine.Desktop.Models;
using NovelForgeEngine.Desktop.Services.Dictionary;

namespace NovelForgeEngine.Desktop.ViewModels;

internal sealed partial class MainViewModel
{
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

    [RelayCommand]
    private void SetDictionaryMode(string? mode)
    {
        if (ActiveBook is null)
            return;

        if (string.Equals(mode, "raw", StringComparison.OrdinalIgnoreCase))
        {
            DictionaryRawText = DictionaryTextCodec.FormatRaw(ActiveBook.DictionaryEntries);
            IsDictionaryRawMode = true;
            return;
        }

        if (IsDictionaryRawMode)
            ApplyDictionaryRawInternal(showFeedback: false);

        RebuildDictionaryFilter();
        IsDictionaryRawMode = false;
    }

    [RelayCommand]
    private void ApplyDictionaryRaw() => ApplyDictionaryRawInternal(showFeedback: true);

    [RelayCommand]
    private void AddDictionaryEntry()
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

        ActiveBook.DictionaryEntries.Add(new DictionaryEntryItem(source, target));
        NewDictSource = string.Empty;
        NewDictTarget = string.Empty;
        DictionaryRawText = DictionaryTextCodec.FormatRaw(ActiveBook.DictionaryEntries);
        RebuildDictionaryFilter();
        SetDirty(true, $"Đã thêm \"{source}={target}\" vào từ điển.");
        ShowToast($"Đã thêm mục từ điển: {source}={target}");
    }

    [RelayCommand]
    private void DeleteDictionaryEntry(DictionaryEntryItem? item)
    {
        if (ActiveBook is null || item is null)
            return;

        ActiveBook.DictionaryEntries.Remove(item);
        DictionaryRawText = DictionaryTextCodec.FormatRaw(ActiveBook.DictionaryEntries);
        RebuildDictionaryFilter();
        SetDirty(true, $"Đã xóa \"{item.Source}\" khỏi từ điển.");
    }

    private void ApplyDictionaryRawInternal(bool showFeedback)
    {
        if (ActiveBook is null)
            return;

        string currentFormatted = DictionaryTextCodec.FormatRaw(ActiveBook.DictionaryEntries);
        var parsed = DictionaryTextCodec.ParseRaw(DictionaryRawText);
        string nextFormatted = DictionaryTextCodec.FormatRaw(parsed);

        ActiveBook.DictionaryEntries.Clear();
        foreach (var entry in parsed)
            ActiveBook.DictionaryEntries.Add(entry);

        DictionaryRawText = nextFormatted;
        RebuildDictionaryFilter();

        if (!string.Equals(currentFormatted, nextFormatted, StringComparison.Ordinal))
            SetDirty(true, $"Đã cập nhật {parsed.Count} mục từ điển.");

        if (showFeedback)
            ShowToast($"Đã cập nhật {parsed.Count} mục từ điển từ chế độ Raw.");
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
