using System.Diagnostics;
using DiskSpaceTracker.Models;
using DiskSpaceTracker.Models.Presets;
using DiskSpaceTracker.Services;
using DiskSpaceTracker.ViewModels;
using FluentAssertions;
using Xunit;

namespace DiskSpaceTracker.Tests.Services;

/// <summary>The engine at work: which triggers fire, when, and what becomes of their commands.</summary>
public class AutomationEngineTests
{
    /// <summary>How many times the session is reset from now on.</summary>
    private static Func<int> CountResets(Harness h)
    {
        var resets = 0;
        h.Main.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainWindowViewModel.State) && h.Main.State == RunState.Reset) resets++;
        };
        return () => resets;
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
        h.Main.State.Should().Be(RunState.Started);
        start.IsActive.Should().BeFalse("without Loop it disarms itself");

        h.Main.ResetTracking();
        start.IsActive = true;
        await h.TickAsync();
        h.Main.State.Should().Be(RunState.Started);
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
        h.Clock.Advance(1.2);

        var data = new PresetData();
        data.Items["quick"] = new PresetEntry
        {
            Toggles = { Pause = true },
            Tabs = { ["Pause (if started)"] = new PresetTabData { Conditions = { WaitTime = { Enabled = true, Time = "1" } } } },
        };
        h.Store.Save(data);
        await h.Presets.ApplyAsync("quick");
        await h.TickAsync();
        h.Main.State.Should().Be(RunState.Started, "the 1 s wait counts from the preset, not from the earlier arming");
    }

    // Two triggers met at the same check act in the order of the tabs: the pause, then the reset.
    [Fact]
    public async Task TriggersMetTogether_ActInTheOrderOfTheTabs()
    {
        var h = new Harness();
        h.Main.StartTracking();
        foreach (var tab in new[] { h.Panel.ResetTab, h.Panel.PauseTab })
        {
            tab.Conditions.FileExist.IsEnabled = true;
            tab.Conditions.FileExist.Path = Environment.SystemDirectory;
            tab.IsActive = true;
        }
        h.Panel.ResetTab.AfterActions.Restart = true;
        await h.RunAsync(4);
        h.Main.State.Should().Be(RunState.Started);
        h.Logs.Entries.Where(static e => e.Mode == LogMode.Action).Select(static e => e.Message).Reverse()
            .Should().Equal("Triggered: Pause (if started)", "Triggered: Reset");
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
        var resets = CountResets(h);

        await h.TickAsync(4);
        resets().Should().Be(1);
        h.Main.State.Should().Be(RunState.Started);
    }

    // Its own action closed the gate: when it opens again, a looping trigger starts afresh.
    [Fact]
    public async Task ALoopingTrigger_StartsAfreshWhenItsGateOpensAgain()
    {
        var h = new Harness();
        h.Main.StartTracking();
        var pause = h.Panel.PauseTab;
        pause.AllConditions = false;
        pause.AfterActions.Loop = true;
        pause.Conditions.WaitTime.IsEnabled = true;
        pause.Conditions.WaitTime.Time = "3600";
        pause.Conditions.FileExist.IsEnabled = true;
        pause.Conditions.FileExist.Path = Environment.SystemDirectory;
        pause.IsActive = true;
        await h.TickAsync();
        h.Main.State.Should().Be(RunState.Paused);

        h.Main.ResumeTracking();
        await h.TickAsync();
        h.Main.State.Should().Be(RunState.Paused, "the file is there: met again after the resume");
    }

    // What is known without reading anything settles the result first: while a wait counts, All (and) reads
    // no file; Any (or) reads none once the wait is over.
    [Fact]
    public async Task ASettledTrigger_ReadsNothing()
    {
        var files = new CountingFiles();
        var h = new Harness(files: files);
        h.Main.StartTracking();
        var pause = h.Panel.PauseTab;
        pause.Conditions.WaitTime.IsEnabled = true;
        pause.Conditions.WaitTime.Time = "20";
        pause.Conditions.FileExist.IsEnabled = true;
        pause.IsActive = true;
        await h.RunAsync(19.75);
        files.Reads.Should().Be(0);
        await h.RunAsync(4);
        files.Reads.Should().BeGreaterThan(0);
        h.Main.State.Should().Be(RunState.Started, "there is no file");

        pause.IsActive = false;
        pause.AllConditions = false;
        pause.IsActive = true;
        await h.RunAsync(19.75);
        files.Reads = 0;
        await h.RunAsync(0.25);
        files.Reads.Should().Be(0);
        h.Main.State.Should().Be(RunState.Paused);
    }

    // A check that lasts (a UAC prompt, an unreachable share) holds only its own trigger: the others are
    // checked, and every countdown goes on.
    [Fact]
    public async Task ASlowCheck_HoldsOnlyItsOwnTrigger()
    {
        var launcher = new SlowLauncher();
        var h = new Harness(launcher);
        h.Main.StartTracking();
        var pause = h.Panel.PauseTab;
        pause.Conditions.Execute.IsEnabled = true;
        pause.Conditions.Execute.Path = "job";
        pause.Conditions.WaitTime.IsEnabled = true;
        pause.Conditions.WaitTime.Time = "60";
        pause.IsActive = true;
        var reset = h.Panel.ResetTab;
        reset.Conditions.WaitTime.IsEnabled = true;
        reset.Conditions.WaitTime.Time = "5";
        reset.IsActive = true;

        for (var i = 0; i < 12; i++)
        {
            h.Clock.Advance(0.25);
            await h.Engine.CheckDueTriggersAsync();
        }
        launcher.Lines.Should().Equal("job");
        pause.Conditions.WaitTime.Countdown.Should().Be("00:00:57");
        h.Main.State.Should().Be(RunState.Started);
        for (var i = 0; i < 8; i++)
        {
            h.Clock.Advance(0.25);
            await h.Engine.CheckDueTriggersAsync();
        }
        h.Main.State.Should().Be(RunState.Reset, "the wait of Reset is over");
        launcher.Lines.Should().Equal("job");

        launcher.Release.Set();
        await h.Engine.ChecksUnderWay;
        h.Logs.Entries.Should().Contain(static e => e.Message == "Execute launched: job, waiting for exit");
    }

    // The fields of an armed trigger are not checked while they are being typed: a wait half typed does not
    // fire, and the time already waited is kept; a command half typed is not run.
    [Fact]
    public async Task FieldsBeingTyped_AreNotChecked()
    {
        var launcher = new StubLauncher();
        var h = new Harness(launcher);
        h.Main.StartTracking();
        var pause = h.Panel.PauseTab;
        pause.Conditions.WaitTime.IsEnabled = true;
        pause.Conditions.WaitTime.Time = "1:00:00";
        pause.IsActive = true;
        await h.RunAsync(600);

        foreach (var typed in new[] { "1:00:0", "1:00:", "1:00", "1:0", "1:", "1:3", "1:30", "1:30:", "1:30:0", "1:30:00" })
        {
            pause.Conditions.WaitTime.Time = typed;
            await h.RunAsync(0.5);
            h.Main.State.Should().Be(RunState.Started, $"'{typed}' is not the end of it");
        }
        await h.RunAsync(5);
        pause.Conditions.WaitTime.Countdown.Should().Be("01:19:50");

        pause.Conditions.Execute.IsEnabled = true;
        foreach (var typed in new[] { "c", "cl", "cle", "clean", "clean.cmd" })
        {
            pause.Conditions.Execute.Path = typed;
            await h.RunAsync(1);
        }
        launcher.Lines.Should().BeEmpty();
        await h.RunAsync(1);
        launcher.Lines.Should().Equal("clean.cmd");
    }

    // ---- Wait time ------------------------------------------------------------------------------

    // A wait counts from the arming, and its end is seen at once: not at the next check.
    [Fact]
    public async Task AWait_CountsFromTheArming_AndFiresWhenItEnds()
    {
        var h = new Harness();
        h.Main.StartTracking();
        var pause = h.Panel.PauseTab;
        pause.Conditions.WaitTime.IsEnabled = true;
        pause.Conditions.WaitTime.Time = "0:07";
        await h.RunAsync(0.5);
        pause.IsActive = true;
        pause.Conditions.WaitTime.Countdown.Should().Be("00:00:07");

        await h.RunAsync(1);
        pause.Conditions.WaitTime.Countdown.Should().Be("00:00:06");
        await h.RunAsync(5.75);
        pause.Conditions.WaitTime.Countdown.Should().Be("00:00:01");
        h.Main.State.Should().Be(RunState.Started);
        await h.RunAsync(0.25);
        h.Main.State.Should().Be(RunState.Paused);
    }

    // It counts from the change of state when the trigger is armed before.
    [Fact]
    public async Task AWait_CountsFromTheOpeningOfItsGate()
    {
        var h = new Harness();
        var pause = h.Panel.PauseTab;
        pause.Conditions.WaitTime.IsEnabled = true;
        pause.Conditions.WaitTime.Time = "3";
        pause.IsActive = true;
        await h.RunAsync(10.1);
        pause.Conditions.WaitTime.Countdown.Should().BeEmpty("nothing to pause yet");

        h.Main.StartTracking();
        await h.RunAsync(2.75);
        h.Main.State.Should().Be(RunState.Started);
        await h.RunAsync(0.25);
        h.Main.State.Should().Be(RunState.Paused);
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

        h.Clock.Advance(1.3);
        pause.IsActive = true;
        await h.TickAsync();
        h.Main.State.Should().Be(RunState.Started, "the 1 s wait counts from the new arming");

        h.Clock.Advance(1.1);
        await h.TickAsync();
        h.Main.State.Should().Be(RunState.Paused);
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

        h.Clock.Advance(1.2);
        h.Main.PauseTracking();
        h.Main.ResumeTracking();
        await h.TickAsync();
        h.Main.State.Should().Be(RunState.Started, "the wait counts from the resume");

        h.Clock.Advance(1.1);
        await h.TickAsync();
        h.Main.State.Should().Be(RunState.Paused);
    }

    // A wait left unreadable starts over once it can be read.
    [Fact]
    public async Task AWaitLeftUnreadable_StartsOver()
    {
        var h = new Harness();
        h.Main.StartTracking();
        var pause = h.Panel.PauseTab;
        pause.Conditions.WaitTime.IsEnabled = true;
        pause.Conditions.WaitTime.Time = "60";
        pause.IsActive = true;
        await h.RunAsync(30);
        pause.Conditions.WaitTime.Time = "6x";
        await h.RunAsync(3);
        pause.Conditions.WaitTime.Countdown.Should().Be("invalid");
        pause.Conditions.WaitTime.Time = "60";
        pause.Conditions.WaitTime.Countdown.Should().Be("00:01:00");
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
        h.Main.State.Should().Be(RunState.Started);
        wait.Time = "abc";
        await h.TickAsync();
        wait.Countdown.Should().Be("invalid");
        wait.Time = "";
        await h.TickAsync();
        wait.Countdown.Should().BeEmpty();
    }

    // ---- Loop -----------------------------------------------------------------------------------

    // Without a Wait time, a looping trigger fires at every check: every two seconds.
    [Fact]
    public async Task ALoopWithoutAWait_FiresEveryTwoSeconds()
    {
        var h = new Harness();
        h.Main.StartTracking();
        var reset = h.Panel.ResetTab;
        reset.AfterActions.Loop = true;
        reset.AfterActions.Restart = true;
        reset.IsActive = true;
        var resets = CountResets(h);
        await h.RunAsync(20);
        resets().Should().Be(10);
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
        h.Clock.Advance(1.1);
        await h.TickAsync();
        resets().Should().Be(1);
        h.Clock.Advance(1.1);
        await h.TickAsync();
        resets().Should().Be(2, "the wait started over at the firing");
    }

    // The end of a cycle is the start of the next one, whatever the delay it is seen with.
    [Fact]
    public async Task LoopingWaits_DoNotDrift()
    {
        var h = new Harness();
        h.Main.StartTracking();
        var reset = h.Panel.ResetTab;
        reset.AfterActions.Loop = true;
        reset.AfterActions.Restart = true;
        reset.Conditions.WaitTime.IsEnabled = true;
        reset.Conditions.WaitTime.Time = "10";
        reset.IsActive = true;
        var resets = CountResets(h);

        // Pulses that come late: 0.26 s apart.
        for (var i = 0; i < 1000 / 0.26 - 1; i++)
        {
            h.Clock.Advance(0.26);
            await h.Engine.CheckDueTriggersAsync();
        }
        resets().Should().Be(99, "at 10 s each, the 100th is due at 1,000 s");
        h.Clock.Advance(0.5);
        await h.Engine.CheckDueTriggersAsync();
        resets().Should().Be(100);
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
        var resets = CountResets(h);

        await h.TickAsync(2);
        resets().Should().Be(1, "the file fires it once, then holds the latch");
        h.Clock.Advance(1.15);
        await h.TickAsync();
        resets().Should().Be(2, "the end of the wait fires it again");
        await h.TickAsync();
        resets().Should().Be(2, "the wait started over");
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

    // A looping trigger that fired at the end of a slow check (a launch waiting for a UAC prompt) waits
    // its whole wait again: the start of that check does not eat into it.
    [Fact]
    public async Task LoopWaitTime_AfterASlowCheck_WaitsTheWholeWait()
    {
        var launcher = new SlowLauncher();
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

        var tick = h.TickAsync();
        launcher.Entered.Wait(TimeSpan.FromSeconds(10)).Should().BeTrue();
        h.Clock.Advance(1.2);
        launcher.Release.Set();
        await tick;
        resets().Should().Be(1, "the file fires it");
        h.Clock.Advance(1.1);
        await h.TickAsync();
        resets().Should().Be(1, "the 2 s wait counts from the firing, not from the start of the slow check");
        h.Clock.Advance(1);
        await h.TickAsync();
        resets().Should().Be(2);
    }

    // ---- Execute --------------------------------------------------------------------------------

    // A command is started as soon as its trigger's state comes, and its end is seen at once.
    [Fact]
    public async Task ACommand_StartsWithTheSession_AndItsEndIsSeenAtOnce()
    {
        var launcher = new StubLauncher();
        var h = new Harness(launcher);
        var pause = h.Panel.PauseTab;
        pause.Conditions.Execute.IsEnabled = true;
        pause.Conditions.Execute.Path = "job";
        pause.IsActive = true;
        await h.RunAsync(5);
        launcher.Lines.Should().BeEmpty();

        h.Main.StartTracking();
        await h.RunAsync(0.25);
        launcher.Lines.Should().HaveCount(1);
        await h.RunAsync(5.5);
        h.Main.State.Should().Be(RunState.Started);
        launcher.Running = false;
        await h.RunAsync(0.25);
        h.Main.State.Should().Be(RunState.Paused);
    }

    // A command that failed is over like any other; the log tells its exit code.
    [Theory]
    [InlineData(0, "Execute finished: job")]
    [InlineData(3, "Execute finished: job (exit code 3)")]
    public async Task ACommandThatFailed_IsOver_AndTheLogTellsItsExitCode(int code, string entry)
    {
        var launcher = new StubLauncher { ExitCode = code };
        var h = new Harness(launcher);
        h.Main.StartTracking();
        var pause = h.Panel.PauseTab;
        pause.Conditions.Execute.IsEnabled = true;
        pause.Conditions.Execute.Path = "job";
        pause.IsActive = true;
        await h.TickAsync();
        launcher.Running = false;
        await h.TickAsync();
        h.Main.State.Should().Be(RunState.Paused);
        h.Logs.Entries.Should().ContainSingle(e => e.Message == entry);
    }

    // A command that ended while its trigger was disarmed runs again when the trigger is armed again,
    // instead of the trigger firing at once on that unseen end.
    [Fact]
    public async Task ReArmed_AfterItsCommandEndedUnseen_RunsTheCommandAgain()
    {
        var launcher = new StubLauncher();
        var h = new Harness(launcher);
        h.Main.StartTracking();
        var pause = h.Panel.PauseTab;
        pause.Conditions.Execute.IsEnabled = true;
        pause.Conditions.Execute.Path = "job /old";
        pause.IsActive = true;
        await h.TickAsync();
        launcher.Lines.Should().HaveCount(1);

        pause.IsActive = false;
        pause.Conditions.Execute.Path = "job /new";
        launcher.Running = false;
        pause.IsActive = true;
        launcher.Running = true;
        await h.TickAsync();
        launcher.Lines.Should().HaveCount(2);
        h.Main.State.Should().Be(RunState.Started, "the trigger waits for the new run");
    }

    // A command still running whose line changed while the trigger was disarmed is no longer waited
    // for: the new line runs when the trigger is armed again.
    [Fact]
    public async Task ReArmed_WithAChangedCommandLine_RunsTheNewLine()
    {
        var launcher = new StubLauncher();
        var h = new Harness(launcher);
        h.Main.StartTracking();
        var pause = h.Panel.PauseTab;
        pause.Conditions.Execute.IsEnabled = true;
        pause.Conditions.Execute.Path = "job /old";
        pause.IsActive = true;
        await h.TickAsync();
        launcher.Lines.Should().HaveCount(1);

        pause.IsActive = false;
        pause.Conditions.Execute.Path = "job /new";
        pause.IsActive = true;
        await h.TickAsync();
        launcher.Lines.Should().HaveCount(2);
        h.Main.State.Should().Be(RunState.Started, "the trigger waits for the new run");

        // Armed again with the same line: the running command is still the one asked for.
        pause.IsActive = false;
        pause.IsActive = true;
        await h.TickAsync();
        launcher.Lines.Should().HaveCount(2);
    }

    // Disarmed during a slow launch (a UAC prompt), its line changed and armed again: the command
    // launched meanwhile is no longer the one asked for, and the new line runs.
    [Fact]
    public async Task ReArmed_WithANewLine_DuringALaunch_RunsTheNewLine()
    {
        var launcher = new SlowLauncher();
        var h = new Harness(launcher);
        h.Main.StartTracking();
        var pause = h.Panel.PauseTab;
        pause.Conditions.Execute.IsEnabled = true;
        pause.Conditions.Execute.Path = "job /old";
        pause.IsActive = true;
        var tick = h.TickAsync();
        launcher.Entered.Wait(TimeSpan.FromSeconds(10)).Should().BeTrue();
        pause.IsActive = false;
        pause.Conditions.Execute.Path = "job /new";
        pause.IsActive = true;
        launcher.Release.Set();
        await tick;

        await h.TickAsync();
        launcher.Lines.Should().Equal("job /old", "job /new");
        h.Logs.Entries.Should().Contain(static e => e.Message == "Execute no longer waited for: job /old (the command changed)");
    }

    // Reset, by hand, lets a command that is over run again; one still running is still waited for.
    [Fact]
    public async Task ResetByHand_LetsAFinishedCommandRunAgain()
    {
        var launcher = new StubLauncher();
        var h = new Harness(launcher);
        var start = h.Panel.StartTab;
        start.Conditions.Execute.IsEnabled = true;
        start.Conditions.Execute.Path = "job";
        start.Conditions.FileExist.IsEnabled = true;
        start.Conditions.FileExist.Path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        start.IsActive = true;
        await h.TickAsync();
        h.Main.ResetCommand.Execute(null);
        await h.TickAsync();
        launcher.Lines.Should().HaveCount(1, "it runs");

        launcher.Running = false;
        await h.TickAsync(3);
        launcher.Lines.Should().HaveCount(1, "it is over, once and for all");
        h.Main.ResetCommand.Execute(null);
        await h.TickAsync();
        launcher.Lines.Should().HaveCount(2);
    }

    // An Execute line left empty is false, launches nothing and logs nothing.
    [Fact]
    public async Task EmptyExecuteLine_IsFalse_WithoutAnError()
    {
        var launcher = new StubLauncher { Result = static () => (null, "simulated failure") };
        var h = new Harness(launcher);
        h.Main.StartTracking();
        var pause = h.Panel.PauseTab;
        pause.Conditions.Execute.IsEnabled = true;
        pause.Conditions.Execute.Path = "  ";
        pause.IsActive = true;

        await h.TickAsync(3);
        launcher.Lines.Should().BeEmpty();
        h.Errors.Should().BeEmpty();
        h.Main.State.Should().Be(RunState.Started);
    }

    // A command that cannot start is tried once and logged once, with the reason; it is tried
    // again when its line changes.
    [Fact]
    public async Task FailedLaunch_IsTriedOnce_AndLoggedWithItsReason()
    {
        var launcher = new StubLauncher { Result = static () => (null, "simulated failure") };
        var h = new Harness(launcher);
        h.Main.StartTracking();
        var pause = h.Panel.PauseTab;
        pause.Conditions.Execute.IsEnabled = true;
        pause.Conditions.Execute.Path = @"C:\Tools\setup.exe";
        pause.IsActive = true;

        await h.TickAsync(50);
        launcher.Lines.Should().HaveCount(1);
        h.Errors.Should().ContainSingle().Which.Message.Should().Contain("simulated failure");
        h.Main.State.Should().Be(RunState.Started);

        pause.Conditions.Execute.Path = @"C:\Tools\setup2.exe";
        await h.TickAsync();
        launcher.Lines.Should().HaveCount(2);
    }

    // A launch that throws is a failure like any other: logged, tried once, the condition false.
    [Fact]
    public async Task LaunchThatThrows_IsAFailure()
    {
        var launcher = new StubLauncher { Result = static () => throw new InvalidOperationException("simulated crash") };
        var h = new Harness(launcher);
        h.Main.StartTracking();
        var pause = h.Panel.PauseTab;
        pause.Conditions.Execute.IsEnabled = true;
        pause.Conditions.Execute.Path = "job";
        pause.IsActive = true;

        await h.TickAsync(3);
        launcher.Lines.Should().HaveCount(1);
        h.Main.State.Should().Be(RunState.Started);
        h.Errors.Should().ContainSingle().Which.Message.Should().Be("Execute launch failed: job: simulated crash");
    }

    // A file the shell opened in a program already running: nothing to wait for, the condition is met.
    [Fact]
    public async Task LaunchWithoutAProcess_SatisfiesTheCondition()
    {
        var h = new Harness(new StubLauncher { Result = static () => (null, null) });
        h.Main.StartTracking();
        var pause = h.Panel.PauseTab;
        pause.Conditions.Execute.IsEnabled = true;
        pause.Conditions.Execute.Path = @"C:\Docs\report.pdf";
        pause.IsActive = true;

        await h.TickAsync();
        await h.TickAsync();
        h.Main.State.Should().Be(RunState.Paused);
        h.Errors.Should().BeEmpty();
    }

    // ---- Stubs --------------------------------------------------------------------------------------

    private sealed class CountingFiles : IFileSystemConditionService
    {
        public int Reads;
        public bool TestExistence(string path, bool shouldExist) { Reads++; return false; }
        public bool TestLocked(string path, bool shouldBeUsed) { Reads++; return false; }
    }

    /// <summary>A launcher that starts nothing: a test says what its launches give, and when their process ends.</summary>
    private class StubLauncher : IExecuteLauncher
    {
        public readonly List<string> Lines = [];
        public bool Running = true;
        public int ExitCode;

        /// <summary>What a launch gives: a process, an error, or neither (a program already running took the file).</summary>
        public Func<(Process? Process, string? Error)> Result = static () => (Process.GetCurrentProcess(), null);

        public Process? Launch(string line, out string? error)
        {
            lock (Lines) Lines.Add(line);
            (var process, error) = Result();
            return process;
        }

        public bool IsRunning(Process process) => Running;
        public int? ExitCodeOf(Process process) => ExitCode;
    }

    /// <summary>Its launches last (a UAC prompt), until they are released.</summary>
    private sealed class SlowLauncher : StubLauncher
    {
        public readonly ManualResetEventSlim Entered = new(), Release = new();

        public SlowLauncher() => Result = () =>
        {
            Entered.Set();
            Release.Wait(TimeSpan.FromSeconds(10));
            return (Process.GetCurrentProcess(), null);
        };
    }
}
