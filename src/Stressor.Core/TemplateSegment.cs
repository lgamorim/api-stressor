namespace Stressor.Core;

/// <summary>A single part of a parsed template string.</summary>
public abstract record TemplateSegment;

/// <summary>Literal text with no placeholders.</summary>
/// <param name="Text">The literal content.</param>
public sealed record LiteralTemplateSegment(string Text) : TemplateSegment;

/// <summary>A reference to an environment variable resolved at startup.</summary>
/// <param name="Name">The environment variable name.</param>
public sealed record EnvironmentTemplateSegment(string Name) : TemplateSegment;

/// <summary>A built-in value resolved for each request.</summary>
/// <param name="Name">The built-in identifier.</param>
public sealed record BuiltInTemplateSegment(string Name) : TemplateSegment;
