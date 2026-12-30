using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using NovelForgeEngine.Desktop.ViewModels;

namespace NovelForgeEngine.Desktop.Views;

/// <summary>
/// Import multi-format ebooks and browse the local novel library.
/// </summary>
public partial class ImportLibraryView : UserControl
{
    private static readonly string[] AllEbookPatterns =
    [
        "*.epub",
        "*.mobi",
        "*.azw3",
        "*.azw",
        "*.prc",
    ];

    /// <summary>
    /// Initializes a new instance of the <see cref="ImportLibraryView"/> class.
    /// </summary>
    public ImportLibraryView()
    {
        InitializeComponent();
        DropzoneBorder.AddHandler(DragDrop.DropEvent, OnDropzoneDrop);
    }

    private async void OnPickEbookClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        await PickEbookFileAsync();
    }

    private async void OnDropzonePressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.Source == sender || e.Source is StackPanel or TextBlock or Border)
            await PickEbookFileAsync();
    }

    private async void OnDropzoneDrop(object? sender, DragEventArgs e)
    {
        if (DataContext is not MainViewModel vm)
            return;

        var firstFile = e.DataTransfer.TryGetFiles()?.FirstOrDefault();
        string? localPath = firstFile?.TryGetLocalPath();
        if (!string.IsNullOrWhiteSpace(localPath))
            await vm.ImportEbookCommand.ExecuteAsync(localPath);
        else
            vm.ShowToast("Vui lòng thả tệp ebook cục bộ hợp lệ (EPUB, MOBI, AZW3, AZW, PRC).");
    }

    private async Task PickEbookFileAsync()
    {
        if (DataContext is not MainViewModel vm)
            return;

        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null)
            return;

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Chọn tệp Ebook",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("Tất cả Ebook hỗ trợ") { Patterns = AllEbookPatterns },
                new FilePickerFileType("EPUB") { Patterns = ["*.epub"] },
                new FilePickerFileType("Kindle / MOBI (OxyMobi)") { Patterns = ["*.mobi", "*.azw3", "*.azw", "*.prc"] },
            ],
        });

        var selected = files.Count > 0 ? files[0] : null;
        string? localPath = selected?.TryGetLocalPath();
        if (!string.IsNullOrWhiteSpace(localPath))
            await vm.ImportEbookCommand.ExecuteAsync(localPath);
    }
}
