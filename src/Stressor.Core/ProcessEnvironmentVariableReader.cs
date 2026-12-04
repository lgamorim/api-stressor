namespace Stressor.Core;

/// <summary>Reads environment variables from the current process.</summary>
public sealed class ProcessEnvironmentVariableReader : IEnvironmentVariableReader
{
    /// <inheritdoc />
    public string? GetValue(string name) => Environment.GetEnvironmentVariable(name);
}
