namespace Stressor.Core;

/// <summary>A reference to an environment variable resolved at startup.</summary>
/// <param name="Name">The environment variable name.</param>
public sealed record EnvironmentTemplateSegment(string Name) : TemplateSegment;
