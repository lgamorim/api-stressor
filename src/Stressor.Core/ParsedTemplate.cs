namespace Stressor.Core;

/// <summary>A template string split into literal and placeholder segments.</summary>
/// <param name="Segments">Ordered segments that compose the template.</param>
public sealed record ParsedTemplate(IReadOnlyList<TemplateSegment> Segments);
