namespace DiskSpaceTracker.Models;

/// <summary>How "Analyze text file" compares the lines chosen with the text. The numbers are stored in
/// presets.json: keep them.</summary>
public enum ComparisonOperator
{
    /// <summary>"=": one of the lines is the text.</summary>
    Equal = 0,

    /// <summary>"*": one of the lines holds it.</summary>
    Contains = 1,

    /// <summary>"!=": none is the text.</summary>
    NotEqual = 2,

    /// <summary>"!*": none holds it.</summary>
    NotContains = 3,

    /// <summary>"Starts": one of the lines starts with it.</summary>
    StartsWith = 4,

    /// <summary>"Ends": one of the lines ends with it.</summary>
    EndsWith = 5,
}
