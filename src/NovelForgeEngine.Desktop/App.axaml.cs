using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NovelForgeEngine.Desktop.Data;
using NovelForgeEngine.Desktop.Data.Repositories;
using NovelForgeEngine.Desktop.Models;
using NovelForgeEngine.Desktop.Services.Dictionary;
using NovelForgeEngine.Desktop.Services.Export;
using NovelForgeEngine.Desktop.Services.Import;
using NovelForgeEngine.Desktop.Services.Sidecar;
using NovelForgeEngine.Desktop.Services.Updates;
using NovelForgeEngine.Desktop.ViewModels;
using NovelForgeEngine.Desktop.Views;
#if DEBUG
using XamlMcp.Avalonia;
#endif

namespace NovelForgeEngine.Desktop;

public partial class App : Application
{
    private ServiceProvider? _services;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
#if DEBUG
        this.AttachXamlMcp();
#endif
        var serviceCollection = new ServiceCollection();
        serviceCollection.AddLogging(builder => builder.AddConsole());
        serviceCollection.AddSingleton<ISidecarClient, SidecarProcessClient>();
        serviceCollection.AddSingleton<IEbookFormatImporter, MobiEbookImporter>();
        serviceCollection.AddSingleton<IEbookFormatImporter, EpubEbookImporter>();
        serviceCollection.AddSingleton<IEbookImportService, EbookImportService>();
        serviceCollection.AddSingleton<IEbookExportService, EbookExportService>();
        serviceCollection.AddSingleton<INovelDbContextFactory>(_ => new SqliteNovelDbContextFactory(NovelForgeDbPath.GetDefaultDatabasePath()));
        serviceCollection.AddSingleton<IBookRepository, SqliteBookRepository>();
        serviceCollection.AddSingleton<IChapterRepository, SqliteChapterRepository>();
        serviceCollection.AddSingleton<IDictionaryRepository, SqliteDictionaryRepository>();
        serviceCollection.AddSingleton<IHistoryRepository, SqliteHistoryRepository>();
        serviceCollection.AddSingleton<ISettingsRepository, SqliteSettingsRepository>();
        serviceCollection.AddSingleton<IDictionaryFileExporter>(_ => new DictionaryFileExporter(DictionaryFileExporter.GetDefaultDictionaryDirectory()));
        serviceCollection.AddSingleton<IUpdateService>(_ => new UpdateService());
        serviceCollection.AddTransient<MainViewModel>();
        _services = serviceCollection.BuildServiceProvider();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var settingsRepository = _services.GetRequiredService<ISettingsRepository>();
            AppSettings? initialSettings = null;
            try
            {
                initialSettings = settingsRepository.LoadAsync().GetAwaiter().GetResult();
                RequestedThemeVariant = initialSettings.IsDarkTheme ? ThemeVariant.Dark : ThemeVariant.Light;
            }
            catch
            {
                // Fall back to default theme; LoadLibraryAsync will surface any DB error.
            }

            var viewModel = _services.GetRequiredService<MainViewModel>();
            if (initialSettings is not null)
                viewModel.ApplyLoadedSettings(initialSettings);

            desktop.MainWindow = new MainWindow
            {
                DataContext = viewModel,
            };
            desktop.Exit += OnDesktopExit;
            _ = viewModel.LoadLibraryAsync();
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void OnDesktopExit(object? sender, ControlledApplicationLifetimeExitEventArgs e)
    {
        if (_services is null)
            return;

        var services = _services;
        _services = null;
        try
        {
            services.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
        catch
        {
            // Ignore shutdown errors when the host process is already exiting.
        }
    }
}