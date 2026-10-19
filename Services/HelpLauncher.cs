using System;
using System.Diagnostics;
using System.IO;

namespace DiskSpaceTracker.Services;

/// <summary>
/// Opens the documentation in the default browser. The page (docs/help.html, English and French) is
/// embedded in the executable: it is written to %TEMP%\Disk_Space_Tracker\ (again on every opening, so
/// it always matches the running version), then opened through the shell. Nothing is downloaded.
/// </summary>
public static class HelpLauncher
{
    /// <summary>LogicalName of the embedded page (DiskSpaceTracker.csproj).</summary>
    private const string ResourceName = "help.html";

    private const string PageName = "Disk Space Tracker - Help.html";

    /// <summary>Write the page and open it. Throws when either fails: the caller tells the user.</summary>
    public static void Open()
    {
        var path = WritePage(Path.Combine(Path.GetTempPath(), "Disk_Space_Tracker"));
        using var browser = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }

    /// <summary>Write the embedded page into <paramref name="directory"/> and return its path.</summary>
    public static string WritePage(string directory)
    {
        using var page = typeof(HelpLauncher).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException("The help page is missing from the executable.");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, PageName);
        try
        {
            using var file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read);
            page.CopyTo(file);
        }
        catch (IOException) when (File.Exists(path))
        {
            // Another instance is writing the same page at this very moment: open that one.
        }
        return path;
    }
}
