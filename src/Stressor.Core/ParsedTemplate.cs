namespace Stressor.Core;

using System.Text;

/// <summary>A template string split into literal and placeholder segments.</summary>
/// <param name="Segments">Ordered segments that compose the template.</param>
public sealed record ParsedTemplate(IReadOnlyList<TemplateSegment> Segments)
{
    /// <summary>Whether any segment is resolved per request.</summary>
    public bool HasBuiltInSegments
    {
        get
        {
            foreach (var segment in Segments)
            {
                if (segment is BuiltInTemplateSegment)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Constant text when the template has no per-request segments.</summary>
    public string? FixedValue
    {
        get
        {
            if (HasBuiltInSegments)
            {
                return null;
            }

            var builder = new StringBuilder();
            foreach (var segment in Segments)
            {
                if (segment is not LiteralTemplateSegment literal)
                {
                    throw new InvalidOperationException("Templates without built-ins must contain only literal segments.");
                }

                builder.Append(literal.Text);
            }

            return builder.ToString();
        }
    }
}
