namespace Stressor.Core;

/// <summary>A built-in value resolved for each request.</summary>
/// <param name="Name">The built-in identifier.</param>
public sealed record BuiltInTemplateSegment(string Name) : TemplateSegment;
