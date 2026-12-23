using DiskSpaceTracker.Models;
using FluentAssertions;
using Xunit;

namespace DiskSpaceTracker.Tests.ViewModels;

/// <summary>The session, its figures, the drives, and the buttons of the main window.</summary>
public class MainWindowViewModelTests
{
    // The main button and the list of drives follow the state of the session.
    [Fact]
    public void TheMainButton_StartsPausesAndResumes()
    {
        var h = new Harness();
        void Expect(RunState state, string button, bool canSelect)
        {
            h.Main.State.Should().Be(state);
            h.Main.StartButtonText.Should().Be(button);
            h.Main.CanSelectDrive.Should().Be(canSelect);
        }

        Expect(RunState.Reset, "Start", canSelect: true);
        h.Main.StartOrPauseOrResumeCommand.Execute(null);
        Expect(RunState.Started, "Pause", canSelect: false);
        h.Main.StartOrPauseOrResumeCommand.Execute(null);
        Expect(RunState.Paused, "Resume", canSelect: false);
        h.Main.StartOrPauseOrResumeCommand.Execute(null);
        Expect(RunState.Started, "Pause", canSelect: false);
        h.Main.ResetCommand.Execute(null);
        Expect(RunState.Reset, "Start", canSelect: true);
        h.Logs.Entries.Select(static entry => $"{entry.Mode} {entry.Message}").Reverse()
            .Should().Equal("Manual Started", "Manual Paused", "Manual Resumed", "Manual Reset");
    }

    // While there is no session, the current free space follows the drive; paused, it does not.
    [Fact]
    public void TheCurrentFreeSpace_FollowsTheDrive_ExceptInAPause()
    {
        var h = new Harness();
        h.Main.CurrentFreeText.Should().Be("97.66 GB");
        h.Drives.FreeMb = 512;
        h.Main.Refresh();
        h.Main.CurrentFreeText.Should().Be("512 MB");
        h.Main.InitialFreeText.Should().BeEmpty();

        h.Main.StartTracking();
        h.Drives.FreeMb = 500;
        h.Main.Refresh();
        h.Main.CurrentFreeText.Should().Be("500 MB");
        h.Main.CurrentDiffText.Should().Be("12 MB");
        h.Main.PauseTracking();
        h.Drives.FreeMb = 400;
        h.Main.CurrentFreeText.Should().Be("500 MB");
        h.Main.ResetTracking();
        h.Main.CurrentFreeText.Should().Be("400 MB");
    }

    // A drive that cannot be read keeps its last figures.
    [Fact]
    public void AnUnreadableDrive_KeepsItsLastFigures()
    {
        var h = new Harness();
        h.Main.StartTracking();
        h.Drives.FreeMb -= 10;
        h.Main.Refresh();
        h.Drives.FreeMb = null;
        h.Clock.Advance(5);
        h.Main.Refresh();
        h.Main.CurrentDiffText.Should().Be("10 MB");
        h.Main.ElapsedText.Should().Be("00:00:05");
        h.Main.ResetTracking();
        h.Main.CurrentFreeText.Should().BeEmpty();
        h.Main.StartTracking();
        h.Main.State.Should().Be(RunState.Reset);
        h.Errors.Should().ContainSingle().Which.Message.Should().Be("The free space of C: cannot be read");
    }

    // Paused (or reset by a trigger) between two refreshes, the session keeps the values of that very
    // moment, not those of the last refresh.
    [Fact]
    public void Pause_AndAutomaticReset_ReadTheFreeSpaceAgain()
    {
        var h = new Harness();
        h.Main.StartTracking();
        h.Drives.FreeMb -= 300;
        h.Main.PauseTracking(fromAutomation: true);
        h.Main.CurrentDiffText.Should().Be("300 MB");
        h.Main.AddedDiffText.Should().Be("300 MB");
        h.Logs.Entries.First(static e => e.Message == "Paused tracking").Snapshot!.DiffMb.Should().Be(300);

        h.Main.ResumeTracking();
        h.Drives.FreeMb += 400;
        h.Main.ResetTracking(fromAutomation: true);
        var cleared = h.Logs.Entries.First(static e => e.Message == "Reset performed").Snapshot!;
        cleared.DiffMb.Should().Be(-100);
        cleared.AddedMb.Should().Be(300);
        cleared.DeletedMb.Should().Be(100);
    }

    // An automatic reset reports the time up to the reset, not up to the last second's refresh.
    [Fact]
    public void AutomaticReset_ReportsTheTimeUpToTheReset()
    {
        var h = new Harness();
        h.Main.StartTracking();
        h.Clock.Advance(1.1);
        h.Main.ResetTracking(fromAutomation: true);
        h.Logs.Entries.First(static e => e.Message == "Reset performed").Snapshot!.Elapsed.Should().Be("00:00:01");
    }

    // The list of drives is read again as it opens: the selected drive stays, one that is gone gives way to C:.
    [Fact]
    public void TheDrives_AreListedAgain()
    {
        var h = new Harness();
        h.Main.SelectedDrive!.DriveLetter.Should().Be("C:");
        h.Drives.Items = [new DriveItem("C:", "Local Disk"), new DriveItem("E:", "Backup")];
        h.Main.RefreshDrives();
        h.Main.Drives.Should().HaveCount(2);
        h.Main.SelectedDrive!.DriveLetter.Should().Be("C:");

        h.Main.SelectedDrive = h.Main.Drives[1];
        h.Drives.Items = [new DriveItem("C:", "Local Disk"), new DriveItem("D:", "Data"), new DriveItem("E:", "Backup 2")];
        h.Main.RefreshDrives();
        h.Main.SelectedDrive!.ToString().Should().Be("E: (Backup 2)");

        h.Drives.Items = [new DriveItem("C:", "Local Disk")];
        h.Main.RefreshDrives();
        h.Main.SelectedDrive!.DriveLetter.Should().Be("C:");
        h.Logs.Entries.Select(static e => e.Message).Should().Equal("Selected drive changed to C:", "Selected drive changed to E:");
    }

    // Max: the most space taken and freed since Start. Without it: what is taken, or freed, right now.
    [Fact]
    public void TheMaxBoxes_ShowThePeakOrTheCurrentAmount()
    {
        var h = new Harness();
        h.Main.StartTracking();
        foreach (var free in new double[] { 99_400, 100_250, 99_900 })
        {
            h.Drives.FreeMb = free;
            h.Main.Refresh();
        }
        h.Main.AddedDiffText.Should().Be("600 MB");
        h.Main.DeletedDiffText.Should().Be("250 MB");

        h.Main.AddedMax = h.Main.DeletedMax = false;
        h.Main.AddedDiffText.Should().Be("100 MB");
        h.Main.DeletedDiffText.Should().Be("0 MB");
        h.Main.AddedMax = true;
        h.Main.AddedDiffText.Should().Be("600 MB", "the peak is kept meanwhile");
    }

    // Each Copy button has its figure and its unit; Copy unit adds the unit.
    [Theory]
    [InlineData("Diff:Bytes", "-1572864000", "-1572864000 Bytes")]
    [InlineData("Diff:MB", "-1500", "-1500 MB")]
    [InlineData("Diff:GB", "-1.46", "-1.46 GB")]
    [InlineData("Added:MB", "0", "0 MB")]
    [InlineData("Deleted:GB", "1.46", "1.46 GB")]
    public async Task ACopyButton_CopiesItsFigure(string button, string amount, string withUnit)
    {
        var h = new Harness();
        h.Main.StartTracking();
        h.Drives.FreeMb += 1500;
        h.Main.Refresh();

        await h.Main.CopyValueCommand.ExecuteAsync(button);
        h.Clipboard.Text.Should().Be(amount);
        h.Main.IncludeUnitOnCopy = true;
        await h.Main.CopyValueCommand.ExecuteAsync(button);
        h.Clipboard.Text.Should().Be(withUnit);
    }

    // The report: the log from its start, each automatic action with its figures, then those of now.
    [Fact]
    public async Task TheReport_TellsTheLogAndTheFigures()
    {
        var h = new Harness();
        await h.Main.ShowReportCommand.ExecuteAsync(null);
        h.Dialogs.Report.Should().Be(Lines(
            "14:00:00 ___ Snap :", "Current Drive: C:", "Initial Free Space: ", "Current Free Space: 97.66 GB",
            "Current Difference: ", "Maximum Added: ", "Maximum Deleted: ", "Elapsed Time: 00:00:00"));

        h.Main.StartTracking(fromAutomation: true);
        h.Drives.FreeMb -= 20;
        h.Clock.Advance(65);
        h.Main.PauseTracking();
        h.Main.AddedMax = false;
        await h.Main.ShowReportCommand.ExecuteAsync(null);
        h.Dialogs.Report.Should().Be(Lines(
            "[14:00:00] Run - Started tracking",
            "14:00:00 ___ Snap :", "Current Drive: C:", "Initial Free Space: 97.66 GB", "Current Free Space: 97.66 GB",
            "Current Difference: 0 MB", "Maximum Added: 0 MB", "Maximum Deleted: 0 MB", "Elapsed Time: 00:00:00",
            "",
            "[14:01:05] Manual - Paused",
            "",
            "14:01:05 ___ Snap :", "Current Drive: C:", "Initial Free Space: 97.66 GB", "Current Free Space: 97.64 GB",
            "Current Difference: 20 MB / 20480 KB / 20971520 B", "Added: 20 MB / 20480 KB / 20971520 B", "Maximum Deleted: 0 MB",
            "Elapsed Time: 00:01:05"));

        static string Lines(params string[] lines) => string.Concat(lines.Select(static line => line + Environment.NewLine));
    }

    // The log closes with the Auto panel, whose button shows it, and comes back with it.
    [Fact]
    public void TheLog_ClosesAndComesBackWithTheAutoPanel()
    {
        var h = new Harness();
        h.Main.ToggleAutoPanelCommand.Execute(null);
        (h.Main.AutoPanelOpen, h.Logs.IsVisible).Should().Be((true, false));
        h.Logs.ToggleCommand.Execute(null);
        h.Main.ToggleAutoPanelCommand.Execute(null);
        (h.Main.AutoPanelOpen, h.Logs.IsVisible).Should().Be((false, false));
        h.Main.ToggleAutoPanelCommand.Execute(null);
        (h.Main.AutoPanelOpen, h.Logs.IsVisible).Should().Be((true, true));
    }

    // Browse puts what was chosen in the field, and leaves it as it is when nothing was.
    [Fact]
    public async Task Browse_FillsTheField()
    {
        var h = new Harness();
        var conditions = h.Panel.StartTab.Conditions;
        conditions.FileExist.Path = @"C:\before.txt";
        await conditions.FileExist.BrowseCommand.ExecuteAsync(null);
        conditions.FileExist.Path.Should().Be(@"C:\before.txt");

        h.Dialogs.Picked = "picked";
        await conditions.FileExist.BrowseCommand.ExecuteAsync(null);
        await conditions.ProcessExist.BrowseCommand.ExecuteAsync(null);
        conditions.FileExist.Path.Should().Be("picked");
        conditions.ProcessExist.Name.Should().Be("picked");
    }
}
