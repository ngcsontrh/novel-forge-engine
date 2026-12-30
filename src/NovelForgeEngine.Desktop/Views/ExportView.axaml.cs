using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using NovelForgeEngine.Desktop.ViewModels;

namespace NovelForgeEngine.Desktop.Views;

/// <summary>
/// EPUB 3 and ZIP export configuration view.
/// </summary>
public partial class ExportView : UserControl
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ExportView"/> class.
    /// </summary>
    public ExportView()
    {
        InitializeComponent();
    }

    private async void OnExportEpubClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (DataContext is not MainViewModel vm || vm.IsExporting)
            return;

        int partCount = vm.GetEstimatedEpubPartCount();
        if (partCount <= 0)
        {
            vm.ShowToast("Vui lòng chọn ít nhất 1 chương để xuất.");
            return;
        }

        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null)
            return;

        if (partCount > 1)
        {
            var folders = await topLevel.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = $"Chọn thư mục lưu {partCount} tệp EPUB",
                AllowMultiple = false,
            });

            string? folderPath = folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
            if (!string.IsNullOrWhiteSpace(folderPath))
                await vm.ExportEpubPartsToFolderAsync(folderPath);
            return;
        }

        var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Lưu tệp EPUB 3",
            SuggestedFileName = vm.GetSuggestedEpubFileName(),
            DefaultExtension = "epub",
            ShowOverwritePrompt = true,
            FileTypeChoices =
            [
                new FilePickerFileType("EPUB 3") { Patterns = ["*.epub"] },
            ],
        });

        string? filePath = file?.TryGetLocalPath();
        if (!string.IsNullOrWhiteSpace(filePath))
            await vm.ExportEpubToFileAsync(filePath);
    }

    private async void OnExportZipClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (DataContext is not MainViewModel vm || vm.IsExporting)
            return;

        if (vm.GetEstimatedEpubPartCount() <= 0)
        {
            vm.ShowToast("Vui lòng chọn ít nhất 1 chương để xuất.");
            return;
        }

        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null)
            return;

        var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Lưu gói chương ZIP (.txt)",
            SuggestedFileName = vm.GetSuggestedZipFileName(),
            DefaultExtension = "zip",
            ShowOverwritePrompt = true,
            FileTypeChoices =
            [
                new FilePickerFileType("ZIP Archive") { Patterns = ["*.zip"] },
            ],
        });

        string? filePath = file?.TryGetLocalPath();
        if (!string.IsNullOrWhiteSpace(filePath))
            await vm.ExportZipToFileAsync(filePath);
    }
}
