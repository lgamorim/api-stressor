namespace Stressor.Core;

/// <summary>Template with environment placeholders resolved to literals.</summary>
/// <param name="Segments">Literal and built-in segments remaining for per-request rendering.</param>
public sealed record EnvCompiledTemplate(IReadOnlyList<TemplateSegment> Segments);
