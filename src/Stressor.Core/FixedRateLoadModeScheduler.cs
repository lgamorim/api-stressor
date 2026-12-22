namespace Stressor.Core;

internal sealed class FixedRateLoadModeScheduler : ILoadModeScheduler
{
    public async Task<(IReadOnlyList<RequestOutcome> Outcomes, bool WasCancelled)> RunPhaseAsync(
        StressTestPhaseExecutor executor,
        CancellationToken cancellationToken)
    {
        var options = executor.Options;
        var phase = executor.Phase;
        var runState = new FixedRatePhaseRunState();
        var phaseStart = executor.UtcNow;
        var phaseStartTimestamp = executor.TimeProvider.GetTimestamp();
        var sessionRequestIndex = 0;
        var cycleStates = new Dictionary<int, FixedRateCycleState>();

        var k = 0;
        while (!cancellationToken.IsCancellationRequested)
        {
            var cycle = k / options.RequestsPerInterval + 1;
            var requestInCycle = k % options.RequestsPerInterval;

            if (requestInCycle == 0
                && phase.Kind != StressTestPhaseKind.Warmup
                && !options.IsDurationLimited
                && cycle > options.Cycles)
            {
                break;
            }

            if (!await WaitUntilScheduledOffsetAsync(
                    executor,
                    phaseStart,
                    phaseStartTimestamp,
                    scheduledOffset: GetScheduledOffsetTicks(k, options),
                    cycleStates,
                    runState,
                    cancellationToken).ConfigureAwait(false))
            {
                break;
            }

            if (requestInCycle == 0)
            {
                if (phase.Kind == StressTestPhaseKind.Warmup)
                {
                    if (!executor.ShouldStartCycle(cycle, phaseStart))
                    {
                        break;
                    }
                }
                else if (options.IsDurationLimited && !executor.ShouldStartCycle(cycle, phaseStart))
                {
                    break;
                }
            }

            if (!cycleStates.TryGetValue(cycle, out var cycleState))
            {
                cycleState = new FixedRateCycleState();
                cycleStates[cycle] = cycleState;
            }

            if (requestInCycle == 0)
            {
                cycleState.CycleWallStart = executor.UtcNow;
            }

            var request = requestInCycle + 1;
            var payloadIndex = (request - 1) % executor.TemplatePlan.Payloads.Count;
            sessionRequestIndex++;

            var requestStart = executor.UtcNow;
            cycleState.RequestStartTimes.Add(requestStart);

            var task = executor.SendAndReportAsync(
                payloadIndex,
                cycle,
                request,
                sessionRequestIndex,
                cancellationToken);

            cycleState.Tasks.Add(task);

            if (requestInCycle == options.RequestsPerInterval - 1)
            {
                cycleState.DispatchComplete = true;
            }

            await FinalizeReadyCyclesAsync(
                executor,
                phaseStart,
                cycleStates,
                runState).ConfigureAwait(false);

            k++;
        }

        ApplyTokenCancellation(executor, runState, cancellationToken);

        foreach (var cycleState in cycleStates.Values)
        {
            cycleState.DispatchComplete = true;
        }

        await FlushAllCyclesAsync(
            executor,
            phaseStart,
            cycleStates,
            runState).ConfigureAwait(false);

        ApplyTokenCancellation(executor, runState, cancellationToken);

        return (runState.Outcomes, runState.WasCancelled);
    }

    private static async Task<bool> WaitUntilScheduledOffsetAsync(
        StressTestPhaseExecutor executor,
        DateTimeOffset phaseStart,
        long phaseStartTimestamp,
        long scheduledOffset,
        Dictionary<int, FixedRateCycleState> cycleStates,
        FixedRatePhaseRunState runState,
        CancellationToken cancellationToken)
    {
        while (true)
        {
            await FinalizeReadyCyclesAsync(
                executor,
                phaseStart,
                cycleStates,
                runState).ConfigureAwait(false);

            var elapsedSincePhaseStart = GetElapsedSincePhaseStart(
                executor,
                phaseStart,
                phaseStartTimestamp);
            var waitTime = TimeSpan.FromTicks(scheduledOffset) - elapsedSincePhaseStart;
            if (waitTime <= TimeSpan.Zero)
            {
                return true;
            }

            if (cancellationToken.IsCancellationRequested)
            {
                runState.WasCancelled = true;
                return false;
            }

            using var pacingCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var delayTask = executor.DelayUnlessCancelledAsync(waitTime, pacingCancellation.Token);
            var pendingCycle = GetPendingFinalizationCycle(cycleStates, runState.NextCycleToFinalize);
            if (pendingCycle is null)
            {
                if (!await delayTask.ConfigureAwait(false))
                {
                    runState.WasCancelled = true;
                    return false;
                }

                return true;
            }

            var cycleCompletionTask = Task.WhenAll(pendingCycle.Tasks);
            var completed = await Task.WhenAny(delayTask, cycleCompletionTask).ConfigureAwait(false);
            if (completed == cycleCompletionTask)
            {
                await pacingCancellation.CancelAsync().ConfigureAwait(false);
                _ = await delayTask.ConfigureAwait(false);
                continue;
            }

            if (!await delayTask.ConfigureAwait(false))
            {
                runState.WasCancelled = true;
                return false;
            }

            return true;
        }
    }

    private static FixedRateCycleState? GetPendingFinalizationCycle(
        Dictionary<int, FixedRateCycleState> cycleStates,
        int nextCycleToFinalize)
    {
        if (!cycleStates.TryGetValue(nextCycleToFinalize, out var cycleState)
            || !cycleState.DispatchComplete
            || cycleState.Tasks.Count == 0
            || cycleState.Tasks.TrueForAll(task => task.IsCompleted))
        {
            return null;
        }

        return cycleState;
    }

    private static TimeSpan GetElapsedSincePhaseStart(
        StressTestPhaseExecutor executor,
        DateTimeOffset phaseStart,
        long phaseStartTimestamp) =>
        executor.TimeProvider.GetElapsedTime(
            phaseStartTimestamp,
            executor.TimeProvider.GetTimestamp());

    private static void ApplyTokenCancellation(
        StressTestPhaseExecutor executor,
        FixedRatePhaseRunState runState,
        CancellationToken cancellationToken)
    {
        var wasCancelled = runState.WasCancelled;
        executor.ApplyTokenCancellation(ref wasCancelled, cancellationToken);
        runState.WasCancelled = wasCancelled;
    }

    private static long GetScheduledOffsetTicks(int requestIndex, StressTestOptions options)
    {
        var cycleIndex = requestIndex / options.RequestsPerInterval;
        var requestInCycle = requestIndex % options.RequestsPerInterval;
        return (long)cycleIndex * (options.RequestsPerInterval * options.Interval.Ticks + options.CycleInterval.Ticks)
            + (long)requestInCycle * options.Interval.Ticks;
    }

    private static async Task FlushAllCyclesAsync(
        StressTestPhaseExecutor executor,
        DateTimeOffset phaseStart,
        Dictionary<int, FixedRateCycleState> cycleStates,
        FixedRatePhaseRunState runState)
    {
        if (cycleStates.Count == 0)
        {
            return;
        }

        var maxCycle = cycleStates.Keys.Max();
        for (var cycle = 1; cycle <= maxCycle; cycle++)
        {
            if (!cycleStates.TryGetValue(cycle, out var cycleState) || cycleState.Tasks.Count == 0)
            {
                continue;
            }

            var cycleOutcomes = await Task.WhenAll(cycleState.Tasks).ConfigureAwait(false);
            runState.Outcomes.AddRange(cycleOutcomes);
            executor.RecordOutcomes(cycleOutcomes);

            if (cycleOutcomes.Any(o => o.IsCancelled))
            {
                runState.WasCancelled = true;
            }

            if (executor.Phase.ReportCyclesAndProgress)
            {
                var cycleElapsed = GetFixedRateCycleElapsed(
                    cycleState.CycleWallStart,
                    cycleState.RequestStartTimes,
                    cycleOutcomes);
                executor.WriteCycleOrProgress(
                    phaseStart,
                    cycle,
                    runState.Outcomes,
                    cycleOutcomes,
                    cycleElapsed);
            }

            cycleState.Tasks.Clear();
            cycleStates.Remove(cycle);
        }

        runState.NextCycleToFinalize = maxCycle + 1;
    }

    private static async Task FinalizeReadyCyclesAsync(
        StressTestPhaseExecutor executor,
        DateTimeOffset phaseStart,
        Dictionary<int, FixedRateCycleState> cycleStates,
        FixedRatePhaseRunState runState)
    {
        while (cycleStates.TryGetValue(runState.NextCycleToFinalize, out var cycleState)
               && cycleState.DispatchComplete
               && cycleState.Tasks.Count > 0
               && cycleState.Tasks.TrueForAll(task => task.IsCompleted))
        {
            var cycleOutcomes = await Task.WhenAll(cycleState.Tasks).ConfigureAwait(false);
            runState.Outcomes.AddRange(cycleOutcomes);
            executor.RecordOutcomes(cycleOutcomes);

            if (cycleOutcomes.Any(o => o.IsCancelled))
            {
                runState.WasCancelled = true;
            }

            if (executor.Phase.ReportCyclesAndProgress)
            {
                var cycleElapsed = GetFixedRateCycleElapsed(
                    cycleState.CycleWallStart,
                    cycleState.RequestStartTimes,
                    cycleOutcomes);
                executor.WriteCycleOrProgress(
                    phaseStart,
                    runState.NextCycleToFinalize,
                    runState.Outcomes,
                    cycleOutcomes,
                    cycleElapsed);
            }

            cycleState.Tasks.Clear();
            cycleStates.Remove(runState.NextCycleToFinalize);
            runState.NextCycleToFinalize++;
        }
    }

    internal static TimeSpan GetFixedRateCycleElapsed(
        DateTimeOffset cycleWallStart,
        IReadOnlyList<DateTimeOffset> requestStartTimes,
        IReadOnlyList<RequestOutcome> cycleOutcomes)
    {
        if (cycleOutcomes.Count == 0)
        {
            return TimeSpan.Zero;
        }

        var cycleEnd = cycleWallStart;
        for (var i = 0; i < cycleOutcomes.Count; i++)
        {
            var requestStart = i < requestStartTimes.Count ? requestStartTimes[i] : cycleWallStart;
            var requestComplete = requestStart + cycleOutcomes[i].Latency;
            if (requestComplete > cycleEnd)
            {
                cycleEnd = requestComplete;
            }
        }

        return cycleEnd - cycleWallStart;
    }

    private sealed class FixedRateCycleState
    {
        public DateTimeOffset CycleWallStart { get; set; }

        public List<Task<RequestOutcome>> Tasks { get; } = [];

        public List<DateTimeOffset> RequestStartTimes { get; } = [];

        public bool DispatchComplete { get; set; }
    }

    private sealed class FixedRatePhaseRunState
    {
        public List<RequestOutcome> Outcomes { get; } = [];

        public bool WasCancelled { get; set; }

        public int NextCycleToFinalize { get; set; } = 1;
    }
}
