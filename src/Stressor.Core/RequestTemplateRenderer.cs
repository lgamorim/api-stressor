namespace Stressor.Core;

using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

/// <summary>Renders built-in placeholders for a single HTTP request.</summary>
public sealed class RequestTemplateRenderer : IRequestTemplateRenderer
{
    private static readonly JsonSerializerOptions JsonEscapeOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly IUuidGenerator _uuidGenerator;

    /// <summary>Creates a renderer with the given UUID source.</summary>
    public RequestTemplateRenderer(IUuidGenerator uuidGenerator)
    {
        _uuidGenerator = uuidGenerator;
    }

    /// <summary>Materializes the template using built-in values for this request.</summary>
    public string Render(EnvCompiledTemplate template, RequestTemplateContext context, bool jsonEscapeBuiltInValues)
    {
        var uuid = _uuidGenerator.Next();
        var builder = new StringBuilder();

        foreach (var segment in template.Segments)
        {
            switch (segment)
            {
                case LiteralTemplateSegment literal:
                    builder.Append(literal.Text);
                    break;
                case BuiltInTemplateSegment builtIn:
                    var value = FormatBuiltIn(builtIn.Name, context, uuid);
                    builder.Append(jsonEscapeBuiltInValues ? JsonEscape(value) : value);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(template));
            }
        }

        return builder.ToString();
    }

    private static string FormatBuiltIn(string name, RequestTemplateContext context, Guid uuid) =>
        name switch
        {
            TemplateBuiltInNames.Uuid => uuid.ToString("D", CultureInfo.InvariantCulture),
            TemplateBuiltInNames.SessionIndex => context.SessionIndex.ToString(CultureInfo.InvariantCulture),
            TemplateBuiltInNames.Cycle => context.Cycle.ToString(CultureInfo.InvariantCulture),
            TemplateBuiltInNames.Request => context.Request.ToString(CultureInfo.InvariantCulture),
            TemplateBuiltInNames.Timestamp => FormatTimestamp(context.Timestamp),
            _ => throw new TemplateValidationException($"Unknown built-in placeholder '{{{{{name}}}}}'.")
        };

    private static string FormatTimestamp(DateTimeOffset timestamp)
    {
        var utc = timestamp.ToUniversalTime();
        return utc.ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'", CultureInfo.InvariantCulture);
    }

    private static string JsonEscape(string value)
    {
        var encoded = JsonSerializer.Serialize(value, JsonEscapeOptions);
        return encoded[1..^1];
    }
}
