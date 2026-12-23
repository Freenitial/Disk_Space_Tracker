using DiskSpaceTracker.Models;
using DiskSpaceTracker.Services;
using DiskSpaceTracker.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace DiskSpaceTracker.Composition;

/// <summary>What the application is made of, each part created once.</summary>
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddAppServices(this IServiceCollection services) => services
        // The services
        .AddSingleton(TimeProvider.System)
        .AddSingleton<IDriveService, DriveService>()
        .AddSingleton<IDiskPerformanceService, DiskPerformanceService>()
        .AddSingleton<IFileSystemConditionService, FileSystemConditionService>()
        .AddSingleton<IRegistryConditionService, RegistryConditionService>()
        .AddSingleton<IProcessConditionService, ProcessConditionService>()
        .AddSingleton<ITextFileAnalyzer, TextFileAnalyzer>()
        .AddSingleton<IExecuteLauncher, ExecuteLauncher>()
        .AddSingleton<IPresetStore, JsonPresetStore>()
        .AddSingleton<INotificationSoundService, WindowsNotificationSoundService>()
        .AddSingleton<IClipboardService, ClipboardService>()
        .AddSingleton<IDialogService, DialogService>()
        .AddSingleton<ILogService, LogService>()

        // The view-models of the main window
        .AddSingleton<LogsViewModel>()
        .AddSingleton<UnitConverterViewModel>()
        .AddSingleton<IReadOnlyList<AutomationTabViewModel>>(static provider =>
            [.. Enum.GetValues<AutomationTriggerKind>().Select(kind => new AutomationTabViewModel(kind, provider.GetRequiredService<IDialogService>()))])
        .AddSingleton<PresetSelectorViewModel>()
        .AddSingleton<AutomationPanelViewModel>()
        .AddSingleton<MainWindowViewModel>()

        // What drives them
        .AddSingleton<AutomationEngine>();
}
