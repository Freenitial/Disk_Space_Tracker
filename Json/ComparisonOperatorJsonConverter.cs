using System.Text.Json;
using System.Text.Json.Serialization;
using DiskSpaceTracker.Models;

namespace DiskSpaceTracker.Json;

/// <summary>
/// Reads the comparison of a preset, written as its number (as the application does), its name ("Contains", in
/// any case) or its button ("*", "!=", "Starts"…). Anything else is "=": a value edited by hand never makes
/// the whole presets.json invalid.
/// </summary>
public sealed class ComparisonOperatorJsonConverter : JsonConverter<ComparisonOperator>
{
    public override ComparisonOperator Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Number when reader.TryGetInt32(out var number) && Enum.IsDefined((ComparisonOperator)number):
                return (ComparisonOperator)number;
            case JsonTokenType.String:
                return Parse(reader.GetString()!.Trim());
            default:
                // An object or an array is skipped whole.
                reader.Skip();
                return ComparisonOperator.Equal;
        }
    }

    private static ComparisonOperator Parse(string text) => text.ToLowerInvariant() switch
    {
        "!=" => ComparisonOperator.NotEqual,
        "*" => ComparisonOperator.Contains,
        "!*" => ComparisonOperator.NotContains,
        "starts" => ComparisonOperator.StartsWith,
        "ends" => ComparisonOperator.EndsWith,
        // A name, or a number in quotes.
        _ => Enum.TryParse<ComparisonOperator>(text, ignoreCase: true, out var named) && Enum.IsDefined(named) ? named : ComparisonOperator.Equal,
    };

    public override void Write(Utf8JsonWriter writer, ComparisonOperator value, JsonSerializerOptions options) =>
        writer.WriteNumberValue((int)value);
}
