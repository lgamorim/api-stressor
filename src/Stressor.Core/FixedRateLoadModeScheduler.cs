namespace Stressor.Core;

internal sealed class FixedRateLoadModeScheduler : ILoadModeScheduler
{
    public async Task<(IReadOnlyList<RequestOutcome> Outcomes, bool WasCancelled)> RunPhaseAsync(
        StressTestPhaseExecutor executor,
        CancellationToken cancellationToken)
    {
        var options = executor.Options;
        var phase = executor.Phase;
        var outcomes = new List<RequestOutcome>();
        var wasCancelled = false;
        var elapsed = TimeSpan.Zero;
        var phaseStart = executor.UtcNow;
        var tasksByCycle = new List<List<Task<RequestOutcome>>>();
        var cycleWallStarts = new List<DateTimeOffset>();
        var cycleWallEnds = new List<DateTimeOffset>();
        var sessionRequestIndex = 0;

        var k = 0;
        while (!cancellationToken.IsCancellationRequested)
        {
            var cycle = k / options.RequestsPerInterval + 1;
            var requestInCycle = k % options.RequestsPerInterval;

            if (requestInCycle == 0)
            {
                if (phase.Kind == StressTestPhaseKind.Warmup)
                {
                    if (!executor.ShouldStartCycle(cycle, phaseStart))
                    {
                        break;
                    }
                }
                else if (!options.IsDurationLimited && cycle > options.Cycles)
                {
                    break;
                }
                else if (options.IsDurationLimited && !executor.ShouldStartCycle(cycle, phaseStart))
                {
                    break;
                }
            }

            var cycleIndex = k / options.RequestsPerInterval;
            while (tasksByCycle.Count <= cycleIndex)
            {
                tasksByCycle.Add([]);
            }

            var scheduledAt = TimeSpan.FromTicks(
                (long)cycleIndex * (options.RequestsPerInterval * options.Interval.Ticks + options.CycleInterval.Ticks)
                + (long)requestInCycle * options.Interval.Ticks);
            var waitTime = scheduledAt - elapsed;
            if (waitTime > TimeSpan.Zero)
            {
                if (!await executor.DelayUnlessCancelledAsync(waitTime, cancellationToken).ConfigureAwait(false))
                {
                    wasCancelled = true;
                    break;
                }

                elapsed += waitTime;
            }
            else
            {
                elapsed = scheduledAt;
            }

            if (requestInCycle == 0)
            {
                cycleWallStarts.Add(executor.UtcNow);
            }

            var request = requestInCycle + 1;
            var payloadIndex = (request - 1) % executor.TemplatePlan.Payloads.Count;
            sessionRequestIndex++;

            var task = executor.SendAndReportAsync(
                payloadIndex,
                cycle,
                request,
                sessionRequestIndex,
                cancellationToken);

            tasksByCycle[cycleIndex].Add(task);
            if (requestInCycle == options.RequestsPerInterval - 1
                || cancellationToken.IsCancellationRequested)
            {
                cycleWallEnds.Add(executor.UtcNow);
            }

            k++;
        }

        executor.ApplyTokenCancellation(ref wasCancelled, cancellationToken);

        CloseOpenFixedRateCycleWallEnds(cycleWallStarts, cycleWallEnds, executor.TimeProvider);

        for (var cycle = 1; cycle <= tasksByCycle.Count; cycle++)
        {
            var cycleTasks = tasksByCycle[cycle - 1];
            if (cycleTasks.Count == 0)
            {
                continue;
            }

            var cycleOutcomes = await Task.WhenAll(cycleTasks).ConfigureAwait(false);
            outcomes.AddRange(cycleOutcomes);

            if (cycleOutcomes.Any(o => o.IsCancelled))
            {
                wasCancelled = true;
            }

            if (phase.ReportCyclesAndProgress && cycle - 1 < cycleWallStarts.Count)
            {
                var cycleElapsed = GetFixedRateCycleElapsed(cycle - 1, cycleWallStarts, cycleWallEnds);
                executor.WriteCycleOrProgress(
                    phaseStart,
                    cycle,
                    outcomes,
                    cycleOutcomes,
                    cycleElapsed);
            }
        }

        executor.ApplyTokenCancellation(ref wasCancelled, cancellationToken);

        return (outcomes, wasCancelled);
    }

    internal static void CloseOpenFixedRateCycleWallEnds(
        List<DateTimeOffset> cycleWallStarts,
        List<DateTimeOffset> cycleWallEnds,
        TimeProvider timeProvider)
    {
        while (cycleWallEnds.Count < cycleWallStarts.Count)
        {
            cycleWallEnds.Add(timeProvider.GetUtcNow());
        }
    }

    internal static TimeSpan GetFixedRateCycleElapsed(
        int cycleIndex,
        IReadOnlyList<DateTimeOffset> cycleWallStarts,
        IReadOnlyList<DateTimeOffset> cycleWallEnds)
    {
        var cycleWallStart = cycleWallStarts[cycleIndex];
        var cycleWallEnd = cycleIndex < cycleWallEnds.Count
            ? cycleWallEnds[cycleIndex]
            : cycleWallStart;
        return cycleWallEnd - cycleWallStart;
    }
}
