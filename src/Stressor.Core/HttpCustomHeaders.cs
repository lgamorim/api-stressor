namespace Stressor.Core;

using System.Net.Http.Headers;
using System.Text;

/// <summary>Validates and applies user-configured HTTP headers on outgoing requests.</summary>
public static class HttpCustomHeaders
{
    private static readonly HashSet<string> ContentClassHeaderNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Allow",
        "Content-Disposition",
        "Content-Encoding",
        "Content-Language",
        "Content-Location",
        "Content-MD5",
        "Content-Range",
        "Content-Type",
        "Expires",
        "Last-Modified"
    };

    /// <summary>Validates that a header name is a non-empty HTTP token.</summary>
    public static void ValidateHeaderName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new TemplateValidationException("Header name cannot be empty or whitespace.");
        }

        if (!IsHttpToken(name))
        {
            throw new TemplateValidationException($"Header name '{name}' is not a valid HTTP token.");
        }
    }

    /// <summary>Validates a header name and rendered value for the given HTTP method.</summary>
    public static void ValidateForMethod(HttpMethod method, string name, string value)
    {
        ValidateHeaderName(name);

        if (IsContentLength(name))
        {
            throw new TemplateValidationException("Content-Length cannot be set as a custom header.");
        }

        using var probe = CreateProbeRequest(method);
        ApplyToProbe(probe, name, value, throwOnFailure: true);
    }

    /// <summary>Applies headers to a request; content must already exist for body-bearing methods.</summary>
    public static void Apply(HttpRequestMessage request, IReadOnlyDictionary<string, string> headers)
    {
        foreach (var (name, value) in headers)
        {
            ApplyToProbe(request, name, value, throwOnFailure: true);
        }
    }

    private static HttpRequestMessage CreateProbeRequest(HttpMethod method)
    {
        var probe = new HttpRequestMessage(method, "https://example.com/");
        if (HttpStressTestClient.HttpMethodSupportsBody(method))
        {
            probe.Content = new StringContent(string.Empty, Encoding.UTF8, "application/json");
        }

        return probe;
    }

    private static void ApplyToProbe(HttpRequestMessage request, string name, string value, bool throwOnFailure)
    {
        if (IsContentLength(name))
        {
            throw new TemplateValidationException("Content-Length cannot be set as a custom header.");
        }

        if (IsContentClassHeader(name))
        {
            if (request.Content is null)
            {
                throw new TemplateValidationException(
                    $"Header '{name}' cannot be used with HTTP method {request.Method.Method}.");
            }

            ApplyContentHeader(request.Content.Headers, name, value, throwOnFailure);
            return;
        }

        if (!request.Headers.TryAddWithoutValidation(name, value))
        {
            if (throwOnFailure)
            {
                throw new TemplateValidationException($"Header '{name}' could not be applied.");
            }
        }
    }

    private static void ApplyContentHeader(
        HttpContentHeaders headers,
        string name,
        string value,
        bool throwOnFailure)
    {
        if (string.Equals(name, "Content-Type", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                headers.ContentType = MediaTypeHeaderValue.Parse(value);
            }
            catch (FormatException ex)
            {
                throw new TemplateValidationException(
                    $"Content-Type header value is not a valid media type after template substitution.",
                    ex);
            }

            return;
        }

        if (!headers.TryAddWithoutValidation(name, value))
        {
            if (throwOnFailure)
            {
                throw new TemplateValidationException($"Header '{name}' could not be applied.");
            }
        }
    }

    private static bool IsContentClassHeader(string name) => ContentClassHeaderNames.Contains(name);

    private static bool IsContentLength(string name) =>
        string.Equals(name, "Content-Length", StringComparison.OrdinalIgnoreCase);

    private static bool IsHttpToken(string value)
    {
        foreach (var ch in value)
        {
            if (!IsTokenChar(ch))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsTokenChar(char ch) =>
        ch switch
        {
            >= '\x21' and <= '\x7E' => ch is not '(' and not ')' and not '<' and not '>' and not '@'
                and not ',' and not ';' and not ':' and not '\\' and not '"' and not '/' and not '['
                and not ']' and not '?' and not '=' and not '{' and not '}',
            _ => false
        };
}
