using System.Text.Json.Serialization;
using DiskSpaceTracker.Models.Presets;

namespace DiskSpaceTracker.Json;

/// <summary>
/// Reads and writes <c>presets.json</c> with code generated at compile time (Native AOT has no reflection to
/// do it). The file is indented, and its property names are read without regard to case: it can be edited
/// by hand.
/// </summary>
[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNameCaseInsensitive = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(PresetData))]
public sealed partial class PresetJsonContext : JsonSerializerContext;
