namespace DiskSpaceTracker.Models;

/// <summary>The state of the session: the title bar shows it, and it says which triggers can act.</summary>
public enum RunState
{
    /// <summary>No session: at start-up, and after a reset.</summary>
    Reset = 0,
    Started = 1,
    Paused = 2,
}
