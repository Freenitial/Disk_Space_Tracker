namespace DiskSpaceTracker.Models;

/// <summary>
/// The lines of a file chosen by "At line n°", as ranges sorted and merged. When
/// <see cref="IsValid"/> is false a part of the text could not be read: nothing is chosen.
/// </summary>
/// <param name="IsValid">Whether every part of the text could be read.</param>
/// <param name="Lines">Lines counted from the first one (1); an open range ends at <see cref="Open"/>.</param>
/// <param name="LastLines">Lines counted from the last one (1).</param>
public sealed record LineSelector(
    bool IsValid,
    IReadOnlyList<(int First, int Last)> Lines,
    IReadOnlyList<(int First, int Last)> LastLines)
{
    /// <summary>The end of a range that goes on to the end of the file.</summary>
    public const int Open = int.MaxValue;
}
