namespace Stressor.Core;

using System.Text.Json;

/// <summary>Prepares and validates templates for a stress-test session.</summary>
public sealed class StressTestTemplatePreparer
{
    private static readonly RequestTemplateContext ValidationContext =
        new(1, 1, 1, DateTimeOffset.Parse("2000-01-01T00:00:00Z"));

    private static readonly Guid ValidationUuid = Guid.Parse("00000000-0000-4000-8000-000000000000");

    private readonly RequestTemplateRenderer _validationRenderer;

    /// <summary>Creates a preparer using the standard validation UUID.</summary>
    public StressTestTemplatePreparer()
        : this(new RequestTemplateRenderer(new FixedUuidGenerator(ValidationUuid)))
    {
    }

    /// <summary>Creates a preparer that validates templates using the given renderer.</summary>
    public StressTestTemplatePreparer(RequestTemplateRenderer validationRenderer)
    {
        _validationRenderer = validationRenderer;
    }

    /// <summary>Parses, compiles, and validates templates from options and payloads.</summary>
    public StressTestTemplatePlan Prepare(
        StressTestOptions options,
        IReadOnlyList<string> rawPayloads,
        IEnvironmentVariableReader environment)
    {
        var urlParsed = TemplateParser.Parse(options.Url.OriginalString);
        TemplateValidator.ValidateBuiltIns(urlParsed);
        var urlCompiled = TemplateCompiler.CompileEnvironment(urlParsed, environment, jsonEscapeReplacementValues: false);
        ValidateUrl(urlCompiled);

        EnvCompiledTemplate? authCompiled = null;
        if (!string.IsNullOrWhiteSpace(options.Auth))
        {
            var authParsed = TemplateParser.Parse(options.Auth);
            TemplateValidator.ValidateBuiltIns(authParsed);
            authCompiled = TemplateCompiler.CompileEnvironment(authParsed, environment, jsonEscapeReplacementValues: false);
        }

        var headerCompiled = new List<KeyValuePair<string, EnvCompiledTemplate>>();
        foreach (var (name, value) in options.Headers)
        {
            var headerParsed = TemplateParser.Parse(value);
            TemplateValidator.ValidateBuiltIns(headerParsed);
            var compiled = TemplateCompiler.CompileEnvironment(headerParsed, environment, jsonEscapeReplacementValues: false);
            headerCompiled.Add(KeyValuePair.Create(name, compiled));
        }

        var payloadCompiled = new List<EnvCompiledTemplate>();
        foreach (var raw in rawPayloads)
        {
            var payloadParsed = TemplateParser.Parse(raw);
            TemplateValidator.ValidateBuiltIns(payloadParsed);
            var compiled = TemplateCompiler.CompileEnvironment(payloadParsed, environment, jsonEscapeReplacementValues: true);
            ValidateJsonBody(compiled);
            payloadCompiled.Add(compiled);
        }

        var references = MergeReferences(
            urlParsed,
            options.Auth,
            options.Headers,
            rawPayloads);

        return new StressTestTemplatePlan(urlCompiled, authCompiled, headerCompiled, payloadCompiled, references);
    }

    private void ValidateJsonBody(EnvCompiledTemplate compiled)
    {
        var rendered = _validationRenderer.Render(compiled, ValidationContext, jsonEscapeBuiltInValues: true);
        try
        {
            JsonDocument.Parse(rendered);
        }
        catch (JsonException ex)
        {
            throw new TemplateValidationException("Payload is not valid JSON after template substitution.", ex);
        }
    }

    private void ValidateUrl(EnvCompiledTemplate compiled)
    {
        var rendered = _validationRenderer.Render(compiled, ValidationContext, jsonEscapeBuiltInValues: false);
        if (!Uri.TryCreate(rendered, UriKind.Absolute, out var uri)
            || uri.Scheme is not "http" and not "https")
        {
            throw new TemplateValidationException("URL must be absolute http or https after template substitution.");
        }
    }

    private static TemplateReferenceSummary MergeReferences(
        ParsedTemplate url,
        string? auth,
        IReadOnlyDictionary<string, string> headers,
        IReadOnlyList<string> payloads)
    {
        var env = new List<string>();
        var builtIns = new List<string>();

        void Merge(ParsedTemplate parsed)
        {
            var summary = TemplateReferenceCollector.Collect(parsed);
            foreach (var name in summary.EnvironmentVariables)
            {
                if (!env.Contains(name, StringComparer.Ordinal))
                {
                    env.Add(name);
                }
            }

            foreach (var name in summary.BuiltIns)
            {
                if (!builtIns.Contains(name, StringComparer.Ordinal))
                {
                    builtIns.Add(name);
                }
            }
        }

        Merge(url);
        if (!string.IsNullOrWhiteSpace(auth))
        {
            Merge(TemplateParser.Parse(auth));
        }

        foreach (var value in headers.Values)
        {
            Merge(TemplateParser.Parse(value));
        }

        foreach (var payload in payloads)
        {
            Merge(TemplateParser.Parse(payload));
        }

        return new TemplateReferenceSummary(env, builtIns);
    }
}
