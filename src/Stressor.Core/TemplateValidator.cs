namespace Stressor.Core;

/// <summary>Validates parsed template references.</summary>
public static class TemplateValidator
{
    /// <summary>Throws when the template references an unknown built-in.</summary>
    public static void ValidateBuiltIns(ParsedTemplate template)
    {
        foreach (var segment in template.Segments)
        {
            if (segment is not BuiltInTemplateSegment builtIn)
            {
                continue;
            }

            if (!TemplateBuiltInNames.All.Contains(builtIn.Name))
            {
                throw new TemplateValidationException($"Unknown built-in placeholder '{{{{{builtIn.Name}}}}}'.");
            }
        }
    }
}
