namespace Stressor.Core;

/// <summary>Per-request values for built-in template placeholders.</summary>
/// <param name="SessionIndex">One-based request index across the phase.</param>
/// <param name="Cycle">Cycle number.</param>
/// <param name="Request">Request number within the cycle.</param>
/// <param name="Timestamp">UTC start time for the request.</param>
/// <param name="Uuid">Random identifier shared across all template surfaces for this request.</param>
public sealed record RequestTemplateContext(
    int SessionIndex,
    int Cycle,
    int Request,
    DateTimeOffset Timestamp,
    Guid Uuid);
