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
        IReadOnlyList<string> payloadEnvironmentVariables,
        IEnvironmentVariableReader environment)
    {
        var urlParsed = TemplateParser.Parse(options.Url);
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
            HttpCustomHeaders.ValidateHeaderName(name);
            var headerParsed = TemplateParser.Parse(value);
            TemplateValidator.ValidateBuiltIns(headerParsed);
            var compiled = TemplateCompiler.CompileEnvironment(headerParsed, environment, jsonEscapeReplacementValues: false);
            var rendered = _validationRenderer.Render(compiled, ValidationContext, jsonEscapeBuiltInValues: false);
            HttpCustomHeaders.ValidateForMethod(options.Method, name, rendered);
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
            rawPayloads,
            payloadEnvironmentVariables);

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
        IReadOnlyList<string> payloads,
        IReadOnlyList<string> payloadEnvironmentVariables)
    {
        var env = new List<string>();
        var builtIns = new List<string>();

        void MergeEnv(IEnumerable<string> names)
        {
            foreach (var name in names)
            {
                if (!env.Contains(name, StringComparer.Ordinal))
                {
                    env.Add(name);
                }
            }
        }

        void MergeBuiltIns(ParsedTemplate parsed)
        {
            foreach (var name in TemplateReferenceCollector.Collect(parsed).BuiltIns)
            {
                if (!builtIns.Contains(name, StringComparer.Ordinal))
                {
                    builtIns.Add(name);
                }
            }
        }

        MergeEnv(TemplateReferenceCollector.Collect(url).EnvironmentVariables);
        MergeBuiltIns(url);
        if (!string.IsNullOrWhiteSpace(auth))
        {
            var authParsed = TemplateParser.Parse(auth);
            MergeEnv(TemplateReferenceCollector.Collect(authParsed).EnvironmentVariables);
            MergeBuiltIns(authParsed);
        }

        foreach (var value in headers.Values)
        {
            var headerParsed = TemplateParser.Parse(value);
            MergeEnv(TemplateReferenceCollector.Collect(headerParsed).EnvironmentVariables);
            MergeBuiltIns(headerParsed);
        }

        MergeEnv(payloadEnvironmentVariables);

        foreach (var payload in payloads)
        {
            MergeBuiltIns(TemplateParser.Parse(payload));
        }

        return new TemplateReferenceSummary(env, builtIns);
    }
}
