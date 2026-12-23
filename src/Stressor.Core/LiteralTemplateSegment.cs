namespace Stressor.Core;

/// <summary>Literal text with no placeholders.</summary>
/// <param name="Text">The literal content.</param>
public sealed record LiteralTemplateSegment(string Text) : TemplateSegment;
