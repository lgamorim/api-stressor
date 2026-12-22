namespace Stressor.Core;

/// <summary>Executes stress-test sessions using configured load modes and pacing.</summary>
public sealed class StressTestRunner : IStressTestRunner
{
    private readonly IJsonPayloadReader _payloadReader;
    private readonly IHttpStressTestClient _httpClient;
    private readonly IConsoleSessionReporter _reporter;
    private readonly TimeProvider _timeProvider;
    private readonly StressTestTemplatePreparer _templatePreparer;
    private readonly IRequestTemplateRenderer _templateRenderer;
    private readonly IUuidGenerator _uuidGenerator;
    private readonly IEnvironmentVariableReader _environment;

    /// <summary>Creates a runner with the given collaborators.</summary>
    public StressTestRunner(
        IJsonPayloadReader payloadReader,
        IHttpStressTestClient httpClient,
        IConsoleSessionReporter reporter,
        TimeProvider timeProvider,
        StressTestTemplatePreparer templatePreparer,
        IRequestTemplateRenderer templateRenderer,
        IUuidGenerator uuidGenerator,
        IEnvironmentVariableReader environment)
    {
        _payloadReader = payloadReader;
        _httpClient = httpClient;
        _reporter = reporter;
        _timeProvider = timeProvider;
        _templatePreparer = templatePreparer;
        _templateRenderer = templateRenderer;
        _uuidGenerator = uuidGenerator;
        _environment = environment;
    }

    /// <inheritdoc />
    public async Task<SessionReport> RunAsync(StressTestOptions options, CancellationToken cancellationToken = default)
    {
        var validationErrors = StressTestOptionsValidator.Validate(options);
        if (validationErrors.Count > 0)
        {
            throw new ArgumentException(string.Join(" ", validationErrors));
        }

        var payloadRead = await _payloadReader.ReadAsync(options.PayloadFilePath, cancellationToken).ConfigureAwait(false);
        var templatePlan = _templatePreparer.Prepare(
            options,
            payloadRead.Payloads,
            payloadRead.EnvironmentVariableNames,
            _environment);

        if (options.DryRun)
        {
            _reporter.WriteDryRunPlan(options, templatePlan.Payloads.Count, templatePlan.References);
            return new SessionReport(options, [], false);
        }

        WarmupPhaseSummary? warmupSummary = null;
        if (options.HasWarmup)
        {
            _reporter.WriteWarmupStart(options);
            var (warmupOutcomes, warmupCancelled) = await RunLoadModePhaseAsync(
                options,
                templatePlan,
                cancellationToken,
                isWarmup: true).ConfigureAwait(false);
            warmupSummary = WarmupPhaseSummary.FromOutcomes(warmupOutcomes);
            _reporter.WriteWarmupComplete(warmupSummary);
            if (warmupCancelled)
            {
                return new SessionReport(options, [], true, warmupSummary);
            }
        }

        _reporter.WriteSessionStart(options);
        var measuredPhaseStart = _timeProvider.GetUtcNow();
        var (measuredOutcomes, wasCancelled) = await RunLoadModePhaseAsync(
            options,
            templatePlan,
            cancellationToken,
            isWarmup: false).ConfigureAwait(false);
        var measuredElapsed = _timeProvider.GetUtcNow() - measuredPhaseStart;
        var report = new SessionReport(options, measuredOutcomes, wasCancelled, warmupSummary, measuredElapsed);
        _reporter.WriteSessionComplete(report);
        return report;
    }

    private Task<(IReadOnlyList<RequestOutcome> Outcomes, bool WasCancelled)> RunLoadModePhaseAsync(
        StressTestOptions options,
        StressTestTemplatePlan templatePlan,
        CancellationToken cancellationToken,
        bool isWarmup) =>
        options.Load switch
        {
            LoadMode.GentlePacing => RunGentlePacingAsync(options, templatePlan, cancellationToken, isWarmup),
            LoadMode.FixedRate => RunFixedRateAsync(options, templatePlan, cancellationToken, isWarmup),
            LoadMode.Batch => RunBatchAsync(options, templatePlan, cancellationToken, isWarmup),
            _ => throw new ArgumentOutOfRangeException(nameof(options), options.Load, "Unsupported load mode.")
        };

    private async Task<(IReadOnlyList<RequestOutcome> Outcomes, bool WasCancelled)> RunGentlePacingAsync(
        StressTestOptions options,
        StressTestTemplatePlan templatePlan,
        CancellationToken cancellationToken,
        bool isWarmup)
    {
        var outcomes = new List<RequestOutcome>();
        var wasCancelled = false;
        var phaseStart = _timeProvider.GetUtcNow();
        var totalCycles = GetTotalCycles(options, isWarmup);
        var sessionTotalRequests = GetSessionTotalRequests(options, isWarmup);
        var sessionRequestIndex = 0;

        var elapsed = TimeSpan.Zero;
        TimeSpan? nextRequestStart = null;

        for (var cycle = 1; ShouldStartCycle(cycle, phaseStart, options, isWarmup) && !cancellationToken.IsCancellationRequested; cycle++)
        {
            var cycleWallStart = _timeProvider.GetUtcNow();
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
                        if (!await DelayUnlessCancelledAsync(waitTime, cancellationToken).ConfigureAwait(false))
                        {
                            wasCancelled = true;
                            break;
                        }

                        elapsed += waitTime;
                    }
                }

                var payloadIndex = (request - 1) % templatePlan.Payloads.Count;
                var requestStart = elapsed;
                sessionRequestIndex++;

                var outcome = await SendAndReportAsync(
                    options,
                    templatePlan,
                    payloadIndex,
                    cycle,
                    request,
                    sessionRequestIndex,
                    sessionTotalRequests,
                    totalCycles,
                    isWarmup,
                    cancellationToken).ConfigureAwait(false);

                elapsed += outcome.Latency;
                nextRequestStart = requestStart + options.Interval;

                cycleOutcomes.Add(outcome);
                outcomes.Add(outcome);

                if (outcome.IsCancelled)
                {
                    wasCancelled = true;
                    break;
                }
            }

            if (!isWarmup)
            {
                var cycleElapsed = _timeProvider.GetUtcNow() - cycleWallStart;
                WriteCycleOrProgress(
                    options,
                    phaseStart,
                    cycle,
                    outcomes,
                    cycleOutcomes,
                    totalCycles,
                    sessionTotalRequests,
                    cycleElapsed);
            }

            if (!wasCancelled
                && ShouldStartCycle(cycle + 1, phaseStart, options, isWarmup)
                && options.CycleInterval > TimeSpan.Zero)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    wasCancelled = true;
                    break;
                }

                if (!await DelayUnlessCancelledAsync(options.CycleInterval, cancellationToken).ConfigureAwait(false))
                {
                    wasCancelled = true;
                    break;
                }

                elapsed += options.CycleInterval;
                nextRequestStart = null;
            }

            if (wasCancelled || cancellationToken.IsCancellationRequested)
            {
                wasCancelled = true;
                break;
            }
        }

        if (cancellationToken.IsCancellationRequested)
        {
            wasCancelled = true;
        }

        return (outcomes, wasCancelled);
    }

    private async Task<(IReadOnlyList<RequestOutcome> Outcomes, bool WasCancelled)> RunFixedRateAsync(
        StressTestOptions options,
        StressTestTemplatePlan templatePlan,
        CancellationToken cancellationToken,
        bool isWarmup)
    {
        var outcomes = new List<RequestOutcome>();
        var wasCancelled = false;
        var elapsed = TimeSpan.Zero;
        var phaseStart = _timeProvider.GetUtcNow();
        var totalCycles = GetTotalCycles(options, isWarmup);
        var sessionTotalRequests = GetSessionTotalRequests(options, isWarmup);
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
                if (isWarmup)
                {
                    if (!ShouldStartCycle(cycle, phaseStart, options, isWarmup: true))
                    {
                        break;
                    }
                }
                else if (!options.IsDurationLimited && cycle > options.Cycles)
                {
                    break;
                }
                else if (options.IsDurationLimited && !ShouldStartCycle(cycle, phaseStart, options, isWarmup: false))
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
                if (!await DelayUnlessCancelledAsync(waitTime, cancellationToken).ConfigureAwait(false))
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
                cycleWallStarts.Add(_timeProvider.GetUtcNow());
            }

            var request = requestInCycle + 1;
            var payloadIndex = (request - 1) % templatePlan.Payloads.Count;
            sessionRequestIndex++;

            var task = SendAndReportAsync(
                options,
                templatePlan,
                payloadIndex,
                cycle,
                request,
                sessionRequestIndex,
                sessionTotalRequests,
                totalCycles,
                isWarmup,
                cancellationToken);

            tasksByCycle[cycleIndex].Add(task);
            if (requestInCycle == options.RequestsPerInterval - 1
                || cancellationToken.IsCancellationRequested)
            {
                cycleWallEnds.Add(_timeProvider.GetUtcNow());
            }

            k++;
        }

        if (cancellationToken.IsCancellationRequested)
        {
            wasCancelled = true;
        }

        CloseOpenFixedRateCycleWallEnds(cycleWallStarts, cycleWallEnds, _timeProvider);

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

            if (!isWarmup && cycle - 1 < cycleWallStarts.Count)
            {
                var cycleElapsed = GetFixedRateCycleElapsed(cycle - 1, cycleWallStarts, cycleWallEnds);
                WriteCycleOrProgress(
                    options,
                    phaseStart,
                    cycle,
                    outcomes,
                    cycleOutcomes,
                    totalCycles,
                    sessionTotalRequests,
                    cycleElapsed);
            }
        }

        if (cancellationToken.IsCancellationRequested)
        {
            wasCancelled = true;
        }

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

    private async Task<(IReadOnlyList<RequestOutcome> Outcomes, bool WasCancelled)> RunBatchAsync(
        StressTestOptions options,
        StressTestTemplatePlan templatePlan,
        CancellationToken cancellationToken,
        bool isWarmup)
    {
        var outcomes = new List<RequestOutcome>();
        var wasCancelled = false;
        var phaseStart = _timeProvider.GetUtcNow();
        var totalCycles = GetTotalCycles(options, isWarmup);
        var sessionTotalRequests = GetSessionTotalRequests(options, isWarmup);
        var sessionRequestIndex = 0;

        var elapsed = TimeSpan.Zero;
        TimeSpan? nextWaveStart = null;

        for (var cycle = 1; ShouldStartCycle(cycle, phaseStart, options, isWarmup) && !cancellationToken.IsCancellationRequested; cycle++)
        {
            var cycleWallStart = _timeProvider.GetUtcNow();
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
                        if (!await DelayUnlessCancelledAsync(waitTime, cancellationToken).ConfigureAwait(false))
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
                    var payloadIndex = (request - 1) % templatePlan.Payloads.Count;
                    sessionRequestIndex++;

                    tasks[i] = SendAndReportAsync(
                        options,
                        templatePlan,
                        payloadIndex,
                        cycle,
                        request,
                        sessionRequestIndex,
                        sessionTotalRequests,
                        totalCycles,
                        isWarmup,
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

                if (waveOutcomes.Any(o => o.IsCancelled))
                {
                    wasCancelled = true;
                    break;
                }
            }

            if (!isWarmup)
            {
                var cycleElapsed = _timeProvider.GetUtcNow() - cycleWallStart;
                WriteCycleOrProgress(
                    options,
                    phaseStart,
                    cycle,
                    outcomes,
                    cycleOutcomes,
                    totalCycles,
                    sessionTotalRequests,
                    cycleElapsed);
            }

            if (!wasCancelled
                && ShouldStartCycle(cycle + 1, phaseStart, options, isWarmup)
                && options.CycleInterval > TimeSpan.Zero)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    wasCancelled = true;
                    break;
                }

                if (!await DelayUnlessCancelledAsync(options.CycleInterval, cancellationToken).ConfigureAwait(false))
                {
                    wasCancelled = true;
                    break;
                }

                elapsed += options.CycleInterval;
                nextWaveStart = null;
            }

            if (wasCancelled || cancellationToken.IsCancellationRequested)
            {
                wasCancelled = true;
                break;
            }
        }

        if (cancellationToken.IsCancellationRequested)
        {
            wasCancelled = true;
        }

        return (outcomes, wasCancelled);
    }

    private void WriteCycleOrProgress(
        StressTestOptions options,
        DateTimeOffset sessionStart,
        int cycle,
        IReadOnlyList<RequestOutcome> outcomes,
        IReadOnlyList<RequestOutcome> cycleOutcomes,
        int? totalCycles,
        int? sessionTotalRequests,
        TimeSpan cycleElapsed)
    {
        if (options.Progress && options.Verbose == VerboseMode.Off)
        {
            _reporter.WriteProgress(CreateProgressSnapshot(options, sessionStart, cycle, outcomes, totalCycles, sessionTotalRequests));
            return;
        }

        _reporter.WriteCycleSummary(cycle, totalCycles, cycleOutcomes, cycleElapsed, options.Load, options.Batch);
    }

    private SessionProgressSnapshot CreateProgressSnapshot(
        StressTestOptions options,
        DateTimeOffset sessionStart,
        int cycleNumber,
        IReadOnlyList<RequestOutcome> outcomes,
        int? totalCycles,
        int? totalRequests)
    {
        var succeeded = outcomes.Count(o => o.IsSuccess);
        var failed = outcomes.Count(o => !o.IsSuccess && !o.IsCancelled);
        var cancelled = outcomes.Count(o => o.IsCancelled);

        var measuredSessionElapsed = _timeProvider.GetUtcNow() - sessionStart;
        var completedWaves = options.Load == LoadMode.Batch
            ? ThroughputCalculator.CountSessionCompletedWaves(outcomes, options.Batch)
            : 0;

        if (options.IsDurationLimited)
        {
            return new SessionProgressSnapshot(
                outcomes.Count,
                null,
                succeeded,
                failed,
                cancelled,
                cycleNumber,
                null,
                _timeProvider.GetUtcNow() - sessionStart,
                options.Duration,
                measuredSessionElapsed,
                options.Load,
                options.Batch,
                completedWaves);
        }

        return new SessionProgressSnapshot(
            outcomes.Count,
            totalRequests,
            succeeded,
            failed,
            cancelled,
            cycleNumber,
            totalCycles,
            null,
            null,
            measuredSessionElapsed,
            options.Load,
            options.Batch,
            completedWaves);
    }

    private async Task<bool> DelayUnlessCancelledAsync(TimeSpan delay, CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(delay, _timeProvider, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }

    private bool ShouldStartCycle(int cycle, DateTimeOffset phaseStart, StressTestOptions options, bool isWarmup)
    {
        if (isWarmup)
        {
            return _timeProvider.GetUtcNow() - phaseStart < options.Warmup;
        }

        return options.IsDurationLimited
            ? _timeProvider.GetUtcNow() - phaseStart < options.Duration
            : cycle <= options.Cycles;
    }

    private static int? GetTotalCycles(StressTestOptions options, bool isWarmup) =>
        isWarmup || options.IsDurationLimited ? null : options.Cycles;

    private static int? GetSessionTotalRequests(StressTestOptions options, bool isWarmup) =>
        isWarmup || options.IsDurationLimited ? null : options.RequestsPerInterval * options.Cycles;

    private async Task<RequestOutcome> SendAndReportAsync(
        StressTestOptions options,
        StressTestTemplatePlan templatePlan,
        int payloadIndex,
        int cycle,
        int request,
        int sessionRequestIndex,
        int? sessionTotalRequests,
        int? totalCycles,
        bool isWarmup,
        CancellationToken cancellationToken)
    {
        var context = new RequestTemplateContext(
            sessionRequestIndex,
            cycle,
            request,
            _timeProvider.GetUtcNow(),
            _uuidGenerator.Next());

        var resolved = ResolveRequest(templatePlan, payloadIndex, context);
        var outcome = await _httpClient.SendAsync(
            options,
            resolved,
            cycle,
            request,
            cancellationToken).ConfigureAwait(false);

        outcome = outcome with
        {
            PayloadIndex = payloadIndex + 1,
            PayloadCount = templatePlan.Payloads.Count
        };

        if (!isWarmup)
        {
            ReportVerboseRequestIfNeeded(
                options,
                cycle,
                totalCycles,
                request,
                resolved.Body,
                templatePlan.Payloads.Count,
                sessionRequestIndex,
                sessionTotalRequests,
                outcome);
        }

        return outcome;
    }

    private ResolvedHttpRequest ResolveRequest(
        StressTestTemplatePlan plan,
        int payloadIndex,
        RequestTemplateContext context)
    {
        var url = new Uri(_templateRenderer.Render(plan.Url, context, jsonEscapeBuiltInValues: false), UriKind.Absolute);
        string? auth = plan.Auth is null
            ? null
            : _templateRenderer.Render(plan.Auth, context, jsonEscapeBuiltInValues: false);

        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, headerTemplate) in plan.Headers)
        {
            headers[name] = _templateRenderer.Render(headerTemplate, context, jsonEscapeBuiltInValues: false);
        }

        var body = _templateRenderer.Render(plan.Payloads[payloadIndex], context, jsonEscapeBuiltInValues: true);
        return new ResolvedHttpRequest(url, auth, headers, body);
    }

    private void ReportVerboseRequestIfNeeded(
        StressTestOptions options,
        int cycle,
        int? totalCycles,
        int request,
        string payload,
        int payloadCount,
        int sessionRequestIndex,
        int? sessionTotalRequests,
        RequestOutcome outcome)
    {
        if (!ShouldReportVerbose(options.Verbose, outcome))
        {
            return;
        }

        var requestPayload = HttpStressTestClient.HttpMethodSupportsBody(options.Method)
            ? payload
            : null;

        _reporter.WriteVerboseRequest(
            cycle,
            totalCycles,
            request,
            options.RequestsPerInterval,
            requestPayload,
            sessionRequestIndex,
            sessionTotalRequests,
            outcome.PayloadIndex,
            payloadCount,
            outcome);
    }

    internal static bool ShouldReportVerbose(VerboseMode mode, RequestOutcome outcome) =>
        mode switch
        {
            VerboseMode.Off => false,
            VerboseMode.Full => true,
            VerboseMode.Failures => !outcome.IsSuccess,
            _ => false
        };
}
