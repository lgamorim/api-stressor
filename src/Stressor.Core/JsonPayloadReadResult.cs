namespace Stressor.Core;

/// <summary>JSON payloads read from disk after environment substitution at parse time.</summary>
public sealed record JsonPayloadReadResult(
    IReadOnlyList<string> Payloads,
    IReadOnlyList<string> EnvironmentVariableNames);
