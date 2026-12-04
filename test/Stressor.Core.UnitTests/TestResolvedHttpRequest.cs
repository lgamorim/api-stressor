namespace Stressor.Core.UnitTests;

using Stressor.Core;

internal static class TestResolvedHttpRequest
{
    public static ResolvedHttpRequest FromBody(
        string body,
        Uri? url = null,
        string? auth = null,
        IReadOnlyDictionary<string, string>? headers = null) =>
        new(url ?? new Uri("http://test/"), auth, headers ?? new Dictionary<string, string>(), body);
}
