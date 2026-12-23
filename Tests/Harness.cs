using DiskSpaceTracker.Composition;
using DiskSpaceTracker.Models;
using DiskSpaceTracker.Models.Presets;
using DiskSpaceTracker.Services;
using DiskSpaceTracker.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace DiskSpaceTracker.Tests;

/// <summary>
/// The application as it is composed, without its windows, over a drive, a clock and dialogs that the tests
/// command. They check the triggers themselves: no timer runs.
/// </summary>
internal sealed class Harness
{
    public readonly FakeClock Clock = new();
    public readonly StubDrives Drives = new();
    public readonly StubClipboard Clipboard = new();
    public readonly StubDialogs Dialogs = new();
    public readonly StubStore Store;

    public readonly LogsViewModel Logs;
    public readonly MainWindowViewModel Main;
    public readonly AutomationPanelViewModel Panel;
    public readonly PresetSelectorViewModel Presets;
    public readonly AutomationEngine Engine;

    public Harness(IExecuteLauncher? launcher = null, StubStore? store = null, IFileSystemConditionService? files = null)
    {
        Store = store ?? new StubStore();
        // The last registration of a service is the one used.
        var services = new ServiceCollection().AddAppServices()
            .AddSingleton<TimeProvider>(Clock)
            .AddSingleton<IDriveService>(Drives)
            .AddSingleton<IDiskPerformanceService>(new StubDisk())
            .AddSingleton<IClipboardService>(Clipboard)
            .AddSingleton<IDialogService>(Dialogs)
            .AddSingleton<INotificationSoundService>(new StubSound())
            .AddSingleton<IPresetStore>(Store)
            .AddSingleton<ILogService, LockedLog>();
        if (launcher is not null) services.AddSingleton(launcher);
        if (files is not null) services.AddSingleton(files);

        var provider = services.BuildServiceProvider();
        Logs = provider.GetRequiredService<LogsViewModel>();
        Main = provider.GetRequiredService<MainWindowViewModel>();
        Panel = Main.Automation;
        Presets = Panel.Presets;
        Engine = provider.GetRequiredService<AutomationEngine>();
    }

    /// <summary>Check every live trigger, to the end of the check.</summary>
    public async Task TickAsync(int times = 1)
    {
        for (var i = 0; i < times; i++)
        {
            await Engine.CheckDueTriggersAsync(all: true);
            await Engine.ChecksUnderWay;
        }
    }

    /// <summary>Let the engine run by itself for that long, a pulse every quarter of a second.</summary>
    public async Task RunAsync(double seconds)
    {
        for (var left = seconds; left > 0; left -= 0.25)
        {
            Clock.Advance(0.25);
            await Engine.CheckDueTriggersAsync();
            await Engine.ChecksUnderWay;
        }
    }

    public IEnumerable<LogEntry> Errors => Logs.Entries.Where(static entry => entry.Mode == LogMode.Error);

    /// <summary>The application writes its log on the UI thread; here a check resumes on any thread.</summary>
    private sealed class LockedLog(LogsViewModel logs, TimeProvider clock) : ILogService
    {
        private readonly LogService _log = new(logs, clock);

        public void Log(LogMode mode, string message, DriveSnapshot? snapshot = null)
        {
            lock (_log) _log.Log(mode, message, snapshot);
        }
    }

    private sealed class StubDisk : IDiskPerformanceService
    {
        public void Start(string drive) { }
        public DiskThroughputSample Sample() => new(3 * 1024 * 1024, 0);
    }

    private sealed class StubSound : INotificationSoundService
    {
        public void PlayNotification() { }
    }
}

internal sealed class FakeClock : TimeProvider
{
    private long _now = 1;

    public override long GetTimestamp() => Interlocked.Read(ref _now);
    public override DateTimeOffset GetUtcNow() => new DateTimeOffset(2026, 12, 23, 14, 0, 0, TimeSpan.Zero) + GetElapsedTime(1);
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

    public void Advance(double seconds) => Interlocked.Add(ref _now, (long)(seconds * TimestampFrequency));
}

internal sealed class StubDrives : IDriveService
{
    public IReadOnlyList<DriveItem> Items = [new DriveItem("C:", "Local Disk")];
    public double? FreeMb = 100_000;

    public IReadOnlyList<DriveItem> GetFixedDrives() => Items;
    public double? GetFreeSpaceMb(string drive) => FreeMb;
}

internal sealed class StubClipboard : IClipboardService
{
    public string? Text;

    public Task SetTextAsync(string text)
    {
        Text = text;
        return Task.CompletedTask;
    }
}

internal sealed class StubDialogs : IDialogService
{
    public readonly List<string> Messages = [];
    public string? Picked, Report;

    public Task<string?> PickFileAsync() => Task.FromResult(Picked);
    public Task<string?> PickProcessAsync() => Task.FromResult(Picked);

    public Task ShowMessageAsync(string title, string message)
    {
        Messages.Add(message);
        return Task.CompletedTask;
    }

    public Task ShowReportAsync(string content)
    {
        Report = content;
        return Task.CompletedTask;
    }
}

internal sealed class StubStore : IPresetStore
{
    private PresetData _data = new();
    public bool LoadFails, SaveFails;
    public int Saves;

    public PresetData Load() => LoadFails ? throw new IOException("locked") : _data;

    public void Save(PresetData data)
    {
        if (SaveFails) throw new UnauthorizedAccessException("read-only");
        Saves++;
        _data = data;
    }
}
