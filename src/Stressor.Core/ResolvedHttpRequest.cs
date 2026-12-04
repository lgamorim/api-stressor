namespace Stressor.Core;

/// <summary>Per-request HTTP values after template substitution.</summary>
/// <param name="Url">Resolved absolute request URL.</param>
/// <param name="Auth">Resolved authorization header value, if configured.</param>
/// <param name="Headers">Resolved header values.</param>
/// <param name="Body">Resolved request body.</param>
public sealed record ResolvedHttpRequest(
    Uri Url,
    string? Auth,
    IReadOnlyDictionary<string, string> Headers,
    string Body);
