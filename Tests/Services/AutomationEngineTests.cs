using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.Versioning;
using System.Threading;
using System.Threading.Tasks;
using DiskSpaceTracker.Models;
using DiskSpaceTracker.Models.Presets;
using DiskSpaceTracker.Services;
using DiskSpaceTracker.ViewModels;
using DiskSpaceTracker.ViewModels.Conditions;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace DiskSpaceTracker.Tests.Services;

/// <summary>
/// The real automation engine and main view-model with stub services; the tests tick the engine
/// themselves (<see cref="AutomationEngine.TickAsync"/>), so no timer runs.
/// </summary>
[SupportedOSPlatform("windows")]
public class AutomationEngineTests
{
    private sealed class Harness
    {
        public readonly LogsViewModel Logs = new();
        public readonly AutomationEngine Engine;
        public readonly MainWindowViewModel Main;
        public readonly AutomationPanelViewModel Panel;
        public readonly PresetSelectorViewModel Presets;
        public readonly StubStore Store;
        public readonly StubDialogs Dialogs = new();

        public Harness(IExecuteLauncher? launcher = null, StubStore? store = null)
        {
            var log = new DirectLog();
            log.Bind(Logs);
            var dialogs = Dialogs;
            Store = store ?? new StubStore();
            Engine = new AutomationEngine(log, new StubSound(),
                launcher ?? new ExecuteLauncher(NullLogger<ExecuteLauncher>.Instance),
                new TextFileAnalyzer(), new FileSystemConditionService(),
                new RegistryConditionService(NullLogger<RegistryConditionService>.Instance),
                new ProcessConditionService(), NullLogger<AutomationEngine>.Instance);

            var tabs = Enum.GetValues<AutomationTriggerKind>().Select(kind => new AutomationTabViewModel(kind,
                new ConditionsCollectionViewModel(new WaitTimeConditionViewModel(), new ExecuteConditionViewModel(dialogs),
                    new FileExistConditionViewModel(dialogs), new FileLockedConditionViewModel(dialogs),
                    new ProcessExistConditionViewModel(dialogs), new RegistryConditionViewModel(),
                    new TextFileConditionViewModel(dialogs)),
                new AfterActionsViewModel(kind), Engine)).ToList();
            Presets = new PresetSelectorViewModel(Store, dialogs);
            Panel = new AutomationPanelViewModel(tabs, Presets, Logs);
            Presets.BindPanel(Panel);
            Main = new MainWindowViewModel(new StubDrives(), new StubDisk(), new StubClipboard(), dialogs, log, Engine,
                Panel, Logs, new UnitConverterViewModel());
            Engine.Bind(Main);
        }

        public async Task TickAsync(int times = 1)
        {
            for (int i = 0; i < times; i++) await Engine.TickAsync();
        }

        public IEnumerable<LogEntry> Errors => Logs.Entries.Where(static e => e.Mode == "Error");
    }

    // A trigger that fired (and disarmed itself) fires again once armed again: its latch does not
    // survive the re-arming, even though the timer stopped meanwhile.
    [Fact]
    public async Task ReArmedTrigger_FiresAgain()
    {
        var h = new Harness();
        var start = h.Panel.StartTab;
        start.IsActive = true;
        await h.TickAsync();
        h.Main.RunStateValue.Should().Be(RunState.Started);
        start.IsActive.Should().BeFalse("without Loop it disarms itself");

        h.Main.ResetTracking();
        start.IsActive = true;
        await h.TickAsync();
        h.Main.RunStateValue.Should().Be(RunState.Started);
    }

    // Disarmed during its wait and armed again later, the wait starts over instead of being over.
    [Fact]
    public async Task WaitTime_StartsOver_WhenTheTriggerIsArmedAgain()
    {
        var h = new Harness();
        h.Main.StartTracking();
        var pause = h.Panel.PauseTab;
        pause.Conditions.WaitTime.IsEnabled = true;
        pause.Conditions.WaitTime.Time = "1";
        pause.IsActive = true;
        await h.TickAsync();
        pause.IsActive = false;
        pause.Conditions.WaitTime.Countdown.Should().BeEmpty("a disarmed trigger shows no countdown");

        Thread.Sleep(1300);
        pause.IsActive = true;
        await h.TickAsync();
        h.Main.RunStateValue.Should().Be(RunState.Started, "the 1 s wait counts from the new arming");

        Thread.Sleep(1100);
        await h.TickAsync();
        h.Main.RunStateValue.Should().Be(RunState.Paused);
    }

    // A command that cannot start is tried once and logged once, with the reason; it is tried
    // again when its line changes.
    [Fact]
    public async Task FailedLaunch_IsTriedOnce_AndLoggedWithItsReason()
    {
        var launcher = new FailingLauncher();
        var h = new Harness(launcher);
        h.Main.StartTracking();
        var pause = h.Panel.PauseTab;
        pause.Conditions.Execute.IsEnabled = true;
        pause.Conditions.Execute.Path = @"C:\Tools\setup.exe";
        pause.IsActive = true;

        await h.TickAsync(50);
        launcher.Launches.Should().Be(1);
        h.Errors.Should().ContainSingle().Which.Message.Should().Contain("simulated failure");
        h.Main.RunStateValue.Should().Be(RunState.Started);

        pause.Conditions.Execute.Path = @"C:\Tools\setup2.exe";
        await h.TickAsync();
        launcher.Launches.Should().Be(2);
    }

    // An Execute line left empty is false, launches nothing and logs nothing.
    [Fact]
    public async Task EmptyExecuteLine_IsFalse_WithoutAnError()
    {
        var launcher = new FailingLauncher();
        var h = new Harness(launcher);
        h.Main.StartTracking();
        var pause = h.Panel.PauseTab;
        pause.Conditions.Execute.IsEnabled = true;
        pause.Conditions.Execute.Path = "  ";
        pause.IsActive = true;

        await h.TickAsync(3);
        launcher.Launches.Should().Be(0);
        h.Errors.Should().BeEmpty();
        h.Main.RunStateValue.Should().Be(RunState.Started);
    }

    // A file the shell opened in a program already running: nothing to wait for, the condition is met.
    [Fact]
    public async Task LaunchWithoutAProcess_SatisfiesTheCondition()
    {
        var h = new Harness(new ShellOnlyLauncher());
        h.Main.StartTracking();
        var pause = h.Panel.PauseTab;
        pause.Conditions.Execute.IsEnabled = true;
        pause.Conditions.Execute.Path = @"C:\Docs\report.pdf";
        pause.IsActive = true;

        await h.TickAsync();
        await h.TickAsync();
        h.Main.RunStateValue.Should().Be(RunState.Paused);
        h.Errors.Should().BeEmpty();
    }

    // A command that ended while its trigger was disarmed runs again when the trigger is armed again,
    // instead of the trigger firing at once on that unseen end.
    [Fact]
    public async Task ReArmed_AfterItsCommandEndedUnseen_RunsTheCommandAgain()
    {
        var launcher = new ControlledLauncher();
        var h = new Harness(launcher);
        h.Main.StartTracking();
        var pause = h.Panel.PauseTab;
        pause.Conditions.Execute.IsEnabled = true;
        pause.Conditions.Execute.Path = "job /old";
        pause.IsActive = true;
        await h.TickAsync();
        launcher.Launches.Should().Be(1);

        pause.IsActive = false;
        pause.Conditions.Execute.Path = "job /new";
        launcher.Running = false;
        pause.IsActive = true;
        launcher.Running = true;
        await h.TickAsync();
        launcher.Launches.Should().Be(2);
        h.Main.RunStateValue.Should().Be(RunState.Started, "the trigger waits for the new run");
    }

    // A state left and come back to between two ticks (Pause then Resume by hand) starts the wait over.
    [Fact]
    public async Task WaitTime_StartsOver_WhenTheStateLeavesAndComesBackBetweenTicks()
    {
        var h = new Harness();
        h.Main.StartTracking();
        var pause = h.Panel.PauseTab;
        pause.Conditions.WaitTime.IsEnabled = true;
        pause.Conditions.WaitTime.Time = "1";
        pause.IsActive = true;
        await h.TickAsync();

        Thread.Sleep(1200);
        h.Main.PauseTracking();
        h.Main.ResumeTracking();
        await h.TickAsync();
        h.Main.RunStateValue.Should().Be(RunState.Started, "the wait counts from the resume");

        Thread.Sleep(1100);
        await h.TickAsync();
        h.Main.RunStateValue.Should().Be(RunState.Paused);
    }

    // A trigger's own action does not restart it: Reset + Restart + Loop with Any (or) and a condition
    // that stays true fires once, then waits for its conditions to turn false (its latch).
    [Fact]
    public async Task OwnAction_DoesNotRestartTheTrigger()
    {
        var h = new Harness();
        h.Main.StartTracking();
        var reset = h.Panel.ResetTab;
        reset.AllConditions = false;
        reset.AfterActions.Loop = true;
        reset.AfterActions.Restart = true;
        reset.Conditions.WaitTime.IsEnabled = true;
        reset.Conditions.WaitTime.Time = "3600";
        reset.Conditions.FileExist.IsEnabled = true;
        reset.Conditions.FileExist.Path = Environment.SystemDirectory;
        reset.IsActive = true;
        var resets = 0;
        h.Main.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainWindowViewModel.RunStateValue) && h.Main.RunStateValue == RunState.Reset) resets++;
        };

        await h.TickAsync(4);
        resets.Should().Be(1);
        h.Main.RunStateValue.Should().Be(RunState.Started);
    }

    // Any (or) + Loop + Wait time with another condition that stays true: each end of the wait fires
    // again (the latch held by the other condition does not block it for good).
    [Fact]
    public async Task AnyLoopWaitTime_FiresAgainAtEachEndOfTheWait()
    {
        var h = new Harness();
        h.Main.StartTracking();
        var reset = h.Panel.ResetTab;
        reset.AllConditions = false;
        reset.AfterActions.Loop = true;
        reset.AfterActions.Restart = true;
        reset.Conditions.WaitTime.IsEnabled = true;
        reset.Conditions.WaitTime.Time = "1";
        reset.Conditions.FileExist.IsEnabled = true;
        reset.Conditions.FileExist.Path = Environment.SystemDirectory;
        reset.IsActive = true;
        var resets = 0;
        h.Main.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainWindowViewModel.RunStateValue) && h.Main.RunStateValue == RunState.Reset) resets++;
        };

        await h.TickAsync(2);
        resets.Should().Be(1, "the file fires it once, then holds the latch");
        Thread.Sleep(1150);
        await h.TickAsync();
        resets.Should().Be(2, "the end of the wait fires it again");
        await h.TickAsync();
        resets.Should().Be(2, "the wait started over");
    }

    // A command still running whose line changed while the trigger was disarmed is no longer waited
    // for: the new line runs when the trigger is armed again.
    [Fact]
    public async Task ReArmed_WithAChangedCommandLine_RunsTheNewLine()
    {
        var launcher = new ControlledLauncher();
        var h = new Harness(launcher);
        h.Main.StartTracking();
        var pause = h.Panel.PauseTab;
        pause.Conditions.Execute.IsEnabled = true;
        pause.Conditions.Execute.Path = "job /old";
        pause.IsActive = true;
        await h.TickAsync();
        launcher.Launches.Should().Be(1);

        pause.IsActive = false;
        pause.Conditions.Execute.Path = "job /new";
        pause.IsActive = true;
        await h.TickAsync();
        launcher.Launches.Should().Be(2);
        h.Main.RunStateValue.Should().Be(RunState.Started, "the trigger waits for the new run");

        // Armed again with the same line: the running command is still the one asked for.
        pause.IsActive = false;
        pause.IsActive = true;
        await h.TickAsync();
        launcher.Launches.Should().Be(2);
    }

    // Disarmed during a slow launch (a UAC prompt), its line changed and armed again: the command
    // launched meanwhile is no longer the one asked for, and the new line runs.
    [Fact]
    public async Task ReArmed_WithANewLine_DuringALaunch_RunsTheNewLine()
    {
        var launcher = new BlockingLauncher();
        var h = new Harness(launcher);
        h.Main.StartTracking();
        var pause = h.Panel.PauseTab;
        pause.Conditions.Execute.IsEnabled = true;
        pause.Conditions.Execute.Path = "job /old";
        pause.IsActive = true;
        var tick = h.Engine.TickAsync();
        launcher.Entered.Wait(TimeSpan.FromSeconds(10)).Should().BeTrue();
        pause.IsActive = false;
        pause.Conditions.Execute.Path = "job /new";
        pause.IsActive = true;
        launcher.Release.Set();
        await tick;

        await h.TickAsync();
        launcher.Payloads.Should().Equal("job /old", "job /new");
        h.Logs.Entries.Should().Contain(static e => e.Message == "Execute no longer waited for: job /old (the command changed)");
    }

    // A launch that throws is a failure like any other: logged, tried once, the condition false.
    [Fact]
    public async Task LaunchThatThrows_IsAFailure()
    {
        var launcher = new ThrowingLauncher();
        var h = new Harness(launcher);
        h.Main.StartTracking();
        var pause = h.Panel.PauseTab;
        pause.Conditions.Execute.IsEnabled = true;
        pause.Conditions.Execute.Path = "job";
        pause.IsActive = true;

        await h.TickAsync(3);
        launcher.Launches.Should().Be(1);
        h.Main.RunStateValue.Should().Be(RunState.Started);
        h.Errors.Should().ContainSingle().Which.Message.Should().Be("Execute launch failed: job: simulated crash");
    }

    // The countdown shows a wait that is over (the trigger then waits for its other conditions) and
    // a time that cannot be read; nothing for an empty box.
    [Fact]
    public async Task Countdown_ShowsTheEndOfTheWait_AndAnUnreadableTime()
    {
        var h = new Harness();
        h.Main.StartTracking();
        var pause = h.Panel.PauseTab;
        var wait = pause.Conditions.WaitTime;
        wait.IsEnabled = true;
        wait.Time = "0";
        pause.Conditions.FileExist.IsEnabled = true;
        pause.Conditions.FileExist.Path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        pause.IsActive = true;

        await h.TickAsync();
        wait.Countdown.Should().Be("00:00:00");
        h.Main.RunStateValue.Should().Be(RunState.Started);
        wait.Time = "abc";
        await h.TickAsync();
        wait.Countdown.Should().Be("invalid");
        wait.Time = "";
        await h.TickAsync();
        wait.Countdown.Should().BeEmpty();
    }

    // Loop with a wait of zero loops like Loop without a wait: it fires at every check while its other
    // conditions hold, with All (and) as with Any (or).
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LoopWithAWaitOfZero_FiresAtEveryCheck(bool all)
    {
        var h = new Harness();
        h.Main.StartTracking();
        var reset = h.Panel.ResetTab;
        reset.AllConditions = all;
        reset.AfterActions.Loop = true;
        reset.AfterActions.Restart = true;
        reset.Conditions.WaitTime.IsEnabled = true;
        reset.Conditions.WaitTime.Time = "0";
        reset.Conditions.FileExist.IsEnabled = true;
        reset.Conditions.FileExist.Path = Environment.SystemDirectory;
        reset.IsActive = true;
        var resets = CountResets(h);

        await h.TickAsync(3);
        resets().Should().Be(3);
    }

    // A looping trigger's wait starts over when it fires: a cycle lasts the wait, not the wait and a check.
    [Fact]
    public async Task LoopWaitTime_ACycleLastsTheWait()
    {
        var h = new Harness();
        h.Main.StartTracking();
        var reset = h.Panel.ResetTab;
        reset.AfterActions.Loop = true;
        reset.AfterActions.Restart = true;
        reset.Conditions.WaitTime.IsEnabled = true;
        reset.Conditions.WaitTime.Time = "1";
        reset.IsActive = true;
        var resets = CountResets(h);

        await h.TickAsync();
        Thread.Sleep(1100);
        await h.TickAsync();
        resets().Should().Be(1);
        Thread.Sleep(1100);
        await h.TickAsync();
        resets().Should().Be(2, "the wait started over at the firing");
    }

    // A list that cannot be read again leaves no stale "Overwrite" in the name editor.
    [Fact]
    public void FailedReload_UpdatesTheSaveButton()
    {
        var store = new StubStore();
        var data = new PresetData();
        data.Items["mine"] = new PresetEntry();
        store.Save(data);
        var h = new Harness(store: store);
        h.Presets.BeginSaveCommand.Execute(null);
        h.Presets.NewName = "MINE";
        h.Presets.SaveLabel.Should().Be("Overwrite");

        store.LoadFails = true;
        var changed = new List<string?>();
        h.Presets.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        h.Presets.Reload();
        changed.Should().Contain(nameof(PresetSelectorViewModel.SaveLabel));
        h.Presets.SaveLabel.Should().Be("Save");
    }

    private static Func<int> CountResets(Harness h)
    {
        var resets = 0;
        h.Main.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainWindowViewModel.RunStateValue) && h.Main.RunStateValue == RunState.Reset) resets++;
        };
        return () => resets;
    }

    // A looping trigger that fired at the end of a slow check (a launch waiting for a UAC prompt) waits
    // its whole wait again: the start of that check does not eat into it.
    [Fact]
    public async Task LoopWaitTime_AfterASlowCheck_WaitsTheWholeWait()
    {
        var launcher = new BlockingLauncher();
        var h = new Harness(launcher);
        h.Main.StartTracking();
        var reset = h.Panel.ResetTab;
        reset.AllConditions = false;
        reset.AfterActions.Loop = true;
        reset.AfterActions.Restart = true;
        reset.Conditions.WaitTime.IsEnabled = true;
        reset.Conditions.WaitTime.Time = "2";
        reset.Conditions.FileExist.IsEnabled = true;
        reset.Conditions.FileExist.Path = Environment.SystemDirectory;
        reset.Conditions.Execute.IsEnabled = true;
        reset.Conditions.Execute.Path = "job";
        reset.IsActive = true;
        var resets = CountResets(h);

        var tick = h.Engine.TickAsync();
        launcher.Entered.Wait(TimeSpan.FromSeconds(10)).Should().BeTrue();
        Thread.Sleep(1200);
        launcher.Release.Set();
        await tick;
        resets().Should().Be(1, "the file fires it");
        Thread.Sleep(1100);
        await h.TickAsync();
        resets().Should().Be(1, "the 2 s wait counts from the firing, not from the start of the slow check");
        Thread.Sleep(1000);
        await h.TickAsync();
        resets().Should().Be(2);
    }

    // Applying a preset starts every trigger it arms afresh, one already armed too.
    [Fact]
    public async Task ApplyingAPreset_StartsAnArmedTriggerAfresh()
    {
        var h = new Harness();
        h.Main.StartTracking();
        var pause = h.Panel.PauseTab;
        pause.Conditions.WaitTime.IsEnabled = true;
        pause.Conditions.WaitTime.Time = "3600";
        pause.IsActive = true;
        await h.TickAsync();
        Thread.Sleep(1200);

        var data = new PresetData();
        data.Items["quick"] = new PresetEntry
        {
            Toggles = { Pause = true },
            Tabs = { ["Pause (if started)"] = new PresetTabData { Conditions = { WaitTime = { Enabled = true, Time = "1" } } } },
        };
        h.Store.Save(data);
        await h.Presets.ApplyAsync("quick");
        await h.TickAsync();
        h.Main.RunStateValue.Should().Be(RunState.Started, "the 1 s wait counts from the preset, not from the earlier arming");
    }

    // presets.json that cannot be read: nothing is saved over it, and the user is told.
    [Fact]
    public async Task UnreadablePresets_AreNotOverwritten()
    {
        var store = new StubStore { LoadFails = true };
        var h = new Harness(store: store);
        h.Presets.BeginSaveCommand.Execute(null);
        h.Presets.NewName = "mine";

        await h.Presets.ConfirmSaveCommand.ExecuteAsync(null);
        await h.Presets.DeleteAsync("other");
        await h.Presets.ApplyAsync("other");

        store.Saves.Should().Be(0);
        h.Dialogs.Messages.Should().HaveCount(3).And.OnlyContain(static m => m.Contains("presets.json could not be read"));
    }

    // An automatic reset reports the time up to the reset, not up to the last second's refresh.
    [Fact]
    public void AutomaticReset_ReportsTheTimeUpToTheReset()
    {
        var h = new Harness();
        h.Main.StartTracking();
        Thread.Sleep(1100);
        h.Main.ResetTracking(fromAutomation: true);
        h.Logs.Entries.First(static e => e.Message == "Reset performed").Snapshot!.Elapsed.Should().Be("00:00:01");
    }

    private sealed class ControlledLauncher : IExecuteLauncher
    {
        public int Launches;
        public bool Running = true;
        public Process? Launch(string payload, out string? error) { Launches++; error = null; return Process.GetCurrentProcess(); }
        public bool IsRunning(Process? process) => process is not null && Running;
    }

    // Blocks in Launch (a UAC prompt) until released.
    private sealed class BlockingLauncher : IExecuteLauncher
    {
        public readonly List<string> Payloads = new();
        public readonly ManualResetEventSlim Entered = new(), Release = new();
        public Process? Launch(string payload, out string? error)
        {
            lock (Payloads) Payloads.Add(payload);
            Entered.Set();
            Release.Wait(TimeSpan.FromSeconds(10));
            error = null;
            return Process.GetCurrentProcess();
        }
        public bool IsRunning(Process? process) => process is not null;
    }

    private sealed class ThrowingLauncher : IExecuteLauncher
    {
        public int Launches;
        public Process? Launch(string payload, out string? error) { Launches++; throw new InvalidOperationException("simulated crash"); }
        public bool IsRunning(Process? process) => false;
    }

    private sealed class FailingLauncher : IExecuteLauncher
    {
        public int Launches;
        public Process? Launch(string payload, out string? error) { Launches++; error = "simulated failure"; return null; }
        public bool IsRunning(Process? process) => false;
    }

    private sealed class ShellOnlyLauncher : IExecuteLauncher
    {
        public Process? Launch(string payload, out string? error) { error = null; return null; }
        public bool IsRunning(Process? process) => false;
    }

    // The engine resumes its tick on the UI thread in the application; here a tick resumes on any
    // thread, so the log is written at once instead of being posted to a dispatcher no test runs.
    private sealed class DirectLog : ILogService
    {
        private readonly object _gate = new();
        private LogsViewModel? _logs;
        public void Bind(LogsViewModel viewModel) => _logs = viewModel;
        public void Log(string mode, string message, DriveSnapshot? snapshot = null)
        {
            lock (_gate) _logs?.Append(new LogEntry(DateTimeOffset.Now, mode, message, snapshot));
        }
    }

    private sealed class StubDialogs : IDialogService
    {
        public readonly List<string> Messages = new();
        public Task<string?> PickFileOrFolderAsync(string title = "") => Task.FromResult<string?>(null);
        public Task<string?> PickProcessAsync() => Task.FromResult<string?>(null);
        public Task ShowMessageAsync(string title, string message) { Messages.Add(message); return Task.CompletedTask; }
        public Task ShowReportAsync(string content) => Task.CompletedTask;
    }

    private sealed class StubDrives : IDriveService
    {
        public IReadOnlyList<DriveItem> GetFixedDrives() => new[] { new DriveItem("C:", "Local Disk") };
        public double? GetFreeSpaceMb(string driveLetter) => 100_000;
    }

    private sealed class StubDisk : IDiskPerformanceService
    {
        public bool Bind(string driveLetter) => true;
        public DiskThroughputSample Sample() => default;
        public void Restart() { }
        public void Dispose() { }
    }

    private sealed class StubClipboard : IClipboardService
    {
        public Task SetTextAsync(string text) => Task.CompletedTask;
    }

    private sealed class StubSound : INotificationSoundService
    {
        public void PlayNotification() { }
    }

    private sealed class StubStore : IPresetStore
    {
        private PresetData _data = new();
        public bool LoadFails;
        public int Saves;
        public PresetData Load() => LoadFails ? throw new IOException("locked") : _data;
        public void Save(PresetData data) { Saves++; _data = data; }
    }
}
