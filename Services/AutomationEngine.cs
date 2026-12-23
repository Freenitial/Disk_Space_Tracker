using System.Diagnostics;
using Avalonia.Threading;
using DiskSpaceTracker.Helpers;
using DiskSpaceTracker.Models;
using DiskSpaceTracker.ViewModels;
using DiskSpaceTracker.ViewModels.Conditions;

namespace DiskSpaceTracker.Services;

/// <summary>
/// The automation engine: it follows the main view-model and its four triggers, and acts on the session. A
/// trigger is live while it is armed and its gate is open (the state of the session is the one it applies
/// to). A live trigger is checked every two seconds, and at once when its gate opens, when its Wait time
/// ends or when its command exits. It fires when its conditions become true: a latch keeps it from firing
/// again while they stay true.
/// <para>
/// Everything happens on the UI thread, except what can block: files, processes, the registry and the
/// start of a command are read by a task, one trigger after the other in the order of the tabs. A check
/// that lasts goes on by itself, and only its own trigger waits for it.
/// </para>
/// </summary>
public sealed class AutomationEngine : IDisposable
{
    /// <summary>Time between two checks, and how long the fields of an armed trigger are left alone
    /// before they are checked: a text half typed is not.</summary>
    private static readonly TimeSpan CheckPeriod = TimeSpan.FromSeconds(2);

    /// <summary>Time between two looks at the clock and at the commands under way.</summary>
    private static readonly TimeSpan PulsePeriod = TimeSpan.FromMilliseconds(250);

    /// <summary>How long the triggers that follow wait for a check.</summary>
    private static readonly TimeSpan SlowCheck = TimeSpan.FromMilliseconds(250);

    /// <summary>A looping wait starts over from its own end when it is seen this soon after it, so that
    /// cycles last the wait without drifting; from now otherwise.</summary>
    private static readonly TimeSpan Seamless = TimeSpan.FromSeconds(1);

    private readonly MainWindowViewModel _main;
    private readonly ILogService _log;
    private readonly INotificationSoundService _sound;
    private readonly IExecuteLauncher _launcher;
    private readonly ITextFileAnalyzer _textAnalyzer;
    private readonly IFileSystemConditionService _files;
    private readonly IRegistryConditionService _registry;
    private readonly IProcessConditionService _processes;
    private readonly TimeProvider _clock;
    private readonly DispatcherTimer _timer;
    private readonly Trigger[] _triggers;
    private bool _disposed;

    /// <summary>When the triggers were last checked together.</summary>
    private long _lastRound;

    /// <summary>Whether the due triggers are being checked, one after the other.</summary>
    private bool _checking;

    /// <summary>The trigger whose action runs: the state it changes does not start it afresh (Loop and
    /// its latch decide what follows).</summary>
    private Trigger? _firing;

    public AutomationEngine(
        MainWindowViewModel main,
        ILogService log,
        INotificationSoundService sound,
        IExecuteLauncher launcher,
        ITextFileAnalyzer textAnalyzer,
        IFileSystemConditionService files,
        IRegistryConditionService registry,
        IProcessConditionService processes,
        TimeProvider clock)
    {
        _main = main;
        _log = log;
        _sound = sound;
        _launcher = launcher;
        _textAnalyzer = textAnalyzer;
        _files = files;
        _registry = registry;
        _processes = processes;
        _clock = clock;

        // Not the constructor that takes the handler: it starts the timer.
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = PulsePeriod };
        _timer.Tick += OnPulse;

        _triggers = main.Automation.Tabs.Select(static tab => new Trigger(tab)).ToArray();
        foreach (var trigger in _triggers)
        {
            trigger.Tab.Toggled += () => OnToggled(trigger);
            trigger.Tab.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(AutomationTabViewModel.AllConditions)) OnEdited(trigger);
            };
            foreach (var condition in trigger.Tab.Conditions.All)
            {
                condition.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName != nameof(WaitTimeConditionViewModel.Countdown)) OnEdited(trigger);
                };
            }
        }
        main.ResetByHand += OnResetByHand;
        main.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainWindowViewModel.State)) OnStateChanged();
        };
    }

    public void Dispose()
    {
        _disposed = true;
        _timer.Stop();
        // The commands go on running: only our handles are closed.
        foreach (var trigger in _triggers) trigger.ForgetCommand();
    }

    // ---- What changes around the engine -------------------------------------------------------------

    /// <summary>A trigger was armed or disarmed, or armed again: it starts afresh.</summary>
    private void OnToggled(Trigger trigger)
    {
        trigger.StartAfresh();
        // Arming a trigger says that its fields are ready.
        trigger.Edited = null;

        // A command still running is still waited for: running it twice would help nobody. One that ended
        // meanwhile, or could not start, runs again. One whose line changed (by hand or by a preset) is no
        // longer the one asked for: it is left running, and the new line runs.
        if (trigger.Command is { } command && _launcher.IsRunning(command))
        {
            if (trigger.CommandLine != trigger.Tab.Conditions.Execute.Path)
            {
                LogNoLongerAwaited(trigger.CommandLine);
                trigger.ForgetCommand();
            }
        }
        else
        {
            trigger.ForgetCommand();
        }

        RefreshWait(trigger);

        if (_triggers.Any(static trigger => trigger.Tab.IsActive)) Start();
        else Stop();
    }

    private void Start()
    {
        if (_timer.IsEnabled) return;
        _log.Log(LogMode.Engine, "Starting automation engine");
        _lastRound = _clock.GetTimestamp();
        _timer.Start();
    }

    private void Stop()
    {
        if (!_timer.IsEnabled) return;
        _timer.Stop();
        _log.Log(LogMode.Engine, "Automation engine stopped");
    }

    /// <summary>The session changed state: the triggers of another state start afresh.</summary>
    private void OnStateChanged()
    {
        foreach (var trigger in _triggers)
        {
            if (trigger == _firing) continue;
            if (trigger.Tab.Kind.IsEligible(_main.State)) trigger.Wake = true;
            else trigger.StartAfresh();
            RefreshWait(trigger);
        }
    }

    /// <summary>The user reset the session: a command that is over may run again.</summary>
    private void OnResetByHand()
    {
        foreach (var trigger in _triggers)
        {
            if (trigger.Command is { } command && _launcher.IsRunning(command)) continue;
            // A check under way has read that the command was over: it must not fire on it.
            if (trigger.CommandIsOver) trigger.Generation++;
            trigger.ForgetCommand();
        }
    }

    /// <summary>A field of a trigger changed: it is checked once left alone for a while.</summary>
    private void OnEdited(Trigger trigger)
    {
        trigger.Edited = _clock.GetTimestamp();
        trigger.Wake = true;
        RefreshWait(trigger);
    }

    // ---- When to check ------------------------------------------------------------------------------

    private async void OnPulse(object? sender, EventArgs e) => await CheckDueTriggersAsync();

    /// <summary>The checks under way, for the tests: a slow one goes on after the pulse that began it.</summary>
    internal Task ChecksUnderWay => Task.WhenAll(_triggers.Select(static trigger => trigger.Check));

    private bool IsLive(Trigger trigger) => !_disposed && trigger.Tab.IsActive && trigger.Tab.Kind.IsEligible(_main.State);

    /// <summary>Whether that long has passed since then (null: never).</summary>
    private bool HasPassed(TimeSpan period, long? since) => since is not { } then || _clock.GetElapsedTime(then) >= period;

    /// <summary>What a pulse does: refresh the countdowns and check the triggers that are due (every live
    /// one with <paramref name="all"/>, for the tests).</summary>
    internal async Task CheckDueTriggersAsync(bool all = false)
    {
        foreach (var trigger in _triggers) RefreshWait(trigger);
        if (_checking) return;

        _checking = true;
        try
        {
            var round = HasPassed(CheckPeriod, _lastRound);
            if (round) _lastRound = _clock.GetTimestamp();
            foreach (var trigger in _triggers.Where(t => IsLive(t) && t.Check.IsCompleted && (all || IsDue(t, round))).ToList())
            {
                // The action of a trigger before it may have disarmed it or closed its gate.
                if (!IsLive(trigger)) continue;
                trigger.Check = CheckAsync(trigger);
                if (!trigger.Check.IsCompleted) await Task.WhenAny(trigger.Check, Task.Delay(SlowCheck));
            }
        }
        catch (Exception ex)
        {
            LogFailure(ex);
        }
        finally
        {
            _checking = false;
        }
    }

    private bool IsDue(Trigger trigger, bool round)
    {
        if (!HasPassed(CheckPeriod, trigger.Edited)) return false;
        return round
            || (trigger.Wake && HasPassed(CheckPeriod, trigger.LastCheck))
            // A wait of zero has no end of its own: it is over whenever the trigger is checked.
            || (!trigger.WaitEndSeen && WaitIsOver(trigger, out var wait) && wait > TimeSpan.Zero)
            || (trigger.Tab.Conditions.Execute.IsEnabled && trigger.Command is { } command && !_launcher.IsRunning(command));
    }

    // ---- One check ----------------------------------------------------------------------------------

    /// <summary>Check a trigger, and fire it if its conditions have become true. Never throws.</summary>
    private async Task CheckAsync(Trigger trigger)
    {
        try
        {
            var generation = trigger.Generation;
            trigger.LastCheck = _clock.GetTimestamp();
            trigger.Wake = false;

            var tab = trigger.Tab;
            var all = tab.AllConditions;
            var waitIsOver = WaitIsOver(trigger, out _);

            // What is known here comes first: when it settles the result, nothing is read.
            var conditions = new List<Func<bool>>();
            var settled = false;
            void Known(bool result)
            {
                conditions.Add(() => result);
                settled |= result != all;
            }

            Launch? launch = null;
            if (tab.Conditions.WaitTime.IsEnabled) Known(waitIsOver);
            if (tab.Conditions.Execute.IsEnabled)
            {
                if (IsCommandOver(trigger) is { } over) Known(over);
                else launch = new Launch(_launcher, tab.Conditions.Execute.Path);
            }
            var known = conditions.Count;
            if (!settled) AddReadings(tab.Conditions, conditions);
            // The command before all: it is started whatever the other conditions say.
            if (launch is not null) conditions.Insert(0, launch.Run);

            var met = conditions.Count == known
                ? ConditionEvaluation.AreMet(all, conditions)
                : await Task.Run(() => ConditionEvaluation.AreMet(all, conditions));

            if (_disposed)
            {
                launch?.Process?.Dispose();
                return;
            }
            // Recorded whatever happened meanwhile: the command runs, it must not be started a second time.
            if (launch is not null) Record(launch, trigger, stale: trigger.Generation != generation);
            // Disarmed, armed again, or its gate closed meanwhile (even if it has opened again): what was
            // read says nothing any more.
            if (trigger.Generation != generation) return;

            // The end of a wait is a change of its own. With Any (or), another condition that stays true
            // holds the latch: without this, a looping trigger would never fire again.
            var waitEnded = waitIsOver && !trigger.WaitEndSeen;
            trigger.WaitEndSeen = waitIsOver;
            if (met && (!trigger.Latch || waitEnded)) Fire(trigger);
            if (trigger.Generation != generation) return;

            // Loop without a Wait time fires at every check while the conditions hold: no latch.
            trigger.Latch = met && !(tab.AfterActions.Loop && !tab.Conditions.WaitTime.IsEnabled);
            // Its own action closed its gate.
            if (!IsLive(trigger)) trigger.StartAfresh();
        }
        catch (Exception ex)
        {
            LogFailure(ex);
        }
    }

    private void LogFailure(Exception failure)
    {
        Trace.TraceError(failure.ToString());
        _log.Log(LogMode.Error, $"Automation failure: {failure.Message}");
    }

    /// <summary>
    /// The conditions that can block, in the order of the tab. Each works on a copy of its fields: it runs
    /// off the UI thread, where the view-models are not to be read.
    /// </summary>
    private void AddReadings(ConditionsCollectionViewModel ticked, List<Func<bool>> conditions)
    {
        if (ticked.FileExist is { IsEnabled: true } exist)
        {
            var (path, expected) = (exist.Path, exist.ShouldExist);
            conditions.Add(() => _files.TestExistence(path, expected));
        }
        if (ticked.FileLocked is { IsEnabled: true } locked)
        {
            var (path, expected) = (locked.Path, locked.ShouldBeUsed);
            conditions.Add(() => _files.TestLocked(path, expected));
        }
        if (ticked.ProcessExist is { IsEnabled: true } process)
        {
            var (name, expected) = (process.Name, process.ShouldExist);
            conditions.Add(() => _processes.Test(name, expected));
        }
        if (ticked.Registry is { IsEnabled: true } entry)
        {
            var (key, expected) = (entry.Key, entry.ShouldExist);
            // An empty box asks for nothing.
            var value = string.IsNullOrEmpty(entry.Value) ? null : entry.Value;
            var data = string.IsNullOrEmpty(entry.Data) ? null : entry.Data;
            conditions.Add(() => _registry.Test(key, value, data, expected));
        }
        if (ticked.TextFile is { IsEnabled: true } file)
        {
            var (path, text, lines, comparison) = (file.Path, file.Content, file.LineNumber, file.Comparison);
            conditions.Add(() => _textAnalyzer.Test(path, text, lines, comparison));
        }
    }

    // ---- Wait time ----------------------------------------------------------------------------------

    /// <summary>Start, show or clear the countdown of a trigger.</summary>
    private void RefreshWait(Trigger trigger)
    {
        var field = trigger.Tab.Conditions.WaitTime;
        if (!IsLive(trigger) || !field.IsEnabled)
        {
            trigger.StopWaiting();
            field.Countdown = string.Empty;
        }
        else if (HmsParser.Parse(field.Time) is { } wait)
        {
            trigger.WaitStart ??= _clock.GetTimestamp();
            // 00:00:00 once the wait is over: the trigger then waits for its other conditions.
            var left = wait - _clock.GetElapsedTime(trigger.WaitStart.Value);
            field.Countdown = HmsParser.Format(TimeSpan.FromSeconds(Math.Ceiling(left.TotalSeconds)));
        }
        else
        {
            // A duration that cannot be read says so. Left so, it ends the wait; while it is being typed,
            // it does not.
            field.Countdown = string.IsNullOrWhiteSpace(field.Time) ? string.Empty : "invalid";
            if (HasPassed(CheckPeriod, trigger.Edited)) trigger.StopWaiting();
        }
    }

    private bool WaitIsOver(Trigger trigger, out TimeSpan wait)
    {
        var field = trigger.Tab.Conditions.WaitTime;
        wait = field.IsEnabled ? HmsParser.Parse(field.Time) ?? TimeSpan.MaxValue : TimeSpan.MaxValue;
        return trigger.WaitStart is { } start && _clock.GetElapsedTime(start) >= wait;
    }

    // ---- Execute ------------------------------------------------------------------------------------

    /// <summary>Whether the command of a trigger is over; null when it is to be started now.</summary>
    private bool? IsCommandOver(Trigger trigger)
    {
        if (trigger.CommandIsOver) return true;
        if (trigger.Command is { } command)
        {
            if (_launcher.IsRunning(command)) return false;
            // 0 is a success. Any other code changes nothing here: the log tells it, for the user to judge.
            var failure = _launcher.ExitCodeOf(command) is { } code and not 0 ? $" (exit code {code})" : string.Empty;
            _log.Log(LogMode.Action, $"Execute finished: {trigger.CommandLine}{failure}");
            trigger.ForgetCommand();
            trigger.CommandIsOver = true;
            return true;
        }
        // An empty line is false, like any other empty condition. One that could not start is not tried
        // again while it stays the same: it would fail the same way, with a UAC prompt each time maybe.
        var line = trigger.Tab.Conditions.Execute.Path;
        return string.IsNullOrWhiteSpace(line) || line == trigger.FailedLine ? false : null;
    }

    /// <summary>Record what became of a command that was started.</summary>
    /// <param name="launch">The command.</param>
    /// <param name="trigger">The trigger it belongs to.</param>
    /// <param name="stale">Whether the trigger has started afresh meanwhile: if its line has changed too,
    /// the command is no longer the one asked for.</param>
    private void Record(Launch launch, Trigger trigger, bool stale)
    {
        if (stale && launch.Line != trigger.Tab.Conditions.Execute.Path)
        {
            if (launch.Process is null) return;
            LogNoLongerAwaited(launch.Line);
            launch.Process.Dispose();
            return;
        }

        trigger.ForgetCommand();
        if (launch.Process is not null)
        {
            (trigger.Command, trigger.CommandLine) = (launch.Process, launch.Line);
            _log.Log(LogMode.Action, $"Execute launched: {launch.Line}, waiting for exit");
        }
        else if (launch.Error is null)
        {
            // Windows gave the file to a program already running: there is no process to wait for.
            trigger.CommandIsOver = true;
            _log.Log(LogMode.Action, $"Execute opened: {launch.Line} (no process to wait for)");
        }
        else
        {
            trigger.FailedLine = launch.Line;
            _log.Log(LogMode.Error, $"Execute launch failed: {launch.Line}: {launch.Error}");
        }
    }

    private void LogNoLongerAwaited(string? line) => _log.Log(LogMode.Engine, $"Execute no longer waited for: {line} (the command changed)");

    // ---- Firing -------------------------------------------------------------------------------------

    private void Fire(Trigger trigger)
    {
        var tab = trigger.Tab;
        _log.Log(LogMode.Action, $"Triggered: {tab.Header}");
        if (tab.AfterActions.Bip) _sound.PlayNotification();

        _firing = trigger;
        try
        {
            switch (tab.Kind)
            {
                case AutomationTriggerKind.Start: _main.StartTracking(fromAutomation: true); break;
                case AutomationTriggerKind.Pause: _main.PauseTracking(fromAutomation: true); break;
                case AutomationTriggerKind.Resume: _main.ResumeTracking(fromAutomation: true); break;
                case AutomationTriggerKind.Reset:
                    _main.ResetTracking(fromAutomation: true);
                    if (tab.AfterActions.Restart) _main.StartTracking(fromAutomation: true);
                    break;
            }
        }
        finally
        {
            _firing = null;
        }

        // A command that is over runs again in the next cycle; one still running (the trigger fired on
        // another condition) is still waited for.
        trigger.CommandIsOver = false;

        if (!tab.AfterActions.Loop)
        {
            tab.IsActive = false;
            return;
        }

        // The wait starts over with the firing: its next end is a change of its own.
        if (trigger.WaitStart is { } start && WaitIsOver(trigger, out var wait))
        {
            var end = start + (long)(wait.TotalSeconds * _clock.TimestampFrequency);
            trigger.WaitStart = HasPassed(Seamless, end) ? _clock.GetTimestamp() : end;
        }
        else
        {
            trigger.WaitStart = null;
        }
        trigger.WaitEndSeen = false;
        RefreshWait(trigger);
        _log.Log(LogMode.Engine, $"Loop for trigger '{tab.Header}'");
    }

    // ---- State --------------------------------------------------------------------------------------

    /// <summary>A trigger and what the engine remembers of it. Times are <see cref="TimeProvider"/> timestamps.</summary>
    private sealed class Trigger(AutomationTabViewModel tab)
    {
        public readonly AutomationTabViewModel Tab = tab;

        /// <summary>The conditions were met at the last check: the trigger fires when they become so.</summary>
        public bool Latch;

        /// <summary>Changes when the trigger starts afresh: a check begun before then changes nothing.</summary>
        public int Generation;

        /// <summary>The last check, over or not.</summary>
        public Task Check = Task.CompletedTask;
        public long? LastCheck;

        /// <summary>Something changed: to be checked without waiting for the others.</summary>
        public bool Wake;

        /// <summary>When a field was last changed; null once the trigger is armed over it.</summary>
        public long? Edited;

        public long? WaitStart;
        public bool WaitEndSeen;

        /// <summary>The command under way, and the line it was started from.</summary>
        public Process? Command;
        public string? CommandLine;
        public bool CommandIsOver;

        /// <summary>The line that could not start.</summary>
        public string? FailedLine;

        public void StartAfresh()
        {
            Generation++;
            Latch = false;
            Wake = false;
            StopWaiting();
        }

        public void StopWaiting()
        {
            WaitStart = null;
            WaitEndSeen = false;
        }

        public void ForgetCommand()
        {
            Command?.Dispose();
            Command = null;
            CommandLine = null;
            CommandIsOver = false;
            FailedLine = null;
        }
    }

    /// <summary>A command to start, off the UI thread, and what became of it.</summary>
    private sealed class Launch(IExecuteLauncher launcher, string line)
    {
        public readonly string Line = line;
        public Process? Process;
        public string? Error;

        /// <summary>Start it. As a condition it is false, unless there is nothing to wait for.</summary>
        public bool Run()
        {
            try { Process = launcher.Launch(Line, out Error); }
            catch (Exception ex) { Error = ex.Message; }
            return Process is null && Error is null;
        }
    }
}
