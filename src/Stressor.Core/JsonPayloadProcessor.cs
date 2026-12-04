namespace Stressor.Core;

using System.Text.Json;

/// <summary>Substitutes environment placeholders into payload text and parses JSON bodies.</summary>
public static class JsonPayloadProcessor
{
    private const string BuiltInOutsideStringsMessage =
        "Built-in placeholders must appear inside JSON strings.";

    /// <summary>Applies environment substitution and parses payload variants from raw file text.</summary>
    public static JsonPayloadReadResult Process(string rawContent, IEnvironmentVariableReader environment)
    {
        if (string.IsNullOrWhiteSpace(rawContent))
        {
            throw new JsonPayloadValidationException("Payload file is empty or contains only whitespace.");
        }

        var parsed = TemplateParser.Parse(rawContent);
        var environmentVariableNames = TemplateReferenceCollector.Collect(parsed).EnvironmentVariables;
        var substituted = TemplateCompiler.SubstituteEnvironmentInText(
            parsed,
            environment,
            jsonEscapeReplacementValues: true);

        var payloads = ParseSubstitutedJson(substituted);
        return new JsonPayloadReadResult(payloads, environmentVariableNames);
    }

    private static IReadOnlyList<string> ParseSubstitutedJson(string content)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(content);
        }
        catch (JsonException ex)
        {
            if (ContainsBuiltInPlaceholder(content))
            {
                throw new JsonPayloadValidationException(BuiltInOutsideStringsMessage, ex);
            }

            throw new JsonPayloadValidationException("Payload file does not contain valid JSON.", ex);
        }

        using (document)
        {
            if (TryReadEnvelope(document.RootElement, out var payloads))
            {
                return payloads;
            }

            return [content];
        }
    }

    private static bool ContainsBuiltInPlaceholder(string content)
    {
        foreach (var segment in TemplateParser.Parse(content).Segments)
        {
            if (segment is BuiltInTemplateSegment)
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryReadEnvelope(JsonElement root, out IReadOnlyList<string> payloads)
    {
        payloads = [];

        if (root.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        if (root.GetPropertyCount() != 1 || !root.TryGetProperty("payloads", out var payloadsElement))
        {
            return false;
        }

        if (payloadsElement.ValueKind != JsonValueKind.Array)
        {
            throw new JsonPayloadValidationException("The payloads property must be a JSON array.");
        }

        var items = new List<string>();
        foreach (var element in payloadsElement.EnumerateArray())
        {
            items.Add(element.GetRawText());
        }

        if (items.Count == 0)
        {
            throw new JsonPayloadValidationException("Payload array is empty.");
        }

        payloads = items;
        return true;
    }
}
