using DiskSpaceTracker.Models;

namespace DiskSpaceTracker.Services;

/// <summary>The "Analyze text file" condition.</summary>
public interface ITextFileAnalyzer
{
    /// <summary>
    /// Whether one of the chosen lines (or none of them, for != and !*) compares with the text as asked.
    /// False when the file cannot be read or the line selection is not one.
    /// </summary>
    /// <param name="filePath">The file.</param>
    /// <param name="text">The text to look for, as typed.</param>
    /// <param name="lines">The lines to look at (see <see cref="Helpers.LineSelectorParser"/>).</param>
    /// <param name="comparison">How a line compares with the text.</param>
    bool Test(string filePath, string text, string lines, ComparisonOperator comparison);
}
