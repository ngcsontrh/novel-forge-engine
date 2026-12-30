using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using NovelForgeEngine.Desktop.ViewModels;

namespace NovelForgeEngine.Desktop.Views;

/// <summary>
/// Import EPUB and library browser view.
/// </summary>
public partial class ImportLibraryView : UserControl
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ImportLibraryView"/> class.
    /// </summary>
    public ImportLibraryView()
    {
        InitializeComponent();
        DropzoneBorder.AddHandler(DragDrop.DropEvent, OnDropzoneDrop);
    }

    private async void OnPickEpubClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        await PickEpubFileAsync();
    }

    private async void OnDropzonePressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.Source == sender || e.Source is StackPanel or TextBlock or Border)
            await PickEpubFileAsync();
    }

    private void OnDropzoneDrop(object? sender, DragEventArgs e)
    {
        if (DataContext is not MainViewModel vm)
            return;

        var firstFile = e.DataTransfer.TryGetFiles()?.FirstOrDefault();
        if (firstFile is not null)
            vm.ImportMockEpubCommand.Execute(firstFile.Name);
        else
            vm.ShowToast("Vui lòng thả tệp .epub hợp lệ.");
    }

    private async Task PickEpubFileAsync()
    {
        if (DataContext is not MainViewModel vm)
            return;

        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null)
            return;

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Chọn tệp EPUB",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("Ebook EPUB") { Patterns = ["*.epub"] },
            ],
        });

        var selected = files.Count > 0 ? files[0] : null;
        if (selected is not null)
            vm.ImportMockEpubCommand.Execute(selected.Name);
    }
}
