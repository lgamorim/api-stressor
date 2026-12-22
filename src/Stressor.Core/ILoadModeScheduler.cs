namespace Stressor.Core;

internal interface ILoadModeScheduler
{
    Task<(IReadOnlyList<RequestOutcome> Outcomes, bool WasCancelled)> RunPhaseAsync(
        StressTestPhaseExecutor executor,
        CancellationToken cancellationToken);
}
