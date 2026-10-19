using System;
using System.IO;
using DiskSpaceTracker.Models.Presets;
using DiskSpaceTracker.Services;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace DiskSpaceTracker.Tests.Services;

public class JsonPresetStoreTests
{
    [Fact]
    public void SaveThenLoad_RoundTrips_AndLeavesNoTempFile()
    {
        var store = new JsonPresetStore(NullLogger<JsonPresetStore>.Instance);
        store.Save(new PresetData());

        var path = Path.Combine(AppContext.BaseDirectory, "presets.json");
        File.Exists(path).Should().BeTrue();
        File.Exists(path + ".tmp").Should().BeFalse(); // temp swapped in atomically, not left behind

        store.Load().Should().NotBeNull();
    }

    // A file that is not valid JSON is set aside, so the next save does not destroy those presets.
    [Fact]
    public void Load_InvalidFile_IsSetAside()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "presets.json");
        File.WriteAllText(path, "{ not json");
        try
        {
            var store = new JsonPresetStore(NullLogger<JsonPresetStore>.Instance);
            store.Load().Items.Should().BeEmpty();
            File.Exists(path).Should().BeFalse();
            File.ReadAllText(path + ".invalid").Should().Be("{ not json");
        }
        finally
        {
            File.Delete(path + ".invalid");
        }
    }

    // Property names are read without regard to case (a hand-edited file).
    [Fact]
    public void Load_PropertyNamesInAnyCase()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "presets.json");
        File.WriteAllText(path, """{ "Items": { "p": { "Toggles": { "Start": true } } } }""");
        try
        {
            var store = new JsonPresetStore(NullLogger<JsonPresetStore>.Instance);
            store.Load().Items["p"].Toggles.Start.Should().BeTrue();
        }
        finally
        {
            File.Delete(path);
        }
    }

    // The comparison is read as written by hand (its name or its radio label), never making the whole
    // file invalid; preset names and tab names ignore case.
    [Fact]
    public void Load_HandWrittenComparisons_AndNamesInAnyCase()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "presets.json");
        File.WriteAllText(path, """
            { "items": {
                "Backup": { "tabs": { "START (IF RESET)": { "conditions": { "textFile": { "comparison": "contains" } } } } },
                "b": { "tabs": { "Reset": { "conditions": { "textFile": { "comparison": "!*" } } } } },
                "c": { "tabs": { "Reset": { "conditions": { "textFile": { "comparison": 4 } } } } },
                "d": { "tabs": { "Reset": { "conditions": { "textFile": { "comparison": "nonsense" } } } } },
                "e": { "tabs": { "Reset": { "conditions": { "textFile": { "comparison": 42 } } } } }
            } }
            """);
        try
        {
            var data = new JsonPresetStore(NullLogger<JsonPresetStore>.Instance).Load();
            data.Items["backup"].Tabs["Start (if reset)"].Conditions.TextFile.Comparison.Should().Be(Models.ComparisonOperator.Contains);
            data.Items["B"].Tabs["reset"].Conditions.TextFile.Comparison.Should().Be(Models.ComparisonOperator.NotContains);
            data.Items["c"].Tabs["Reset"].Conditions.TextFile.Comparison.Should().Be(Models.ComparisonOperator.StartsWith);
            data.Items["d"].Tabs["Reset"].Conditions.TextFile.Comparison.Should().Be(Models.ComparisonOperator.Equal);
            data.Items["e"].Tabs["Reset"].Conditions.TextFile.Comparison.Should().Be(Models.ComparisonOperator.Equal);
            File.Exists(path + ".invalid").Should().BeFalse();
        }
        finally
        {
            File.Delete(path);
        }
    }

    // A second invalid file does not overwrite the first one set aside.
    [Fact]
    public void Load_InvalidFiles_AreSetAsideSideBySide()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "presets.json");
        var store = new JsonPresetStore(NullLogger<JsonPresetStore>.Instance);
        try
        {
            File.WriteAllText(path, "{ first");
            store.Load();
            File.WriteAllText(path, "{ second");
            store.Load();
            File.ReadAllText(path + ".invalid").Should().Be("{ first");
            File.ReadAllText(path + ".invalid2").Should().Be("{ second");
        }
        finally
        {
            File.Delete(path + ".invalid");
            File.Delete(path + ".invalid2");
        }
    }

    // A file that exists but cannot be read is not taken for an empty list (a save would then lose
    // its presets): Load throws.
    [Fact]
    public void Load_UnreadableFile_Throws()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "presets.json");
        var store = new JsonPresetStore(NullLogger<JsonPresetStore>.Instance);
        store.Save(new PresetData());
        try
        {
            using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
                store.Invoking(static s => s.Load()).Should().Throw<IOException>();
            store.Load().Should().NotBeNull();
        }
        finally
        {
            File.Delete(path);
        }
    }

    // Valid JSON with nulls (a hand edit): null entries are dropped, other nulls take their defaults.
    [Fact]
    public void Load_NullsTakeTheirDefaults()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "presets.json");
        var store = new JsonPresetStore(NullLogger<JsonPresetStore>.Instance);
        try
        {
            File.WriteAllText(path, """{ "items": null }""");
            store.Load().Items.Should().BeEmpty();

            File.WriteAllText(path, """
                { "items": { "A": null, "B": { "toggles": null, "tabs": { "Reset": null,
                  "Start (if reset)": { "after": null, "conditions": { "waitTime": null, "execute": { "path": null } } } } } } }
                """);
            var data = store.Load();
            data.Items.Keys.Should().Equal("B");
            var entry = data.Items["B"];
            entry.Toggles.Should().NotBeNull();
            entry.Tabs.Keys.Should().Equal("Start (if reset)");
            var tab = entry.Tabs["Start (if reset)"];
            tab.After.Should().NotBeNull();
            tab.Conditions.WaitTime.Should().NotBeNull();
            tab.Conditions.Execute.Path.Should().BeEmpty();
            tab.Conditions.TextFile.Content.Should().BeEmpty();
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Save_Twice_HitsAtomicReplacePath()
    {
        var store = new JsonPresetStore(NullLogger<JsonPresetStore>.Instance);
        store.Save(new PresetData());
        store.Save(new PresetData()); // second save replaces the existing file via File.Replace
        store.Load().Should().NotBeNull();
        File.Exists(Path.Combine(AppContext.BaseDirectory, "presets.json") + ".tmp").Should().BeFalse();
    }
}
