namespace Stressor.Core;

/// <summary>Writes stress-session progress and results to the console.</summary>
public interface IConsoleSessionReporter
{
    /// <summary>Writes the session header and configuration summary.</summary>
    void WriteSessionStart(StressTestOptions options);

    /// <summary>Writes a single line when the warm-up phase begins.</summary>
    void WriteWarmupStart(StressTestOptions options);

    /// <summary>Writes a single summary line when the warm-up phase ends.</summary>
    void WriteWarmupComplete(WarmupPhaseSummary summary);

    /// <summary>Writes the resolved session plan without sending requests.</summary>
    void WriteDryRunPlan(StressTestOptions options, int payloadCount, TemplateReferenceSummary? templateReferences = null);

    /// <summary>Writes per-cycle success, failure, latency, and throughput summary.</summary>
    void WriteCycleSummary(
        int cycleNumber,
        int? totalCycles,
        IReadOnlyList<RequestOutcome> cycleOutcomes,
        TimeSpan cycleElapsed,
        LoadMode loadMode,
        int batchSize);

    /// <summary>Writes session-wide progress at a cycle boundary.</summary>
    void WriteProgress(SessionProgressSnapshot snapshot);

    /// <summary>Writes the final session summary and optional failure digest.</summary>
    void WriteSessionComplete(SessionReport report);

    /// <summary>Writes per-request detail when verbose mode is enabled.</summary>
    void WriteVerboseRequest(
        int cycleNumber,
        int? totalCycles,
        int requestNumber,
        int requestsPerInterval,
        string? requestPayload,
        int sessionRequestIndex,
        int? sessionTotalRequests,
        int payloadIndex,
        int payloadCount,
        RequestOutcome outcome);
}
