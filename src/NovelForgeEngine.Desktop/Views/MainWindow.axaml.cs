using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace NovelForgeEngine.Desktop.Views;

/// <summary>
/// Main desktop application window hosting the Fluent 2 navigation shell.
/// </summary>
public partial class MainWindow : Window
{
    /// <summary>
    /// Initializes a new instance of the <see cref="MainWindow"/> class.
    /// </summary>
    public MainWindow()
    {
        InitializeComponent();
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == OffScreenMarginProperty && RootShellGrid is not null)
            RootShellGrid.Margin = OffScreenMargin;
        if (change.Property == WindowStateProperty && MaximizeIcon is not null && RestoreIcon is not null)
        {
            bool isMaximized = WindowState == WindowState.Maximized;
            MaximizeIcon.IsVisible = !isMaximized;
            RestoreIcon.IsVisible = isMaximized;
        }
    }

    private void OnTitleBarPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.Handled || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;

        if (e.Source is Visual visual
            && visual.GetSelfAndVisualAncestors().Any(v =>
                ReferenceEquals(v, TitleBarRightTools) || v is ComboBox or Button or TextBox))
        {
            return;
        }

        if (e.ClickCount == 2)
        {
            WindowState = WindowState == WindowState.Maximized
                ? WindowState.Normal
                : WindowState.Maximized;
            return;
        }

        BeginMoveDrag(e);
    }

    private void OnMinimizeClick(object? sender, RoutedEventArgs e) =>
        WindowState = WindowState.Minimized;

    private void OnMaximizeRestoreClick(object? sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
}
