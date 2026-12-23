using DiskSpaceTracker.Models;
using DiskSpaceTracker.Models.Presets;
using DiskSpaceTracker.ViewModels;
using FluentAssertions;
using Xunit;

namespace DiskSpaceTracker.Tests.ViewModels;

/// <summary>The Presets menu: saving, applying and deleting, and what it says when the file resists.</summary>
public class PresetSelectorViewModelTests
{
    // What is saved is what is applied: every field of the four tabs comes back.
    [Fact]
    public async Task APreset_BringsEveryFieldBack()
    {
        var h = new Harness();
        var random = new Random(5);
        foreach (var tab in h.Panel.Tabs) Fill(tab, random);
        var saved = h.Panel.Tabs.Select(State).ToList();
        saved.Should().OnlyHaveUniqueItems();
        await SaveAsync(h, "mine");

        foreach (var tab in h.Panel.Tabs) Fill(tab, random);
        h.Panel.Tabs.Select(State).Should().NotIntersectWith(saved);
        await h.Presets.ApplyAsync("mine");
        h.Panel.Tabs.Select(State).Should().Equal(saved);
    }

    private static async Task SaveAsync(Harness h, string name)
    {
        h.Presets.BeginSaveCommand.Execute(null);
        h.Presets.NewName = name;
        await h.Presets.ConfirmSaveCommand.ExecuteAsync(null);
    }

    private static void Fill(AutomationTabViewModel tab, Random random)
    {
        bool Flag() => random.Next(2) == 0;
        string Text() => random.Next().ToString();
        var c = tab.Conditions;
        foreach (var condition in c.All) condition.IsEnabled = Flag();
        (tab.IsActive, tab.AllConditions) = (Flag(), Flag());
        (tab.AfterActions.Loop, tab.AfterActions.Bip, tab.AfterActions.Restart) = (Flag(), Flag(), Flag());
        (c.WaitTime.Time, c.Execute.Path) = (Text(), Text());
        (c.FileExist.Path, c.FileExist.ShouldExist, c.FileLocked.Path, c.FileLocked.ShouldBeUsed) = (Text(), Flag(), Text(), Flag());
        (c.ProcessExist.Name, c.ProcessExist.ShouldExist) = (Text(), Flag());
        (c.Registry.Key, c.Registry.Value, c.Registry.Data, c.Registry.ShouldExist) = (Text(), Text(), Text(), Flag());
        (c.TextFile.Path, c.TextFile.Content, c.TextFile.LineNumber, c.TextFile.Comparison) = (Text(), Text(), Text(), (ComparisonOperator)random.Next(6));
    }

    private static string State(AutomationTabViewModel tab)
    {
        var c = tab.Conditions;
        return string.Join('|',
            string.Concat(c.All.Select(static condition => condition.IsEnabled ? 1 : 0)), tab.IsActive, tab.AllConditions,
            tab.AfterActions.Loop, tab.AfterActions.Bip, tab.AfterActions.Restart, c.WaitTime.Time, c.Execute.Path,
            c.FileExist.Path, c.FileExist.ShouldExist, c.FileLocked.Path, c.FileLocked.ShouldBeUsed, c.ProcessExist.Name, c.ProcessExist.ShouldExist,
            c.Registry.Key, c.Registry.Value, c.Registry.Data, c.Registry.ShouldExist,
            c.TextFile.Path, c.TextFile.Content, c.TextFile.LineNumber, c.TextFile.Comparison);
    }

    // A tab missing from the file takes the defaults, whatever it held.
    [Fact]
    public async Task ATabThePresetLacks_TakesTheDefaults()
    {
        var h = new Harness();
        var defaults = State(h.Panel.PauseTab);
        Fill(h.Panel.PauseTab, new Random(1));
        var data = new PresetData();
        data.Items["bare"] = new PresetEntry();
        h.Store.Save(data);
        await h.Presets.ApplyAsync("bare");
        State(h.Panel.PauseTab).Should().Be(defaults);
    }

    // The menu lists the names in alphabetical order; a name that is there already is overwritten, whatever
    // its case, and takes the new spelling.
    [Fact]
    public async Task Saving_ListsTheName_AndOverwritesItsPreset()
    {
        var h = new Harness();
        await SaveAsync(h, " nightly ");
        await SaveAsync(h, "Backup");
        h.Presets.PresetNames.Should().Equal("Backup", "nightly");
        h.Presets.IsNaming.Should().BeFalse();

        h.Presets.BeginSaveCommand.Execute(null);
        h.Presets.ConfirmSaveCommand.CanExecute(null).Should().BeFalse("no name is typed");
        h.Presets.SaveLabel.Should().Be("Save");
        h.Presets.NewName = "Nightly";
        h.Presets.SaveLabel.Should().Be("Overwrite");
        await h.Presets.ConfirmSaveCommand.ExecuteAsync(null);
        h.Presets.PresetNames.Should().Equal("Backup", "Nightly");

        await h.Presets.DeleteAsync("Backup");
        h.Presets.PresetNames.Should().Equal("Nightly");
        h.Dialogs.Messages.Should().BeEmpty();
    }

    // A preset deleted from the file meanwhile (another instance, a hand edit): the menu says so.
    [Fact]
    public async Task APresetThatIsGone_IsSaid()
    {
        var h = new Harness();
        await SaveAsync(h, "mine");
        h.Store.Save(new PresetData());
        await h.Presets.ApplyAsync("mine");
        h.Dialogs.Messages.Should().Equal("Preset 'mine' is no longer in presets.json.");
        h.Presets.PresetNames.Should().BeEmpty();
    }

    // A preset that cannot be written: the user is told, and the name stays in its box, to try again.
    [Fact]
    public async Task ASaveThatFails_KeepsTheName()
    {
        var h = new Harness(store: new StubStore { SaveFails = true });
        await SaveAsync(h, "mine");
        h.Dialogs.Messages.Should().Equal("Preset 'mine' could not be saved: read-only");
        (h.Presets.IsNaming, h.Presets.NewName).Should().Be((true, "mine"));
    }

    // A list that cannot be read again leaves no stale "Overwrite" in the name editor.
    [Fact]
    public void FailedReload_UpdatesTheSaveButton()
    {
        var store = new StubStore();
        var data = new PresetData();
        data.Items["mine"] = new PresetEntry();
        store.Save(data);
        var h = new Harness(store: store);
        h.Presets.Reload();
        h.Presets.BeginSaveCommand.Execute(null);
        h.Presets.NewName = "MINE";
        h.Presets.SaveLabel.Should().Be("Overwrite");

        store.LoadFails = true;
        var changed = new List<string?>();
        h.Presets.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        h.Presets.Reload();
        changed.Should().Contain(nameof(PresetSelectorViewModel.SaveLabel));
        h.Presets.SaveLabel.Should().Be("Save");
    }

    // presets.json that cannot be read: nothing is saved over it, and the user is told.
    [Fact]
    public async Task UnreadablePresets_AreNotOverwritten()
    {
        var store = new StubStore { LoadFails = true };
        var h = new Harness(store: store);
        h.Presets.BeginSaveCommand.Execute(null);
        h.Presets.NewName = "mine";

        await h.Presets.ConfirmSaveCommand.ExecuteAsync(null);
        await h.Presets.DeleteAsync("other");
        await h.Presets.ApplyAsync("other");

        store.Saves.Should().Be(0);
        h.Dialogs.Messages.Should().HaveCount(3).And.OnlyContain(static m => m.Contains("presets.json could not be read"));
    }
}
