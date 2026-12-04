namespace Stressor.Core.UnitTests;

using Stressor.Core;

internal sealed class FakeEnvironmentVariableReader : IEnvironmentVariableReader
{
    private readonly IReadOnlyDictionary<string, string> _values;

    public FakeEnvironmentVariableReader(IReadOnlyDictionary<string, string>? values = null)
    {
        _values = values ?? new Dictionary<string, string>();
    }

    public string? GetValue(string name) =>
        _values.TryGetValue(name, out var value) ? value : null;
}
