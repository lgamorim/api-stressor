namespace Stressor.Core;

using System.Text.Encodings.Web;
using System.Text.Json;

/// <summary>JSON-escapes values substituted into payload templates.</summary>
internal static class TemplateJsonEscaper
{
    private static readonly JsonSerializerOptions Options = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>Escapes a string for insertion inside a JSON string literal.</summary>
    public static string Escape(string value)
    {
        var encoded = JsonSerializer.Serialize(value, Options);
        return encoded[1..^1];
    }
}
