using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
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
        serviceCollection.AddSingleton<IUpdateService>(_ => new UpdateService());
        serviceCollection.AddTransient<MainViewModel>();
        _services = serviceCollection.BuildServiceProvider();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow
            {
                DataContext = _services.GetRequiredService<MainViewModel>(),
            };
            desktop.Exit += OnDesktopExit;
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