namespace Stressor.Core;

/// <summary>Named placeholders referenced by a template.</summary>
/// <param name="EnvironmentVariables">Environment variable names in first-occurrence order.</param>
/// <param name="BuiltIns">Built-in names in first-occurrence order.</param>
public sealed record TemplateReferenceSummary(
    IReadOnlyList<string> EnvironmentVariables,
    IReadOnlyList<string> BuiltIns);
