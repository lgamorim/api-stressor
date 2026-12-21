namespace Stressor.Core;

using System.Text.Json;

/// <summary>Reads HTTP headers from a JSON file.</summary>
public sealed class JsonHttpHeadersReader : IHttpHeadersReader
{
    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, string>> ReadAsync(string filePath, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException($"Headers file not found: {filePath}", filePath);
        }

        var content = await File.ReadAllTextAsync(filePath, cancellationToken).ConfigureAwait(false);

        if (string.IsNullOrWhiteSpace(content))
        {
            throw new HttpHeadersValidationException("Headers file is empty or contains only whitespace.");
        }

        try
        {
            return ParseJson(content);
        }
        catch (JsonException ex)
        {
            throw new HttpHeadersValidationException("Headers file does not contain valid JSON.", ex);
        }
    }

    internal static IReadOnlyDictionary<string, string> ParseJson(string content)
    {
        using var document = JsonDocument.Parse(content);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            throw new HttpHeadersValidationException("Headers file does not contain a JSON object with header entries.");
        }

        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var property in document.RootElement.EnumerateObject())
        {
            if (property.Value.ValueKind != JsonValueKind.String)
            {
                throw new HttpHeadersValidationException(
                    $"Header '{property.Name}' must have a string value.");
            }

            var headerValue = property.Value.GetString();
            if (headerValue is null)
            {
                throw new HttpHeadersValidationException(
                    $"Header '{property.Name}' must have a string value.");
            }

            if (!headers.TryAdd(property.Name, headerValue))
            {
                throw new HttpHeadersValidationException(
                    $"Headers file contains duplicate header name '{property.Name}' (case-insensitive).");
            }
        }

        if (headers.Count == 0)
        {
            throw new HttpHeadersValidationException("Headers file does not contain a JSON object with header entries.");
        }

        return headers;
    }
}
