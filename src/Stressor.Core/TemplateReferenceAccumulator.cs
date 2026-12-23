namespace Stressor.Core;

/// <summary>Merges placeholder references across templates in first-occurrence order.</summary>
internal sealed class TemplateReferenceAccumulator
{
    private readonly List<string> _environmentVariables = [];
    private readonly List<string> _builtIns = [];

    public void Add(ParsedTemplate template)
    {
        var collected = TemplateReferenceCollector.Collect(template);
        MergeEnvironmentVariables(collected.EnvironmentVariables);
        MergeBuiltIns(collected.BuiltIns);
    }

    public void AddEnvironmentVariables(IEnumerable<string> names) => MergeEnvironmentVariables(names);

    /// <summary>Merges only built-in names (payload items inherit file-level environment names separately).</summary>
    public void AddBuiltInsOnly(ParsedTemplate template) =>
        MergeBuiltIns(TemplateReferenceCollector.Collect(template).BuiltIns);

    public TemplateReferenceSummary ToSummary() => new(_environmentVariables, _builtIns);

    private void MergeEnvironmentVariables(IEnumerable<string> names)
    {
        foreach (var name in names)
        {
            if (!_environmentVariables.Contains(name, StringComparer.Ordinal))
            {
                _environmentVariables.Add(name);
            }
        }
    }

    private void MergeBuiltIns(IEnumerable<string> names)
    {
        foreach (var name in names)
        {
            if (!_builtIns.Contains(name, StringComparer.Ordinal))
            {
                _builtIns.Add(name);
            }
        }
    }
}
