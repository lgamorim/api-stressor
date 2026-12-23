namespace Stressor.Core;

/// <summary>Compiled templates for one stress-test session.</summary>
public sealed record StressTestTemplatePlan(
    ParsedTemplate Url,
    ParsedTemplate? Auth,
    IReadOnlyList<KeyValuePair<string, ParsedTemplate>> Headers,
    IReadOnlyList<ParsedTemplate> Payloads,
    TemplateReferenceSummary References);
