using System;
using System.IO;
using DiskSpaceTracker.Services;
using FluentAssertions;
using Xunit;

namespace DiskSpaceTracker.Tests.Services;

public class HelpLauncherTests
{
    // The page ships inside the executable, in both languages, and loads nothing from the network.
    [Fact]
    public void WritePage_WritesTheEmbeddedBilingualOfflinePage()
    {
        var dir = Path.Combine(Path.GetTempPath(), "dst help " + Guid.NewGuid().ToString("N"));
        try
        {
            var path = HelpLauncher.WritePage(dir);

            File.Exists(path).Should().BeTrue();
            var html = File.ReadAllText(path);
            html.Should().StartWith("<!doctype html>");
            html.Should().Contain("data-l=\"en\"").And.Contain("data-l=\"fr\"");
            html.Should().NotContain("src=\"http").And.NotContain("@LOGO@");
            // The page shows the version that wrote it.
            HelpLauncher.Version.Should().MatchRegex(@"^\d+\.\d+\.\d+$");
            html.Should().NotContain("{{VERSION}}").And.Contain("v" + HelpLauncher.Version);
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* best effort */ }
        }
    }
}
