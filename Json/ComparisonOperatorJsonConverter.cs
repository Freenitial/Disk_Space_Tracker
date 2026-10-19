using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using DiskSpaceTracker.Models;

namespace DiskSpaceTracker.Json;

/// <summary>
/// Reads the text-file comparison of a preset written as its number (what the application writes), its
/// name ("Contains", any case) or its radio label ("*", "!=", "Starts"…); anything else is "=". A
/// hand-edited value thus never makes the whole presets.json invalid. Written as its number, as before.
/// </summary>
public sealed class ComparisonOperatorJsonConverter : JsonConverter<ComparisonOperator>
{
    public override ComparisonOperator Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Number:
                return reader.TryGetInt32(out var n) && Enum.IsDefined((ComparisonOperator)n)
                    ? (ComparisonOperator)n
                    : ComparisonOperator.Equal;
            case JsonTokenType.String:
                var text = reader.GetString()?.Trim() ?? string.Empty;
                return text switch
                {
                    "=" => ComparisonOperator.Equal,
                    "!=" => ComparisonOperator.NotEqual,
                    "*" => ComparisonOperator.Contains,
                    "!*" => ComparisonOperator.NotContains,
                    _ when text.Equals("Starts", StringComparison.OrdinalIgnoreCase) => ComparisonOperator.StartsWith,
                    _ when text.Equals("Ends", StringComparison.OrdinalIgnoreCase) => ComparisonOperator.EndsWith,
                    _ when Enum.TryParse<ComparisonOperator>(text, ignoreCase: true, out var named)
                           && Enum.IsDefined(named) && !int.TryParse(text, out _) => named,
                    _ when int.TryParse(text, out var number) && Enum.IsDefined((ComparisonOperator)number) => (ComparisonOperator)number,
                    _ => ComparisonOperator.Equal,
                };
            default:
                // null, true/false, an object or an array: skip it whole.
                reader.Skip();
                return ComparisonOperator.Equal;
        }
    }

    public override void Write(Utf8JsonWriter writer, ComparisonOperator value, JsonSerializerOptions options)
        => writer.WriteNumberValue((int)value);
}
