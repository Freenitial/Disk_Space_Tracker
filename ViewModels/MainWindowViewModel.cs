using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DiskSpaceTracker.Helpers;
using DiskSpaceTracker.Models;
using DiskSpaceTracker.Services;

namespace DiskSpaceTracker.ViewModels;

/// <summary>
/// The main window: the drive, the session (its state, its time and its figures, read every second), the
/// copy buttons and the report. The Auto panel, the log and the unit converter have their own view-models.
/// </summary>
public sealed partial class MainWindowViewModel : ViewModelBase
{
    private readonly IDriveService _drives;
    private readonly IDiskPerformanceService _disk;
    private readonly IClipboardService _clipboard;
    private readonly IDialogService _dialogs;
    private readonly ILogService _log;
    private readonly TimeProvider _clock;

    /// <summary>Refreshes the figures every second; stopped while the session is paused.</summary>
    private readonly DispatcherTimer _timer;

    /// <summary>The time of the session, and when it was last brought up to date (a <see cref="TimeProvider"/>
    /// timestamp: a change of the system clock does not shift it).</summary>
    private TimeSpan _elapsed;
    private long _lastTick;

    /// <summary>The figures of the session, in MB. The peaks are the most space taken (difference above zero)
    /// and freed (below zero) since Start: they are kept whatever the Max boxes say, so that ticking one later
    /// shows the real peak.</summary>
    private double _initialFreeMb, _currentDiffMb, _peakAddedMb, _peakDeletedMb;

    /// <summary>Whether the log showed when the Auto panel was last closed.</summary>
    private bool _logsWereVisible;

    public MainWindowViewModel(
        IDriveService drives,
        IDiskPerformanceService disk,
        IClipboardService clipboard,
        IDialogService dialogs,
        ILogService log,
        AutomationPanelViewModel automation,
        LogsViewModel logs,
        UnitConverterViewModel converter,
        TimeProvider clock)
    {
        _drives = drives;
        _disk = disk;
        _clipboard = clipboard;
        _dialogs = dialogs;
        _log = log;
        _clock = clock;

        Automation = automation;
        Logs = logs;
        Converter = converter;

        RefreshDrives();

        _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => Refresh();
        _timer.Start();
    }

    public AutomationPanelViewModel Automation { get; }
    public LogsViewModel Logs { get; }
    public UnitConverterViewModel Converter { get; }

    // ---- What the window shows ----------------------------------------------------------------------

    /// <summary>The state of the session.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StartButtonText), nameof(CanSelectDrive))]
    public partial RunState State { get; set; } = RunState.Reset;

    /// <summary>The caption of the main button: what it does from this state.</summary>
    public string StartButtonText => State switch
    {
        RunState.Started => "Pause",
        RunState.Paused => "Resume",
        _ => "Start",
    };

    public ObservableCollection<DriveItem> Drives { get; } = [];

    [ObservableProperty]
    public partial DriveItem? SelectedDrive { get; set; }

    /// <summary>The drive can be changed only while there is no session.</summary>
    public bool CanSelectDrive => State == RunState.Reset;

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

    /// <summary>The "Max" box of Added diff. Ticked, the field keeps the peak of the session; otherwise it
    /// follows the current difference: the space taken right now, 0 when the free space grew.</summary>
    [ObservableProperty]
    public partial bool AddedMax { get; set; } = true;

    /// <summary>The "Max" box of Deleted diff: likewise, with the space freed.</summary>
    [ObservableProperty]
    public partial bool DeletedMax { get; set; } = true;

    [ObservableProperty]
    public partial string ElapsedText { get; set; } = HmsParser.Format(TimeSpan.Zero);

    [ObservableProperty]
    public partial string ReadSpeedText { get; set; } = SpeedText("R", 0);

    [ObservableProperty]
    public partial string WriteSpeedText { get; set; } = SpeedText("W", 0);

    /// <summary>The "Copy unit" box.</summary>
    [ObservableProperty]
    public partial bool IncludeUnitOnCopy { get; set; }

    [ObservableProperty]
    public partial bool AutoPanelOpen { get; set; }

    // ---- The drive ----------------------------------------------------------------------------------

    /// <summary>
    /// List the drives: at start-up, then each time the list opens, for those plugged in or out meanwhile.
    /// The selected one stays selected; C: is by default, or the first one.
    /// </summary>
    public void RefreshDrives()
    {
        var drives = _drives.GetFixedDrives();
        if (drives.SequenceEqual(Drives)) return;

        var before = SelectedDrive?.DriveLetter;
        SelectedDrive = null;
        Drives.Clear();
        foreach (var drive in drives) Drives.Add(drive);
        SelectedDrive = Drives.FirstOrDefault(drive => drive.DriveLetter == before)
            ?? Drives.FirstOrDefault(static drive => drive.DriveLetter == "C:")
            ?? Drives.FirstOrDefault();
        if (before is not null && SelectedDrive is { } now && now.DriveLetter != before) LogDrive(now);
    }

    partial void OnSelectedDriveChanged(DriveItem? oldValue, DriveItem? newValue)
    {
        // From no drive at all, it is the list being filled (RefreshDrives).
        if (oldValue is not null && newValue is not null) LogDrive(newValue);
        ShowFreeSpace();
    }

    private void LogDrive(DriveItem drive) => _log.Log(LogMode.Config, $"Selected drive changed to {drive.DriveLetter}");

    /// <summary>The free space of the selected drive in MB; null when it cannot be read.</summary>
    private double? ReadFreeMb() => SelectedDrive is { } drive ? _drives.GetFreeSpaceMb(drive.DriveLetter) : null;

    /// <summary>Show the free space while there is no session (nothing when it cannot be read).</summary>
    private void ShowFreeSpace() => CurrentFreeText = ReadFreeMb() is { } free ? UnitFormatter.FormatFromMb(free) : string.Empty;

    // ---- The session --------------------------------------------------------------------------------

    /// <summary>The user reset the session, or pressed Reset without any.</summary>
    public event Action? ResetByHand;

    /// <summary>The main button: Start, Pause or Resume.</summary>
    [RelayCommand]
    private void StartOrPauseOrResume()
    {
        switch (State)
        {
            case RunState.Started: PauseTracking(); break;
            case RunState.Paused: ResumeTracking(); break;
            default: StartTracking(); break;
        }
    }

    /// <summary>The Reset button.</summary>
    [RelayCommand]
    private void Reset() => ResetTracking();

    /// <summary>Start a session, by hand or by the automation (likewise below). Nothing from another state.</summary>
    public void StartTracking(bool fromAutomation = false)
    {
        if (State != RunState.Reset || SelectedDrive is not { } drive) return;
        if (ReadFreeMb() is not { } free)
        {
            _log.Log(LogMode.Error, $"The free space of {drive.DriveLetter} cannot be read");
            return;
        }

        _initialFreeMb = free;
        InitialFreeText = CurrentFreeText = UnitFormatter.FormatFromMb(free);
        CurrentDiffText = UnitFormatter.FormatFromMb(0);
        RunClock();
        State = RunState.Started;
        ShowAddedAndDeleted();
        LogAction(fromAutomation, "Started tracking", "Started");
    }

    /// <summary>Pause the session.</summary>
    public void PauseTracking(bool fromAutomation = false)
    {
        if (State != RunState.Started) return;
        _timer.Stop();
        // The session stops here, not at its last refresh, up to a second ago.
        UpdateFigures();
        State = RunState.Paused;
        LogAction(fromAutomation, "Paused tracking", "Paused");
    }

    /// <summary>Resume the paused session.</summary>
    public void ResumeTracking(bool fromAutomation = false)
    {
        if (State != RunState.Paused) return;
        RunClock();
        State = RunState.Started;
        LogAction(fromAutomation, "Resumed tracking", "Resumed");
    }

    /// <summary>End the session, if any, and clear its figures.</summary>
    public void ResetTracking(bool fromAutomation = false)
    {
        // The log keeps the figures that the reset clears, up to now.
        if (fromAutomation && State == RunState.Started) UpdateFigures();
        var cleared = fromAutomation ? Snapshot() : null;

        State = RunState.Reset;
        _currentDiffMb = _peakAddedMb = _peakDeletedMb = 0;
        InitialFreeText = CurrentDiffText = AddedDiffText = DeletedDiffText = string.Empty;
        ShowFreeSpace();
        ShowElapsed(TimeSpan.Zero);
        ShowSpeeds(default);
        _timer.Start();

        if (fromAutomation)
        {
            _log.Log(LogMode.Run, "Reset performed", cleared);
            return;
        }
        _log.Log(LogMode.Manual, "Reset");
        ResetByHand?.Invoke();
    }

    /// <summary>Log what became of the session, with its figures when the automation did it.</summary>
    private void LogAction(bool fromAutomation, string automatic, string manual)
    {
        if (fromAutomation) _log.Log(LogMode.Run, automatic, Snapshot());
        else _log.Log(LogMode.Manual, manual);
    }

    // ---- The figures --------------------------------------------------------------------------------

    /// <summary>Count the time, and measure the speeds, from now on.</summary>
    private void RunClock()
    {
        _lastTick = _clock.GetTimestamp();
        _disk.Start(SelectedDrive!.DriveLetter);
        AimAtNextSecond();
        _timer.Start();
    }

    /// <summary>
    /// Set the timer just past the next whole second of the elapsed time. Re-armed for one second each time,
    /// it would drift by its own delay, and the time shown would skip a second now and then.
    /// </summary>
    private void AimAtNextSecond() => _timer.Interval = TimeSpan.FromMilliseconds(1000d - _elapsed.TotalMilliseconds % 1000d + 15d);

    /// <summary>What the timer does every second.</summary>
    internal void Refresh()
    {
        if (State == RunState.Started)
        {
            UpdateFigures();
            ShowSpeeds(_disk.Sample());
        }
        else
        {
            ShowFreeSpace();
        }
        AimAtNextSecond();
    }

    /// <summary>Bring the time, the free space, the differences and the peaks of the session up to now.</summary>
    private void UpdateFigures()
    {
        var now = _clock.GetTimestamp();
        ShowElapsed(_elapsed + _clock.GetElapsedTime(_lastTick, now));
        _lastTick = now;

        // A drive that cannot be read for a moment (unplugged, not ready) keeps the last figures: taking it
        // for no free space at all would make a peak of it.
        if (ReadFreeMb() is not { } free) return;
        _currentDiffMb = Math.Round(_initialFreeMb - free, 2);
        _peakAddedMb = Math.Max(_peakAddedMb, _currentDiffMb);
        _peakDeletedMb = Math.Max(_peakDeletedMb, -_currentDiffMb);

        CurrentFreeText = UnitFormatter.FormatFromMb(free);
        CurrentDiffText = UnitFormatter.FormatFromMb(_currentDiffMb);
        ShowAddedAndDeleted();
    }

    /// <summary>What Added diff shows and its buttons copy, in MB.</summary>
    private double AddedMb => AddedMax ? _peakAddedMb : Math.Max(_currentDiffMb, 0d);

    /// <summary>What Deleted diff shows and its buttons copy, in MB, above zero.</summary>
    private double DeletedMb => DeletedMax ? _peakDeletedMb : Math.Max(-_currentDiffMb, 0d);

    partial void OnAddedMaxChanged(bool value) => ShowAddedAndDeleted();
    partial void OnDeletedMaxChanged(bool value) => ShowAddedAndDeleted();

    private void ShowAddedAndDeleted()
    {
        if (State == RunState.Reset) return;
        AddedDiffText = UnitFormatter.FormatFromMb(AddedMb);
        DeletedDiffText = UnitFormatter.FormatFromMb(DeletedMb);
    }

    private void ShowElapsed(TimeSpan elapsed)
    {
        _elapsed = elapsed;
        ElapsedText = HmsParser.Format(elapsed);
    }

    private void ShowSpeeds(DiskThroughputSample speeds)
    {
        ReadSpeedText = SpeedText("R", speeds.ReadBytesPerSec);
        WriteSpeedText = SpeedText("W", speeds.WriteBytesPerSec);
    }

    private static string SpeedText(string what, double bytesPerSecond) =>
        string.Create(CultureInfo.InvariantCulture, $"{what}: {Math.Round(bytesPerSecond / (1024d * 1024d))} MB/s");

    /// <summary>The figures of now, for the log and the report.</summary>
    private DriveSnapshot Snapshot()
    {
        var session = State != RunState.Reset;
        return new DriveSnapshot(
            SelectedDrive?.DriveLetter ?? string.Empty,
            InitialFreeText,
            CurrentFreeText,
            session ? _currentDiffMb : null,
            session ? AddedMb : null,
            session ? DeletedMb : null,
            ElapsedText,
            AddedMax,
            DeletedMax);
    }

    // ---- The other buttons --------------------------------------------------------------------------

    /// <summary>
    /// Open or close the Auto panel. The log, whose button is there, closes with it, and comes back with it.
    /// </summary>
    [RelayCommand]
    private void ToggleAutoPanel()
    {
        AutoPanelOpen = !AutoPanelOpen;
        if (!AutoPanelOpen) _logsWereVisible = Logs.IsVisible;
        Logs.IsVisible = AutoPanelOpen && _logsWereVisible;
    }

    [RelayCommand]
    private Task ShowReportAsync()
    {
        if (State == RunState.Started) UpdateFigures();
        return _dialogs.ShowReportAsync(ReportText.Build(Logs.Entries, Snapshot(), _clock.GetLocalNow()));
    }

    /// <summary>Copy a figure in a unit: "Diff:MB", "Added:GB", "Deleted:Bytes"…</summary>
    // Concurrent: the nine Copy buttons share this command, and none is disabled while one copies.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task CopyValueAsync(string figureAndUnit)
    {
        var parts = figureAndUnit.Split(':');
        var mb = parts[0] switch
        {
            "Added" => AddedMb,
            "Deleted" => DeletedMb,
            _ => _currentDiffMb,
        };
        var amount = parts[1] switch
        {
            "Bytes" => UnitFormatter.RoundedBytesFromMb(mb).ToString(CultureInfo.InvariantCulture),
            "GB" => UnitFormatter.Format(mb / 1024d),
            _ => UnitFormatter.Format(mb),
        };
        return _clipboard.SetTextAsync(IncludeUnitOnCopy ? $"{amount} {parts[1]}" : amount);
    }
}
