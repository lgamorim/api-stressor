namespace Stressor.Core;

using System.Text;

/// <summary>Resolves environment placeholders at startup.</summary>
public static class TemplateCompiler
{
    /// <summary>Substitutes environment placeholders and leaves built-ins as <c>{{name}}</c> text.</summary>
    public static string SubstituteEnvironmentInText(
        ParsedTemplate template,
        IEnvironmentVariableReader environment,
        bool jsonEscapeReplacementValues)
    {
        var compiled = CompileEnvironment(template, environment, jsonEscapeReplacementValues);
        return FormatUnresolvedBuiltIns(compiled);
    }

    /// <summary>Substitutes environment placeholders in a template string.</summary>
    public static string SubstituteEnvironmentInText(
        string text,
        IEnvironmentVariableReader environment,
        bool jsonEscapeReplacementValues) =>
        SubstituteEnvironmentInText(
            TemplateParser.Parse(text),
            environment,
            jsonEscapeReplacementValues);

    /// <summary>Replaces environment segments with literal values.</summary>
    /// <param name="template">Parsed template from <see cref="TemplateParser"/>.</param>
    /// <param name="environment">Environment variable source.</param>
    /// <param name="jsonEscapeReplacementValues">When true, replacement values are JSON-escaped for use inside JSON bodies.</param>
    public static ParsedTemplate CompileEnvironment(
        ParsedTemplate template,
        IEnvironmentVariableReader environment,
        bool jsonEscapeReplacementValues)
    {
        var result = new List<TemplateSegment>();

        foreach (var segment in template.Segments)
        {
            switch (segment)
            {
                case LiteralTemplateSegment literal:
                    result.Add(literal);
                    break;
                case BuiltInTemplateSegment builtIn:
                    result.Add(builtIn);
                    break;
                case EnvironmentTemplateSegment env:
                    {
                        var value = environment.GetValue(env.Name);
                        if (value is null)
                        {
                            throw new TemplateValidationException($"Environment variable '{env.Name}' is not set.");
                        }

                        var literalValue = jsonEscapeReplacementValues ? TemplateJsonEscaper.Escape(value) : value;
                        result.Add(new LiteralTemplateSegment(literalValue));
                        break;
                    }
                default:
                    throw new ArgumentOutOfRangeException(nameof(template));
            }
        }

        return new ParsedTemplate(result);
    }

    private static string FormatUnresolvedBuiltIns(ParsedTemplate compiled)
    {
        var builder = new StringBuilder();
        foreach (var segment in compiled.Segments)
        {
            switch (segment)
            {
                case LiteralTemplateSegment literal:
                    builder.Append(literal.Text);
                    break;
                case BuiltInTemplateSegment builtIn:
                    builder.Append("{{").Append(builtIn.Name).Append("}}");
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(compiled));
            }
        }

        return builder.ToString();
    }
}
