namespace Stressor.Core;

internal sealed class StressTestPhaseExecutor
{
    private readonly IHttpStressTestClient _httpClient;
    private readonly IConsoleSessionReporter _reporter;
    private readonly TimeProvider _timeProvider;
    private readonly IRequestTemplateRenderer _templateRenderer;
    private readonly IUuidGenerator _uuidGenerator;

    public StressTestPhaseExecutor(
        IHttpStressTestClient httpClient,
        IConsoleSessionReporter reporter,
        TimeProvider timeProvider,
        IRequestTemplateRenderer templateRenderer,
        IUuidGenerator uuidGenerator,
        StressTestOptions options,
        StressTestTemplatePlan templatePlan,
        StressTestPhase phase)
    {
        _httpClient = httpClient;
        _reporter = reporter;
        _timeProvider = timeProvider;
        _templateRenderer = templateRenderer;
        _uuidGenerator = uuidGenerator;
        Options = options;
        TemplatePlan = templatePlan;
        Phase = phase;
    }

    public StressTestOptions Options { get; }

    public StressTestTemplatePlan TemplatePlan { get; }

    public StressTestPhase Phase { get; }

    public DateTimeOffset UtcNow => _timeProvider.GetUtcNow();

    internal TimeProvider TimeProvider => _timeProvider;

    public bool ShouldStartCycle(int cycle, DateTimeOffset phaseStart) =>
        Phase.ShouldStartCycle(cycle, phaseStart, Options, _timeProvider);

    public async Task<bool> DelayUnlessCancelledAsync(TimeSpan delay, CancellationToken cancellationToken)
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

    public void WriteCycleOrProgress(
        DateTimeOffset phaseStart,
        int cycle,
        IReadOnlyList<RequestOutcome> outcomes,
        IReadOnlyList<RequestOutcome> cycleOutcomes,
        TimeSpan cycleElapsed)
    {
        if (!Phase.ReportCyclesAndProgress)
        {
            return;
        }

        if (Options.Progress && Options.Verbose == VerboseMode.Off)
        {
            _reporter.WriteProgress(
                CreateProgressSnapshot(phaseStart, cycle, outcomes));
            return;
        }

        _reporter.WriteCycleSummary(
            cycle,
            Phase.TotalCycles,
            cycleOutcomes,
            cycleElapsed,
            Options.Load,
            Options.Batch);
    }

    public async Task<RequestOutcome> SendAndReportAsync(
        int payloadIndex,
        int cycle,
        int request,
        int sessionRequestIndex,
        CancellationToken cancellationToken)
    {
        var context = new RequestTemplateContext(
            sessionRequestIndex,
            cycle,
            request,
            _timeProvider.GetUtcNow(),
            _uuidGenerator.Next());

        var resolved = ResolveRequest(payloadIndex, context);
        var outcome = await _httpClient.SendAsync(
            Options,
            resolved,
            cycle,
            request,
            cancellationToken).ConfigureAwait(false);

        outcome = outcome with
        {
            PayloadIndex = payloadIndex + 1,
            PayloadCount = TemplatePlan.Payloads.Count
        };

        if (Phase.ReportCyclesAndProgress)
        {
            ReportVerboseRequestIfNeeded(
                cycle,
                request,
                resolved.Body,
                sessionRequestIndex,
                outcome);
        }

        return outcome;
    }

    public static bool WasCancellationRequested(
        ref bool wasCancelled,
        CancellationToken cancellationToken)
    {
        if (wasCancelled || cancellationToken.IsCancellationRequested)
        {
            wasCancelled = true;
            return true;
        }

        return false;
    }

    public void ApplyTokenCancellation(ref bool wasCancelled, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            wasCancelled = true;
        }
    }

    public async Task<(TimeSpan Elapsed, TimeSpan? NextIntervalAnchor, bool WasCancelled, bool ContinuePhase)>
        TryWaitCycleIntervalAsync(
            int cycle,
            DateTimeOffset phaseStart,
            TimeSpan elapsed,
            TimeSpan? nextIntervalAnchor,
            bool wasCancelled,
            CancellationToken cancellationToken)
    {
        if (wasCancelled
            || !ShouldStartCycle(cycle + 1, phaseStart)
            || Options.CycleInterval <= TimeSpan.Zero)
        {
            return (elapsed, nextIntervalAnchor, wasCancelled, ContinuePhase: true);
        }

        if (cancellationToken.IsCancellationRequested)
        {
            return (elapsed, nextIntervalAnchor, WasCancelled: true, ContinuePhase: false);
        }

        if (!await DelayUnlessCancelledAsync(Options.CycleInterval, cancellationToken).ConfigureAwait(false))
        {
            return (elapsed, nextIntervalAnchor, WasCancelled: true, ContinuePhase: false);
        }

        return (
            elapsed + Options.CycleInterval,
            NextIntervalAnchor: null,
            wasCancelled,
            ContinuePhase: true);
    }

    private SessionProgressSnapshot CreateProgressSnapshot(
        DateTimeOffset phaseStart,
        int cycleNumber,
        IReadOnlyList<RequestOutcome> outcomes)
    {
        var succeeded = outcomes.Count(o => o.IsSuccess);
        var failed = outcomes.Count(o => !o.IsSuccess && !o.IsCancelled);
        var cancelled = outcomes.Count(o => o.IsCancelled);

        var measuredSessionElapsed = _timeProvider.GetUtcNow() - phaseStart;
        var completedWaves = Options.Load == LoadMode.Batch
            ? ThroughputCalculator.CountSessionCompletedWaves(outcomes, Options.Batch)
            : 0;

        if (Options.IsDurationLimited)
        {
            return new SessionProgressSnapshot(
                outcomes.Count,
                null,
                succeeded,
                failed,
                cancelled,
                cycleNumber,
                null,
                _timeProvider.GetUtcNow() - phaseStart,
                Options.Duration,
                measuredSessionElapsed,
                Options.Load,
                Options.Batch,
                completedWaves);
        }

        return new SessionProgressSnapshot(
            outcomes.Count,
            Phase.SessionTotalRequests,
            succeeded,
            failed,
            cancelled,
            cycleNumber,
            Phase.TotalCycles,
            null,
            null,
            measuredSessionElapsed,
            Options.Load,
            Options.Batch,
            completedWaves);
    }

    private ResolvedHttpRequest ResolveRequest(int payloadIndex, RequestTemplateContext context)
    {
        var plan = TemplatePlan;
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
        int cycle,
        int request,
        string payload,
        int sessionRequestIndex,
        RequestOutcome outcome)
    {
        if (!ShouldReportVerbose(Options.Verbose, outcome))
        {
            return;
        }

        var requestPayload = HttpStressTestClient.HttpMethodSupportsBody(Options.Method)
            ? payload
            : null;

        _reporter.WriteVerboseRequest(
            cycle,
            Phase.TotalCycles,
            request,
            Options.RequestsPerInterval,
            requestPayload,
            sessionRequestIndex,
            Phase.SessionTotalRequests,
            outcome.PayloadIndex,
            TemplatePlan.Payloads.Count,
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
