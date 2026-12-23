using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using DiskSpaceTracker.Composition;
using DiskSpaceTracker.Services;
using DiskSpaceTracker.ViewModels;
using DiskSpaceTracker.Views;
using Microsoft.Extensions.DependencyInjection;

namespace DiskSpaceTracker;

/// <summary>Builds the services, the view-models and the main window.</summary>
public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var services = new ServiceCollection().AddAppServices().BuildServiceProvider();
            desktop.MainWindow = new MainWindow { DataContext = services.GetRequiredService<MainWindowViewModel>() };
            // Once created, the engine works by itself.
            services.GetRequiredService<AutomationEngine>();
            desktop.ShutdownRequested += (_, _) => services.Dispose();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
