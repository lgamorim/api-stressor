namespace Stressor.Core;

internal sealed class GentlePacingLoadModeScheduler : ILoadModeScheduler
{
    public async Task<(IReadOnlyList<RequestOutcome> Outcomes, bool WasCancelled)> RunPhaseAsync(
        StressTestPhaseExecutor executor,
        CancellationToken cancellationToken)
    {
        var options = executor.Options;
        var outcomes = new List<RequestOutcome>();
        var wasCancelled = false;
        var phaseStart = executor.UtcNow;
        var sessionRequestIndex = 0;

        var elapsed = TimeSpan.Zero;
        TimeSpan? nextRequestStart = null;

        for (var cycle = 1;
             executor.ShouldStartCycle(cycle, phaseStart) && !cancellationToken.IsCancellationRequested;
             cycle++)
        {
            var cycleWallStart = executor.UtcNow;
            var cycleOutcomes = new List<RequestOutcome>();

            for (var request = 1; request <= options.RequestsPerInterval; request++)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    wasCancelled = true;
                    break;
                }

                if (nextRequestStart is not null)
                {
                    var waitTime = nextRequestStart.Value - elapsed;
                    if (waitTime > TimeSpan.Zero)
                    {
                        if (!await executor.DelayUnlessCancelledAsync(waitTime, cancellationToken).ConfigureAwait(false))
                        {
                            wasCancelled = true;
                            break;
                        }

                        elapsed += waitTime;
                    }
                }

                var payloadIndex = (request - 1) % executor.TemplatePlan.Payloads.Count;
                var requestStart = elapsed;
                sessionRequestIndex++;

                var outcome = await executor.SendAndReportAsync(
                    payloadIndex,
                    cycle,
                    request,
                    sessionRequestIndex,
                    cancellationToken).ConfigureAwait(false);

                elapsed += outcome.Latency;
                nextRequestStart = requestStart + options.Interval;

                cycleOutcomes.Add(outcome);
                outcomes.Add(outcome);
                executor.RecordOutcome(outcome);

                if (outcome.IsCancelled)
                {
                    wasCancelled = true;
                    break;
                }
            }

            var cycleElapsed = executor.UtcNow - cycleWallStart;
            executor.WriteCycleOrProgress(phaseStart, cycle, outcomes, cycleOutcomes, cycleElapsed);

            (elapsed, nextRequestStart, wasCancelled, var continuePhase) = await executor.TryWaitCycleIntervalAsync(
                cycle,
                phaseStart,
                elapsed,
                nextRequestStart,
                wasCancelled,
                cancellationToken).ConfigureAwait(false);
            if (!continuePhase)
            {
                break;
            }

            if (StressTestPhaseExecutor.WasCancellationRequested(ref wasCancelled, cancellationToken))
            {
                break;
            }
        }

        executor.ApplyTokenCancellation(ref wasCancelled, cancellationToken);
        return (outcomes, wasCancelled);
    }
}
