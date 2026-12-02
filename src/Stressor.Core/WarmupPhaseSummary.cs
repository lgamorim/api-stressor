namespace Stressor.Core;

/// <summary>Aggregated results for a completed warm-up phase.</summary>
public sealed record WarmupPhaseSummary(
    int TotalRequests,
    int Succeeded,
    int Failed,
    int Cancelled)
{
    /// <summary>Builds a summary from warm-up request outcomes.</summary>
    public static WarmupPhaseSummary FromOutcomes(IReadOnlyList<RequestOutcome> outcomes) =>
        new(
            outcomes.Count,
            outcomes.Count(o => o.IsSuccess),
            outcomes.Count(o => !o.IsSuccess && !o.IsCancelled),
            outcomes.Count(o => o.IsCancelled));
}
