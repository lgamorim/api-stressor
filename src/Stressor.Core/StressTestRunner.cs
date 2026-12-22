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
            var (warmupOutcomes, warmupCancelled) = await RunPhaseAsync(
                options,
                templatePlan,
                StressTestPhase.Warmup(),
                cancellationToken).ConfigureAwait(false);
            warmupSummary = WarmupPhaseSummary.FromOutcomes(warmupOutcomes);
            _reporter.WriteWarmupComplete(warmupSummary);
            if (warmupCancelled)
            {
                return new SessionReport(options, [], true, warmupSummary);
            }
        }

        _reporter.WriteSessionStart(options);
        var measuredPhaseStart = _timeProvider.GetUtcNow();
        var (measuredOutcomes, wasCancelled) = await RunPhaseAsync(
            options,
            templatePlan,
            StressTestPhase.Measured(options),
            cancellationToken).ConfigureAwait(false);
        var measuredElapsed = _timeProvider.GetUtcNow() - measuredPhaseStart;
        var report = new SessionReport(options, measuredOutcomes, wasCancelled, warmupSummary, measuredElapsed);
        _reporter.WriteSessionComplete(report);
        return report;
    }

    private Task<(IReadOnlyList<RequestOutcome> Outcomes, bool WasCancelled)> RunPhaseAsync(
        StressTestOptions options,
        StressTestTemplatePlan templatePlan,
        StressTestPhase phase,
        CancellationToken cancellationToken)
    {
        var executor = new StressTestPhaseExecutor(
            _httpClient,
            _reporter,
            _timeProvider,
            _templateRenderer,
            _uuidGenerator,
            options,
            templatePlan,
            phase);

        var scheduler = LoadModeSchedulers.For(options.Load);
        return scheduler.RunPhaseAsync(executor, cancellationToken);
    }

    internal static bool ShouldReportVerbose(VerboseMode mode, RequestOutcome outcome) =>
        StressTestPhaseExecutor.ShouldReportVerbose(mode, outcome);
}
