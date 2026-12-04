namespace Stressor.Core;

/// <summary>Compiled templates for one stress-test session.</summary>
public sealed class StressTestTemplatePlan
{
    /// <summary>Creates a plan with compiled templates for each send surface.</summary>
    public StressTestTemplatePlan(
        EnvCompiledTemplate url,
        EnvCompiledTemplate? auth,
        IReadOnlyList<KeyValuePair<string, EnvCompiledTemplate>> headers,
        IReadOnlyList<EnvCompiledTemplate> payloads,
        TemplateReferenceSummary references)
    {
        Url = url;
        Auth = auth;
        Headers = headers;
        Payloads = payloads;
        References = references;
    }

    /// <summary>URL template after environment substitution.</summary>
    public EnvCompiledTemplate Url { get; }

    /// <summary>Authorization header template, when configured.</summary>
    public EnvCompiledTemplate? Auth { get; }

    /// <summary>Header templates in configuration order.</summary>
    public IReadOnlyList<KeyValuePair<string, EnvCompiledTemplate>> Headers { get; }

    /// <summary>Body templates for each payload variant.</summary>
    public IReadOnlyList<EnvCompiledTemplate> Payloads { get; }

    /// <summary>Placeholder names used across the session.</summary>
    public TemplateReferenceSummary References { get; }
}
