namespace Stressor.Core;

internal sealed record StressTestPhase(
    StressTestPhaseKind Kind,
    bool ReportCyclesAndProgress,
    int? TotalCycles,
    int? SessionTotalRequests)
{
    public static StressTestPhase Warmup() =>
        new(
            StressTestPhaseKind.Warmup,
            ReportCyclesAndProgress: false,
            TotalCycles: null,
            SessionTotalRequests: null);

    public static StressTestPhase Measured(StressTestOptions options) =>
        new(
            StressTestPhaseKind.Measured,
            ReportCyclesAndProgress: true,
            TotalCycles: options.IsDurationLimited ? null : options.Cycles,
            SessionTotalRequests: options.IsDurationLimited
                ? null
                : options.RequestsPerInterval * options.Cycles);

    public bool ShouldStartCycle(
        int cycle,
        DateTimeOffset phaseStart,
        StressTestOptions options,
        TimeProvider timeProvider)
    {
        if (Kind == StressTestPhaseKind.Warmup)
        {
            return timeProvider.GetUtcNow() - phaseStart < options.Warmup;
        }

        return options.IsDurationLimited
            ? timeProvider.GetUtcNow() - phaseStart < options.Duration
            : cycle <= options.Cycles;
    }
}
