namespace Stressor.Core;

using System.Globalization;
using System.Text;

/// <summary>Renders built-in placeholders for a single HTTP request.</summary>
public sealed class RequestTemplateRenderer : IRequestTemplateRenderer
{
    /// <summary>Materializes the template using built-in values for this request.</summary>
    public string Render(ParsedTemplate template, RequestTemplateContext context, bool jsonEscapeBuiltInValues)
    {
        var builder = new StringBuilder();

        foreach (var segment in template.Segments)
        {
            switch (segment)
            {
                case LiteralTemplateSegment literal:
                    builder.Append(literal.Text);
                    break;
                case BuiltInTemplateSegment builtIn:
                    var value = FormatBuiltIn(builtIn.Name, context);
                    builder.Append(jsonEscapeBuiltInValues ? TemplateJsonEscaper.Escape(value) : value);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(template));
            }
        }

        return builder.ToString();
    }

    private static string FormatBuiltIn(string name, RequestTemplateContext context)
    {
        TemplateBuiltInNames.ThrowIfUnknown(name);
        return name switch
        {
            TemplateBuiltInNames.Uuid => context.Uuid.ToString("D", CultureInfo.InvariantCulture),
            TemplateBuiltInNames.SessionIndex => context.SessionIndex.ToString(CultureInfo.InvariantCulture),
            TemplateBuiltInNames.Cycle => context.Cycle.ToString(CultureInfo.InvariantCulture),
            TemplateBuiltInNames.Request => context.Request.ToString(CultureInfo.InvariantCulture),
            TemplateBuiltInNames.Timestamp => FormatTimestamp(context.Timestamp),
            _ => throw new InvalidOperationException($"Unknown built-in '{name}'.")
        };
    }

    private static string FormatTimestamp(DateTimeOffset timestamp)
    {
        var utc = timestamp.ToUniversalTime();
        return utc.ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'", CultureInfo.InvariantCulture);
    }
}
