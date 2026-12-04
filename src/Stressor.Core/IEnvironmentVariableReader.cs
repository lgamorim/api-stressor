namespace Stressor.Core;

/// <summary>Reads environment variable values for template substitution.</summary>
public interface IEnvironmentVariableReader
{
    /// <summary>Returns the value for the given variable, or null when unset.</summary>
    string? GetValue(string name);
}
