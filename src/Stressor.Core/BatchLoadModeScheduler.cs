namespace Stressor.Core;

internal sealed class BatchLoadModeScheduler : ILoadModeScheduler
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
        TimeSpan? nextWaveStart = null;

        for (var cycle = 1;
             executor.ShouldStartCycle(cycle, phaseStart) && !cancellationToken.IsCancellationRequested;
             cycle++)
        {
            var cycleWallStart = executor.UtcNow;
            var cycleOutcomes = new List<RequestOutcome>();

            for (var waveStart = 0; waveStart < options.RequestsPerInterval; waveStart += options.Batch)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    wasCancelled = true;
                    break;
                }

                if (nextWaveStart is not null && options.Interval > TimeSpan.Zero)
                {
                    var waitTime = nextWaveStart.Value - elapsed;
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

                var waveStartTime = elapsed;
                var waveSize = Math.Min(options.Batch, options.RequestsPerInterval - waveStart);
                var tasks = new Task<RequestOutcome>[waveSize];

                for (var i = 0; i < waveSize; i++)
                {
                    var request = waveStart + i + 1;
                    var payloadIndex = (request - 1) % executor.TemplatePlan.Payloads.Count;
                    sessionRequestIndex++;

                    tasks[i] = executor.SendAndReportAsync(
                        payloadIndex,
                        cycle,
                        request,
                        sessionRequestIndex,
                        cancellationToken);
                }

                var waveOutcomes = await Task.WhenAll(tasks).ConfigureAwait(false);

                if (waveOutcomes.Length > 0)
                {
                    var waveDuration = waveOutcomes.Max(o => o.Latency);
                    elapsed += waveDuration;
                }

                nextWaveStart = waveStartTime + options.Interval;

                cycleOutcomes.AddRange(waveOutcomes);
                outcomes.AddRange(waveOutcomes);
                executor.RecordOutcomes(waveOutcomes);

                if (waveOutcomes.Any(o => o.IsCancelled))
                {
                    wasCancelled = true;
                    break;
                }
            }

            var cycleElapsed = executor.UtcNow - cycleWallStart;
            executor.WriteCycleOrProgress(phaseStart, cycle, outcomes, cycleOutcomes, cycleElapsed);

            (elapsed, nextWaveStart, wasCancelled, var continuePhase) = await executor.TryWaitCycleIntervalAsync(
                cycle,
                phaseStart,
                elapsed,
                nextWaveStart,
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
