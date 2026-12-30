using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using NovelForgeEngine.Desktop.ViewModels;

namespace NovelForgeEngine.Desktop.Views;

/// <summary>
/// Unified workspace view combining book strip, TOC/metadata sidebar, and side-by-side editor.
/// </summary>
public partial class WorkspaceView : UserControl
{
    /// <summary>
    /// Initializes a new instance of the <see cref="WorkspaceView"/> class.
    /// </summary>
    public WorkspaceView()
    {
        InitializeComponent();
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
