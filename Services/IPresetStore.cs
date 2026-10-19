using DiskSpaceTracker.Models.Presets;

namespace DiskSpaceTracker.Services;

/// <summary>
/// Persistence for the named presets. Stored as JSON next to the executable; serialization
/// goes through <see cref="DiskSpaceTracker.Json.PresetJsonContext"/> for AOT safety.
/// </summary>
public interface IPresetStore
{
    /// <summary>
    /// Load all presets: an empty container when the file is missing or not valid JSON (it is then
    /// set aside). Throws when the file exists but cannot be read (locked, offline): saving an empty
    /// list over it would lose its presets.
    /// </summary>
    PresetData Load();

    /// <summary>Save the given preset collection, overwriting the on-disk file.</summary>
    void Save(PresetData data);
}
