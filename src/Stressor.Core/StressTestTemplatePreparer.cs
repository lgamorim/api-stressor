namespace Stressor.Core;

using System.Text.Json;

/// <summary>Prepares and validates templates for a stress-test session.</summary>
public sealed class StressTestTemplatePreparer
{
    private static readonly Guid ValidationUuid = Guid.Parse("00000000-0000-4000-8000-000000000000");

    private static readonly RequestTemplateContext ValidationContext =
        new(1, 1, 1, DateTimeOffset.Parse("2000-01-01T00:00:00Z"), ValidationUuid);

    private static readonly RequestTemplateRenderer ValidationRenderer = new();

    /// <summary>Parses, compiles, and validates templates from options and payloads.</summary>
    public StressTestTemplatePlan Prepare(
        StressTestOptions options,
        IReadOnlyList<string> rawPayloads,
        IReadOnlyList<string> payloadEnvironmentVariables,
        IEnvironmentVariableReader environment)
    {
        var references = new TemplateReferenceAccumulator();

        var urlParsed = TemplateParser.Parse(options.Url);
        TemplateValidator.ValidateBuiltIns(urlParsed);
        references.Add(urlParsed);
        var urlCompiled = TemplateCompiler.CompileEnvironment(urlParsed, environment, jsonEscapeReplacementValues: false);
        ValidateUrl(urlCompiled);

        ParsedTemplate? authCompiled = null;
        if (!string.IsNullOrWhiteSpace(options.Auth))
        {
            var authParsed = TemplateParser.Parse(options.Auth);
            TemplateValidator.ValidateBuiltIns(authParsed);
            references.Add(authParsed);
            authCompiled = TemplateCompiler.CompileEnvironment(authParsed, environment, jsonEscapeReplacementValues: false);
        }

        var headerCompiled = new List<KeyValuePair<string, ParsedTemplate>>();
        foreach (var (name, value) in options.Headers)
        {
            HttpCustomHeaders.ValidateHeaderName(name);
            var headerParsed = TemplateParser.Parse(value);
            TemplateValidator.ValidateBuiltIns(headerParsed);
            references.Add(headerParsed);
            var compiled = TemplateCompiler.CompileEnvironment(headerParsed, environment, jsonEscapeReplacementValues: false);
            var rendered = RenderForValidation(compiled, jsonEscapeBuiltInValues: false);
            HttpCustomHeaders.ValidateForMethod(options.Method, name, rendered);
            headerCompiled.Add(KeyValuePair.Create(name, compiled));
        }

        references.AddEnvironmentVariables(payloadEnvironmentVariables);

        var payloadCompiled = new List<ParsedTemplate>();
        foreach (var raw in rawPayloads)
        {
            var payloadParsed = TemplateParser.Parse(raw);
            TemplateValidator.ValidateBuiltIns(payloadParsed);
            references.AddBuiltInsOnly(payloadParsed);
            var compiled = TemplateCompiler.CompileEnvironment(payloadParsed, environment, jsonEscapeReplacementValues: true);
            ValidateJsonBody(compiled);
            payloadCompiled.Add(compiled);
        }

        return new StressTestTemplatePlan(
            urlCompiled,
            authCompiled,
            headerCompiled,
            payloadCompiled,
            references.ToSummary());
    }

    private static string RenderForValidation(ParsedTemplate compiled, bool jsonEscapeBuiltInValues) =>
        compiled.FixedValue ?? ValidationRenderer.Render(compiled, ValidationContext, jsonEscapeBuiltInValues);

    private static void ValidateJsonBody(ParsedTemplate compiled)
    {
        var rendered = RenderForValidation(compiled, jsonEscapeBuiltInValues: true);
        try
        {
            JsonDocument.Parse(rendered);
        }
        catch (JsonException ex)
        {
            throw new TemplateValidationException("Payload is not valid JSON after template substitution.", ex);
        }
    }

    private static void ValidateUrl(ParsedTemplate compiled)
    {
        var rendered = RenderForValidation(compiled, jsonEscapeBuiltInValues: false);
        if (!Uri.TryCreate(rendered, UriKind.Absolute, out var uri)
            || uri.Scheme is not "http" and not "https")
        {
            throw new TemplateValidationException("URL must be absolute http or https after template substitution.");
        }
    }
}
