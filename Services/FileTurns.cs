namespace DiskSpaceTracker.Services;

/// <summary>
/// Whose turn it is to open a file, among the checks under way: two triggers can be checked at the same time, when
/// one takes long. "File locked" is alone with a file, or it would take a reading of ours for another program's use,
/// and "Analyze text file" would be refused the file. Readings go together, and different files never wait for one another.
/// </summary>
internal static class FileTurns
{
    private const int Alone = -1;

    /// <summary>The files taken, by full path: how many readings of each, or <see cref="Alone"/>.</summary>
    private static readonly Dictionary<string, int> Taken = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Wait for a file, and keep it until the turn is disposed of.</summary>
    public static Turn Take(string path, bool alone)
    {
        path = Path.GetFullPath(path);
        lock (Taken)
        {
            int readings;
            while ((readings = Taken.GetValueOrDefault(path)) == Alone || (alone && readings > 0)) Monitor.Wait(Taken);
            Taken[path] = alone ? Alone : readings + 1;
        }
        return new Turn(path);
    }

    public readonly struct Turn(string path) : IDisposable
    {
        public void Dispose()
        {
            lock (Taken)
            {
                if (Taken[path] > 1) Taken[path]--;
                else Taken.Remove(path);
                Monitor.PulseAll(Taken);
            }
        }
    }
}
