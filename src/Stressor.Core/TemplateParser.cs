namespace Stressor.Core;

using System.Text;

/// <summary>Parses template syntax for environment and built-in placeholders.</summary>
public static class TemplateParser
{
    /// <summary>Parses a template string into segments.</summary>
    public static ParsedTemplate Parse(string text)
    {
        var segments = new List<TemplateSegment>();
        var literal = new StringBuilder();
        var i = 0;

        while (i < text.Length)
        {
            if (text[i] == '$' && i + 2 < text.Length && text[i + 1] == '$' && text[i + 2] == '{')
            {
                literal.Append("${");
                i += 3;
                continue;
            }

            if (text[i] == '$' && i + 1 < text.Length && text[i + 1] == '{')
            {
                var end = text.IndexOf('}', i + 2);
                if (end < 0)
                {
                    literal.Append("${");
                    i += 2;
                    continue;
                }

                FlushLiteral();
                var name = text[(i + 2)..end];
                segments.Add(new EnvironmentTemplateSegment(name));
                i = end + 1;
                continue;
            }

            if (text[i] == '{' && i + 3 < text.Length && text[i + 1] == '{' && text[i + 2] == '{' && text[i + 3] == '{')
            {
                literal.Append("{{");
                i += 4;
                continue;
            }

            if (text[i] == '{' && i + 1 < text.Length && text[i + 1] == '{')
            {
                var end = text.IndexOf("}}", i + 2, StringComparison.Ordinal);
                if (end < 0)
                {
                    literal.Append("{{");
                    i += 2;
                    continue;
                }

                FlushLiteral();
                var name = text[(i + 2)..end];
                segments.Add(new BuiltInTemplateSegment(name));
                i = end + 2;
                continue;
            }

            literal.Append(text[i]);
            i++;
        }

        FlushLiteral();
        return new ParsedTemplate(segments);

        void FlushLiteral()
        {
            if (literal.Length == 0)
            {
                return;
            }

            segments.Add(new LiteralTemplateSegment(literal.ToString()));
            literal.Clear();
        }
    }
}
