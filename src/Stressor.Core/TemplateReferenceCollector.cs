namespace Stressor.Core;

/// <summary>Named placeholders referenced by a template.</summary>
/// <param name="EnvironmentVariables">Environment variable names in first-occurrence order.</param>
/// <param name="BuiltIns">Built-in names in first-occurrence order.</param>
public sealed record TemplateReferenceSummary(
    IReadOnlyList<string> EnvironmentVariables,
    IReadOnlyList<string> BuiltIns);

/// <summary>Collects placeholder names from parsed templates.</summary>
public static class TemplateReferenceCollector
{
    /// <summary>Returns environment and built-in names referenced by the template.</summary>
    public static TemplateReferenceSummary Collect(ParsedTemplate template)
    {
        var environment = new List<string>();
        var builtIns = new List<string>();

        foreach (var segment in template.Segments)
        {
            switch (segment)
            {
                case EnvironmentTemplateSegment env when !environment.Contains(env.Name, StringComparer.Ordinal):
                    environment.Add(env.Name);
                    break;
                case BuiltInTemplateSegment builtIn when !builtIns.Contains(builtIn.Name, StringComparer.Ordinal):
                    builtIns.Add(builtIn.Name);
                    break;
            }
        }

        return new TemplateReferenceSummary(environment, builtIns);
    }
}
