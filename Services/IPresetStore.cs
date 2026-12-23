using DiskSpaceTracker.Models.Presets;

namespace DiskSpaceTracker.Services;

/// <summary>Keeps the named presets.</summary>
public interface IPresetStore
{
    /// <summary>
    /// Read every preset: none when the file is missing or is not valid. Throws when the file is there but
    /// cannot be read (locked, offline): saving an empty list over it would lose its presets.
    /// </summary>
    PresetData Load();

    /// <summary>Write every preset over the previous file. Throws when it cannot be written.</summary>
    void Save(PresetData data);
}
