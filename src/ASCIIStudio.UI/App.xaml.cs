using System.Windows;
using System.Windows.Threading;
using ASCIIStudio.Converters;
using ASCIIStudio.Core.Services;
using ASCIIStudio.UI.Services;
using ASCIIStudio.UI.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace ASCIIStudio.UI;

public partial class App : Application
{
    private ServiceProvider? _serviceProvider;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += OnDispatcherUnhandledException;

        var services = new ServiceCollection();
        ConfigureServices(services);
        _serviceProvider = services.BuildServiceProvider();

        var mainWindow = _serviceProvider.GetRequiredService<MainWindow>();
        MainWindow = mainWindow;
        mainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _serviceProvider?.GetService<AnimatedWallpaperService>()?.Dispose();
        (_serviceProvider?.GetService<IThemeManager>() as IDisposable)?.Dispose();
        _serviceProvider?.Dispose();
        base.OnExit(e);
    }

    private static void ConfigureServices(IServiceCollection services)
    {
        // Core services
        services.AddSingleton<ISettingsService, JsonSettingsService>();
        services.AddSingleton<AsciiExporter>();

        // Converter services
        services.AddSingleton<ImageToAsciiConverter>();
        services.AddSingleton<AsciiPngRenderer>();
        services.AddSingleton<QrAsciiGenerator>();
        services.AddSingleton<WallpaperService>();

        // UI services
        services.AddSingleton(LocalizationService.Instance);
        services.AddSingleton<IThemeManager, ThemeManager>();
        services.AddSingleton<IFileDialogService, WpfFileDialogService>();
        services.AddSingleton<IAsciiDialogService, AsciiDialogService>();
        services.AddSingleton<ExportHelperService>();
        services.AddSingleton<AnimatedWallpaperService>();

        // ViewModels
        services.AddSingleton<ImageToAsciiViewModel>();
        services.AddSingleton<WallpaperViewModel>();
        services.AddSingleton<AsciiEditorViewModel>();
        services.AddSingleton<QrAsciiViewModel>();
        services.AddSingleton<AboutViewModel>();
        services.AddSingleton<MainViewModel>();

        // Main Window
        services.AddSingleton<MainWindow>();
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        var dialogService = _serviceProvider?.GetService<IAsciiDialogService>() ?? new AsciiDialogService();
        dialogService.ShowError("ASCII Playground", e.Exception.Message);
    }
}
