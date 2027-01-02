using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using NovelForgeEngine.Desktop.ViewModels;

namespace NovelForgeEngine.Desktop.Views;

/// <summary>
/// Unified workspace view combining book strip, TOC/metadata sidebar, and side-by-side editor.
/// </summary>
public partial class WorkspaceView : UserControl
{
    private MainViewModel? _subscribedVm;

    /// <summary>
    /// Initializes a new instance of the <see cref="WorkspaceView"/> class.
    /// </summary>
    public WorkspaceView()
    {
        InitializeComponent();
        DataContextChanged += OnViewDataContextChanged;
        AttachedToVisualTree += (_, _) =>
        {
            SearchHighlightOverlay.Attach(TransContentTextBox);
            TitleSearchHighlightOverlay.Attach(TransTitleTextBox);
        };
        DetachedFromVisualTree += (_, _) =>
        {
            UnsubscribeViewModel();
            SearchHighlightOverlay.Detach();
            TitleSearchHighlightOverlay.Detach();
        };
        AddHandler(KeyDownEvent, OnWorkspaceKeyDown, RoutingStrategies.Tunnel);
    }

    private void OnViewDataContextChanged(object? sender, EventArgs e)
    {
        UnsubscribeViewModel();
        if (DataContext is MainViewModel vm)
        {
            _subscribedVm = vm;
            _subscribedVm.EditorSelectionRequested += OnEditorSelectionRequested;
            _subscribedVm.EditorHighlightsChanged += OnEditorHighlightsChanged;
            _subscribedVm.EditorTitleHighlightsChanged += OnEditorTitleHighlightsChanged;
        }
    }

    private void UnsubscribeViewModel()
    {
        if (_subscribedVm is not null)
        {
            _subscribedVm.EditorSelectionRequested -= OnEditorSelectionRequested;
            _subscribedVm.EditorHighlightsChanged -= OnEditorHighlightsChanged;
            _subscribedVm.EditorTitleHighlightsChanged -= OnEditorTitleHighlightsChanged;
            _subscribedVm = null;
        }
    }

    private void OnEditorHighlightsChanged(IReadOnlyList<(int Start, int Length, bool IsActive)> highlights)
    {
        SearchHighlightOverlay.SetHighlights(highlights);
    }

    private void OnEditorTitleHighlightsChanged(IReadOnlyList<(int Start, int Length, bool IsActive)> highlights)
    {
        TitleSearchHighlightOverlay.SetHighlights(highlights);
    }

    private void OnEditorSelectionRequested(int start, int length, bool isTitle)
    {
        var target = isTitle ? TransTitleTextBox : TransContentTextBox;
        if (target is null)
            return;

        string text = target.Text ?? string.Empty;
        int safeStart = Math.Clamp(start, 0, text.Length);
        int safeEnd = Math.Clamp(safeStart + Math.Max(0, length), safeStart, text.Length);

        target.SelectionStart = safeStart;
        target.SelectionEnd = safeEnd;
        target.CaretIndex = safeEnd;

        var overlay = isTitle ? TitleSearchHighlightOverlay : SearchHighlightOverlay;
        Dispatcher.UIThread.Post(() => overlay.ScrollToRange(safeStart, safeEnd - safeStart));
    }

    private void OnWorkspaceKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not MainViewModel vm)
            return;

        if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.Key is Key.F or Key.H)
        {
            vm.OpenFindReplaceCommand.Execute(null);
            Dispatcher.UIThread.Post(() =>
            {
                FindQueryTextBox.Focus();
                FindQueryTextBox.SelectAll();
            });
            e.Handled = true;
        }
    }

    private void OnFindReplacePanelKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is MainViewModel vm && e.Key == Key.Escape)
        {
            vm.CloseFindReplaceCommand.Execute(null);
            TransContentTextBox.Focus();
            e.Handled = true;
        }
    }

    private void OnFindQueryKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not MainViewModel vm || e.Key != Key.Enter)
            return;

        if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
            vm.FindPreviousInEditorCommand.Execute(null);
        else
            vm.FindNextInEditorCommand.Execute(null);

        e.Handled = true;
    }

    private void OnBookFindReplacePanelKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is MainViewModel vm && e.Key == Key.Escape)
        {
            vm.CloseBookFindReplaceCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OnBookFindQueryKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not MainViewModel vm || e.Key != Key.Enter)
            return;

        if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
            vm.FindPreviousInBookCommand.Execute(null);
        else
            vm.FindNextInBookCommand.Execute(null);

        e.Handled = true;
    }

    private async void OnPickCoverClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm)
            return;

        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null)
            return;

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = vm.Loc.PickerCoverTitle,
            AllowMultiple = false,
            FileTypeFilter =
            [
                FilePickerFileTypes.ImageAll,
            ],
        });

        var selected = files.Count > 0 ? files[0] : null;
        string? localPath = selected?.TryGetLocalPath();
        if (!string.IsNullOrWhiteSpace(localPath))
            vm.UpdateCoverFromFile(localPath);
    }

    private async void OnImportDictionaryFilesClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm)
            return;

        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null)
            return;

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = vm.Loc.PickerDictTitle,
            AllowMultiple = true,
            FileTypeFilter =
            [
                new FilePickerFileType(vm.Loc.PickerDictFileType) { Patterns = ["*.txt"] },
            ],
        });

        var paths = files
            .Select(f => f.TryGetLocalPath())
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Cast<string>()
            .ToList();

        if (paths.Count > 0)
            await vm.ImportDictionaryFilesAsync(paths);
    }
}
