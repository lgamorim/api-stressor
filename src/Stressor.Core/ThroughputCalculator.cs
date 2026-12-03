namespace Stressor.Core;

/// <summary>Computes session and cycle throughput rates.</summary>
public static class ThroughputCalculator
{
    /// <summary>Counts outcomes that finished, including failures but not cancellations.</summary>
    public static int CountCompletedRequests(IEnumerable<RequestOutcome> outcomes) =>
        outcomes.Count(o => !o.IsCancelled);

    /// <summary>Returns completed requests per second, or <see langword="null"/> when elapsed time is zero.</summary>
    public static double? ComputeRequestsPerSecond(int completedRequests, TimeSpan elapsed) =>
        ComputeRate(completedRequests, elapsed);

    /// <summary>Returns completed waves per second, or <see langword="null"/> when elapsed time is zero.</summary>
    public static double? ComputeWavesPerSecond(int completedWaves, TimeSpan elapsed) =>
        ComputeRate(completedWaves, elapsed);

    /// <summary>Counts completed wave starts within one batch-paced cycle from its completed request count.</summary>
    public static int CountCompletedWavesInCycle(int completedRequests, int batchSize)
    {
        if (completedRequests <= 0 || batchSize <= 0)
        {
            return 0;
        }

        return (completedRequests + batchSize - 1) / batchSize;
    }

    /// <summary>Sums per-cycle wave counts for completed requests in a batch-mode session.</summary>
    public static int CountSessionCompletedWaves(IEnumerable<RequestOutcome> outcomes, int batchSize)
    {
        return outcomes
            .Where(o => !o.IsCancelled)
            .GroupBy(o => o.CycleNumber)
            .Sum(group => CountCompletedWavesInCycle(group.Count(), batchSize));
    }

    private static double? ComputeRate(int completedCount, TimeSpan elapsed)
    {
        if (elapsed <= TimeSpan.Zero)
        {
            return null;
        }

        return completedCount / elapsed.TotalSeconds;
    }
}
