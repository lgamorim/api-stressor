namespace Stressor.Core;

/// <summary>Validates parsed template references.</summary>
public static class TemplateValidator
{
    /// <summary>Throws when the template references an unknown built-in.</summary>
    public static void ValidateBuiltIns(ParsedTemplate template)
    {
        foreach (var segment in template.Segments)
        {
            if (segment is BuiltInTemplateSegment builtIn)
            {
                TemplateBuiltInNames.ThrowIfUnknown(builtIn.Name);
            }
        }
    }
}
