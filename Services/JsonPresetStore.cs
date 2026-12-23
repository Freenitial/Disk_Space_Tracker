using System.Text.Json;
using DiskSpaceTracker.Json;
using DiskSpaceTracker.Models;
using DiskSpaceTracker.Models.Presets;

namespace DiskSpaceTracker.Services;

/// <summary>
/// Keeps the presets in <c>presets.json</c>, next to the executable. A missing file is an empty list; one
/// that is not valid JSON is set aside; one that cannot be read makes <see cref="Load"/> throw, so that
/// nothing is saved over the presets it holds. The log tells of both.
/// </summary>
public sealed class JsonPresetStore(ILogService log) : IPresetStore
{
    private readonly string _path = Path.Combine(AppContext.BaseDirectory, "presets.json");

    public PresetData Load()
    {
        if (!File.Exists(_path)) return new PresetData();
        try
        {
            return Read();
        }
        catch (Exception ex)
        {
            log.Log(LogMode.Error, $"presets.json could not be read: {ex.Message}");
            throw;
        }
    }

    private PresetData Read()
    {
        try
        {
            using var file = File.OpenRead(_path);
            var data = JsonSerializer.Deserialize(file, PresetJsonContext.Default.PresetData);
            return (data ?? new PresetData()).WithoutNullEntries();
        }
        catch (JsonException ex)
        {
            SetAside(ex);
            return new PresetData();
        }
    }

    /// <summary>
    /// Rename a file that is not valid JSON (a hand edit gone wrong) to presets.json.invalid, or
    /// .invalid2, .invalid3… when there is one already: the next save does not overwrite the only copy of
    /// those presets.
    /// </summary>
    private void SetAside(JsonException reason)
    {
        var aside = _path + ".invalid";
        for (var n = 2; File.Exists(aside); n++) aside = $"{_path}.invalid{n}";
        File.Move(_path, aside);
        log.Log(LogMode.Error, $"presets.json is not valid ({reason.Message}): renamed {Path.GetFileName(aside)}");
    }

    public void Save(PresetData data)
    {
        // Written beside, then put in place in one go: a crash meanwhile leaves the previous file whole.
        var written = _path + ".tmp";
        try
        {
            using (var file = File.Create(written))
            {
                JsonSerializer.Serialize(file, data, PresetJsonContext.Default.PresetData);
                file.Flush(flushToDisk: true);
            }
            File.Move(written, _path, overwrite: true);
        }
        catch
        {
            try { File.Delete(written); } catch { /* the first failure is the one to tell */ }
            throw;
        }
    }
}
