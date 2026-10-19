using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DiskSpaceTracker.Helpers;
using DiskSpaceTracker.Models;
using DiskSpaceTracker.Services;

namespace DiskSpaceTracker.ViewModels;

/// <summary>
/// Top-level view-model for the main window. Holds the disk metrics, the timer, the drive
/// selector, the unit converter, the logs collection, and the automation panel. Exposes the
/// four primary commands (Start/Pause/Resume, Reset, Auto toggle, Report) plus the nine copy
/// buttons (3 unit × 3 metric grid).
/// </summary>
public sealed partial class MainWindowViewModel : ViewModelBase
{
    private readonly IDriveService _driveService;
    private readonly IDiskPerformanceService _disk;
    private readonly IClipboardService _clipboard;
    private readonly IDialogService _dialogs;
    private readonly ILogService _log;
    private readonly IAutomationEngine _engine;

    private readonly DispatcherTimer _timer;
    private double _initialFreeMb;
    /// <summary>Peaks of the session, in MB: the most space taken (difference above zero) and the
    /// most space freed (difference below zero) since Start. They run whatever the Max boxes say,
    /// so ticking one later shows the real peak.</summary>
    private double _peakAddedMb;
    private double _peakDeletedMb;
    private double _currentDiffMb;
    /// <summary>Stopwatch timestamp of the last elapsed-time update (monotonic: a clock change does
    /// not shift the timer).</summary>
    private long _lastTick;

    /// <summary>
    /// Remembers whether the Logs sidebar was visible the last time the Auto panel was open,
    /// so re-opening Auto restores Logs to the same state. Closing Auto always hides Logs.
    /// </summary>
    private bool _logsVisibleBeforeAutoClose;

    public MainWindowViewModel(
        IDriveService driveService,
        IDiskPerformanceService disk,
        IClipboardService clipboard,
        IDialogService dialogs,
        ILogService log,
        IAutomationEngine engine,
        AutomationPanelViewModel automation,
        LogsViewModel logs,
        UnitConverterViewModel converter)
    {
        _driveService = driveService;
        _disk = disk;
        _clipboard = clipboard;
        _dialogs = dialogs;
        _log = log;
        _engine = engine;

        Automation = automation;
        Logs = logs;
        Converter = converter;

        Drives = new ObservableCollection<DriveItem>(_driveService.GetFixedDrives());
        SelectedDrive = Drives.FirstOrDefault(d => d.DriveLetter.StartsWith("C", StringComparison.OrdinalIgnoreCase))
                        ?? Drives.FirstOrDefault();

        // IMPORTANT: do NOT use the (interval, priority, handler) ctor — it auto-starts the timer
        // before any session exists.
        _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += OnTick;

        var free = ReadFreeMb();
        _initialFreeMb = free ?? 0d;
        InitialFreeText = string.Empty;
        CurrentFreeText = FreeText(free);
    }

    public ObservableCollection<DriveItem> Drives { get; }
    public AutomationPanelViewModel Automation { get; }
    public LogsViewModel Logs { get; }
    public UnitConverterViewModel Converter { get; }

    [ObservableProperty]
    public partial DriveItem? SelectedDrive { get; set; }

    [ObservableProperty]
    public partial bool DriveSelectionEnabled { get; set; } = true;

    [ObservableProperty]
    public partial string InitialFreeText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string CurrentFreeText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string CurrentDiffText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string AddedDiffText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DeletedDiffText { get; set; } = string.Empty;

    /// <summary>"Max" box of Added diff: on (the default), the field keeps the peak of the session;
    /// off, it follows the current difference (the space taken right now, 0 when free space grew).</summary>
    [ObservableProperty]
    public partial bool AddedMax { get; set; } = true;

    /// <summary>"Max" box of Deleted diff: on (the default), the field keeps the peak of the session;
    /// off, it follows the current difference (the space freed right now, 0 when free space shrank).</summary>
    [ObservableProperty]
    public partial bool DeletedMax { get; set; } = true;

    [ObservableProperty]
    public partial bool IncludeUnitOnCopy { get; set; }

    [ObservableProperty]
    public partial string ReadSpeedText { get; set; } = "R: 0 MB/s";

    [ObservableProperty]
    public partial string WriteSpeedText { get; set; } = "W: 0 MB/s";

    [ObservableProperty]
    public partial string ElapsedText { get; set; } = "00:00:00";

    [ObservableProperty]
    public partial string StartButtonText { get; set; } = "Start";

    [ObservableProperty]
    public partial bool AutoPanelOpen { get; set; }

    [ObservableProperty]
    public partial RunState RunStateValue { get; set; } = RunState.Reset;

    public TimeSpan Elapsed { get; private set; } = TimeSpan.Zero;

    /// <summary>Friendly status label rendered in the title bar ("Reset", "Started", "Paused").</summary>
    public string StatusText => RunStateValue switch
    {
        RunState.Started => "Started",
        RunState.Paused => "Paused",
        _ => "Reset",
    };

    partial void OnRunStateValueChanged(RunState value)
    {
        OnPropertyChanged(nameof(StatusText));
        _engine.OnRunStateChanged(value);
    }

    partial void OnAddedMaxChanged(bool value) => RefreshAddedDeleted();
    partial void OnDeletedMaxChanged(bool value) => RefreshAddedDeleted();

    /// <summary>What the Added diff field shows (and its copy buttons copy), in MB.</summary>
    private double AddedMb => AddedMax ? _peakAddedMb : Math.Max(_currentDiffMb, 0d);

    /// <summary>What the Deleted diff field shows (and its copy buttons copy), in MB, positive.</summary>
    private double DeletedMb => DeletedMax ? _peakDeletedMb : Math.Max(-_currentDiffMb, 0d);

    /// <summary>Show the Added / Deleted fields for the current session (empty while reset).</summary>
    private void RefreshAddedDeleted()
    {
        if (RunStateValue == RunState.Reset) return;
        AddedDiffText = UnitFormatter.FormatFromMb(AddedMb);
        DeletedDiffText = UnitFormatter.FormatFromMb(DeletedMb);
    }

    partial void OnSelectedDriveChanged(DriveItem? value)
    {
        if (value is null) return;
        _log.Log("Config", $"Selected drive changed to {value.DriveLetter}");
        if (RunStateValue == RunState.Reset)
        {
            var free = _driveService.GetFreeSpaceMb(value.DriveLetter);
            _initialFreeMb = free ?? 0d;
            CurrentFreeText = FreeText(free);
        }
    }

    /// <summary>Free space of the selected drive in MB; null when it cannot be read.</summary>
    private double? ReadFreeMb() => SelectedDrive is null ? null : _driveService.GetFreeSpaceMb(SelectedDrive.DriveLetter);

    private static string FreeText(double? mb) => mb is { } value ? UnitFormatter.FormatFromMb(value) : string.Empty;

    /// <summary>Primary button: Start / Pause / Resume depending on state.</summary>
    [RelayCommand]
    public void StartOrPauseOrResume()
    {
        switch (RunStateValue)
        {
            case RunState.Started: PauseTracking(); break;
            case RunState.Paused: ResumeTracking(); break;
            default: StartTracking(); break;
        }
    }

    [RelayCommand]
    public void Reset() => ResetTracking();

    /// <summary>
    /// Toggle the Auto panel. The Logs sidebar is logically a child of Auto: closing Auto
    /// also hides Logs (saving its visibility), opening Auto restores Logs to its previous
    /// state.
    /// </summary>
    [RelayCommand]
    private void ToggleAutoPanel()
    {
        if (AutoPanelOpen)
        {
            // Closing — remember Logs state then hide both.
            _logsVisibleBeforeAutoClose = Logs.IsVisible;
            Logs.IsVisible = false;
            AutoPanelOpen = false;
        }
        else
        {
            // Opening — restore Logs to the state it was in when we last had Auto open.
            AutoPanelOpen = true;
            if (_logsVisibleBeforeAutoClose) Logs.IsVisible = true;
        }
    }

    [RelayCommand]
    private async Task ShowReportAsync() => await _dialogs.ShowReportAsync(BuildReport());

    // Concurrent: the nine Copy buttons share this command, and none is disabled while one copies.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task CopyValueAsync(string parameter)
    {
        // parameter is "metric:unit" (e.g. "Diff:Bytes", "Added:GB", "Deleted:MB")
        var parts = parameter.Split(':');
        if (parts.Length != 2) return;

        var metric = parts[0];
        var unit = parts[1];
        double mb = metric switch
        {
            "Diff" => _currentDiffMb,
            "Added" => AddedMb,
            "Deleted" => DeletedMb,
            _ => 0d,
        };

        string textValue = unit switch
        {
            "Bytes" => UnitFormatter.RoundedBytesFromMb(mb).ToString(System.Globalization.CultureInfo.InvariantCulture),
            "MB" => UnitFormatter.Format(mb),
            "GB" => UnitFormatter.Format(Math.Round(mb / 1024d, 2)),
            _ => UnitFormatter.Format(mb),
        };

        var output = IncludeUnitOnCopy ? $"{textValue} {unit}" : textValue;
        await _clipboard.SetTextAsync(output);
    }

    /// <summary>
    /// Public entry: start a tracking session. Called by the user-facing button or by the
    /// automation engine when the Start trigger fires.
    /// </summary>
    public void StartTracking(bool fromAutomation = false)
    {
        if (RunStateValue != RunState.Reset) return;

        if (SelectedDrive is null) return;
        if (ReadFreeMb() is not { } initial)
        {
            _log.Log("Error", $"The free space of {SelectedDrive.DriveLetter} cannot be read");
            return;
        }
        _initialFreeMb = initial;
        InitialFreeText = UnitFormatter.FormatFromMb(initial);
        CurrentFreeText = InitialFreeText;
        CurrentDiffText = "0 MB";

        _disk.Bind(SelectedDrive.DriveLetter);

        Elapsed = TimeSpan.Zero;
        _lastTick = Stopwatch.GetTimestamp();
        _timer.Interval = TimeSpan.FromMilliseconds(NextTickMs());
        _timer.Start();

        StartButtonText = "Pause";
        RunStateValue = RunState.Started;
        DriveSelectionEnabled = false;
        _currentDiffMb = 0;
        RefreshAddedDeleted();
        LogAction(fromAutomation, "Started tracking", "Started");
    }

    /// <summary>Pause an in-progress session.</summary>
    public void PauseTracking(bool fromAutomation = false)
    {
        if (RunStateValue != RunState.Started) return;
        _timer.Stop();
        // The time since the last tick counts too: up to a second per pause otherwise.
        AddElapsed();
        StartButtonText = "Resume";
        RunStateValue = RunState.Paused;
        LogAction(fromAutomation, "Paused tracking", "Paused");
    }

    /// <summary>Resume a paused session.</summary>
    public void ResumeTracking(bool fromAutomation = false)
    {
        if (RunStateValue != RunState.Paused) return;
        _lastTick = Stopwatch.GetTimestamp();
        // The first speed after a pause would otherwise be an average over the whole pause.
        _disk.Restart();
        _timer.Interval = TimeSpan.FromMilliseconds(NextTickMs());
        _timer.Start();
        StartButtonText = "Pause";
        RunStateValue = RunState.Started;
        LogAction(fromAutomation, "Resumed tracking", "Resumed");
    }

    /// <summary>Reset all metrics, stop the timer, and re-enable drive selection.</summary>
    public void ResetTracking(bool fromAutomation = false)
    {
        // The report shows the values the reset clears, the time up to now included.
        if (fromAutomation && RunStateValue == RunState.Started) AddElapsed();
        var cleared = fromAutomation ? Snapshot() : null;
        _timer.Stop();
        StartButtonText = "Start";
        RunStateValue = RunState.Reset;
        DriveSelectionEnabled = true;

        // Manual reset purges the engine's transient Execute states.
        if (!fromAutomation) _engine.ResetAllExecuteStates();

        var free = ReadFreeMb();
        _initialFreeMb = free ?? 0d;
        CurrentFreeText = FreeText(free);
        InitialFreeText = string.Empty;
        CurrentDiffText = string.Empty;
        AddedDiffText = string.Empty;
        DeletedDiffText = string.Empty;
        ReadSpeedText = "R: 0 MB/s";
        WriteSpeedText = "W: 0 MB/s";

        _peakAddedMb = 0;
        _peakDeletedMb = 0;
        _currentDiffMb = 0;
        Elapsed = TimeSpan.Zero;
        ElapsedText = "00:00:00";

        if (fromAutomation) _log.Log("Run", "Reset performed", cleared);
        else _log.Log("Manual", "Reset");
    }

    /// <summary>
    /// Log a Start / Pause / Resume: a "Run" line with a snapshot of the values when the automation
    /// did it (the report prints that snapshot under the line), a "Manual" line otherwise.
    /// </summary>
    private void LogAction(bool fromAutomation, string automatic, string manual)
    {
        if (fromAutomation) _log.Log("Run", automatic, Snapshot());
        else _log.Log("Manual", manual);
    }

    private void OnTick(object? sender, EventArgs e)
    {
        AddElapsed();
        UpdateDisplay();
        // A timer re-armed after each tick drifts by the tick's own latency, and the displayed time
        // (whole seconds) would then skip one now and then: each tick aims just past the next second.
        _timer.Interval = TimeSpan.FromMilliseconds(NextTickMs());
    }

    /// <summary>Milliseconds until just past the next whole second of the elapsed time.</summary>
    private double NextTickMs() => 1000d - Elapsed.TotalMilliseconds % 1000d + 15d;

    /// <summary>Add the time since the last update to the elapsed time (late ticks lose nothing).</summary>
    private void AddElapsed()
    {
        var now = Stopwatch.GetTimestamp();
        Elapsed += Stopwatch.GetElapsedTime(_lastTick, now);
        _lastTick = now;
        ElapsedText = HmsParser.Format(Elapsed);
    }

    private void UpdateDisplay()
    {
        // A drive that cannot be read this second (unplugged, not ready) keeps the last values: taking
        // it for zero free space would make the whole free space a peak.
        if (ReadFreeMb() is not { } current) return;
        var diff = Math.Round(_initialFreeMb - current, 2);

        CurrentFreeText = UnitFormatter.FormatFromMb(current);
        _currentDiffMb = diff;
        CurrentDiffText = UnitFormatter.FormatFromMb(diff);

        if (diff > _peakAddedMb) _peakAddedMb = diff;
        if (-diff > _peakDeletedMb) _peakDeletedMb = -diff;
        RefreshAddedDeleted();

        var sample = _disk.Sample();
        ReadSpeedText = $"R: {Math.Round(sample.ReadBytesPerSec / (1024d * 1024d)).ToString(CultureInfo.InvariantCulture)} MB/s";
        WriteSpeedText = $"W: {Math.Round(sample.WriteBytesPerSec / (1024d * 1024d)).ToString(CultureInfo.InvariantCulture)} MB/s";
    }

    /// <summary>Take a snapshot of the current values for inclusion in a "Run" log entry.</summary>
    public DriveSnapshot Snapshot()
    {
        var session = RunStateValue != RunState.Reset;
        return new DriveSnapshot(
            SelectedDrive?.DriveLetter ?? "",
            InitialFreeText,
            CurrentFreeText,
            session ? _currentDiffMb : null,
            session ? AddedMb : null,
            session ? DeletedMb : null,
            ElapsedText,
            AddedMax,
            DeletedMax);
    }

    /// <summary>Build the textual report from the log history and a live snapshot.</summary>
    public string BuildReport()
    {
        var sb = new StringBuilder();
        // True when the text so far ends with a blank line (or is empty): the final block then needs
        // no separator of its own.
        var separated = true;

        // Walk the log entries in chronological order (the collection is newest-first).
        for (int i = Logs.Entries.Count - 1; i >= 0; i--)
        {
            var entry = Logs.Entries[i];
            sb.Append('[').Append(entry.TimeText).Append("] ")
              .Append(entry.Mode).Append(" - ").AppendLine(entry.Message);
            separated = false;
            if (entry.Mode == "Run" && entry.Snapshot is not null)
            {
                sb.AppendLine(BuildSimpleReport(entry.Snapshot, entry.Timestamp));
                sb.AppendLine();
                separated = true;
            }
        }

        // Always finish with a "live" snapshot block so the report includes current values.
        if (!separated) sb.AppendLine();
        sb.AppendLine(BuildSimpleReport(Snapshot(), DateTimeOffset.Now));
        return sb.ToString();
    }

    /// <summary>One block of values, headed by the time they were taken.</summary>
    private static string BuildSimpleReport(DriveSnapshot snap, DateTimeOffset at)
    {
        var diff = UnitFormatter.ExpandFromMb(snap.DiffMb);
        var added = UnitFormatter.ExpandFromMb(snap.AddedMb);
        var deleted = UnitFormatter.ExpandFromMb(snap.DeletedMb);

        var sb = new StringBuilder();
        sb.Append(at.ToString("HH:mm:ss", CultureInfo.InvariantCulture)).AppendLine(" ___ Snap :");
        sb.Append("Current Drive: ").AppendLine(snap.Drive);
        sb.Append("Initial Free Space: ").AppendLine(snap.Initial);
        sb.Append("Current Free Space: ").AppendLine(snap.Current);
        sb.Append("Current Difference: ").AppendLine(diff);
        sb.Append(snap.AddedIsPeak ? "Maximum Added: " : "Added: ").AppendLine(added);
        sb.Append(snap.DeletedIsPeak ? "Maximum Deleted: " : "Deleted: ").AppendLine(deleted);
        sb.Append("Elapsed Time: ").Append(snap.Elapsed);
        return sb.ToString();
    }
}
