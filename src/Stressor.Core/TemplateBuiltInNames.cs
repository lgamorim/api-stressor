namespace Stressor.Core;

/// <summary>Built-in template placeholders resolved per request.</summary>
public static class TemplateBuiltInNames
{
    /// <summary>Generates a new random UUID for each request.</summary>
    public const string Uuid = "uuid";

    /// <summary>One-based request index across the phase.</summary>
    public const string SessionIndex = "sessionIndex";

    /// <summary>Cycle number.</summary>
    public const string Cycle = "cycle";

    /// <summary>Request number within the cycle.</summary>
    public const string Request = "request";

    /// <summary>UTC request start time in ISO 8601 with Z suffix.</summary>
    public const string Timestamp = "timestamp";

    internal static readonly HashSet<string> All = new(StringComparer.Ordinal)
    {
        Uuid,
        SessionIndex,
        Cycle,
        Request,
        Timestamp
    };
}
