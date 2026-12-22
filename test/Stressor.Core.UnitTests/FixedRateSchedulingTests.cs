namespace Stressor.Core.UnitTests;

using Microsoft.Extensions.Time.Testing;
using NSubstitute;

public class FixedRateSchedulingTests
{
    private readonly IJsonPayloadReader _payloadReader = Substitute.For<IJsonPayloadReader>();
    private readonly IHttpStressTestClient _httpClient = Substitute.For<IHttpStressTestClient>();
    private readonly IConsoleSessionReporter _reporter = Substitute.For<IConsoleSessionReporter>();
    private readonly RecordingTimeProvider _timeProvider = new();

    [Fact]
    public async Task Should_NotAccumulateDrift_When_TimerFiresLate()
    {
        const int requestCount = 5;
        const int intervalMs = 10;
        var sendOffsets = new List<TimeSpan>();

        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result("{}"));

        var time = new OvershootingDelayTimeProvider(TimeSpan.FromMilliseconds(5.6));
        long? phaseStartTimestamp = null;

        _httpClient.SendAsync(
                Arg.Any<StressTestOptions>(),
                Arg.Any<ResolvedHttpRequest>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                phaseStartTimestamp ??= time.GetTimestamp();
                sendOffsets.Add(time.GetElapsedTime(phaseStartTimestamp.Value, time.GetTimestamp()));
                var requestNumber = call.ArgAt<int>(3);
                var cycleNumber = call.ArgAt<int>(2);
                return Task.FromResult(new RequestOutcome(cycleNumber, requestNumber, true, false, 200, TimeSpan.Zero, null));
            });

        var runner = CreateRunner(time);
        var options = CreateOptions(requests: requestCount, cycles: 1, intervalMs: intervalMs, load: LoadMode.FixedRate);

        await runner.RunAsync(options, TestCancellation.Token);

        Assert.Equal(requestCount, sendOffsets.Count);
        AssertApproximateDelay(TimeSpan.Zero, sendOffsets[0]);

        Assert.True(time.Delays.Count >= 2);
        AssertApproximateDelay(TimeSpan.FromMilliseconds(intervalMs), time.Delays[0]);
        Assert.True(time.Delays[1] < TimeSpan.FromMilliseconds(intervalMs));
    }

    [Fact]
    public async Task Should_WriteFirstCycleSummary_Before_LastCycleScheduled()
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result("{}"));

        var fakeTime = new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var releaseCycleOne = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cycleOneSummarized = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cycleTwoSendObserved = 0;

        _httpClient.SendAsync(
                Arg.Any<StressTestOptions>(),
                Arg.Any<ResolvedHttpRequest>(),
                Arg.Is<int>(cycle => cycle == 1),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                await releaseCycleOne.Task.WaitAsync(TestCancellation.Token).ConfigureAwait(false);
                var requestNumber = call.ArgAt<int>(3);
                return new RequestOutcome(1, requestNumber, true, false, 200, TimeSpan.Zero, null);
            });

        _httpClient.SendAsync(
                Arg.Any<StressTestOptions>(),
                Arg.Any<ResolvedHttpRequest>(),
                Arg.Is<int>(cycle => cycle == 2),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                Interlocked.Increment(ref cycleTwoSendObserved);
                return Task.FromResult(new RequestOutcome(2, 1, true, false, 200, TimeSpan.Zero, null));
            });

        _reporter
            .When(r => r.WriteCycleSummary(
                Arg.Is<int>(cycle => cycle == 1),
                Arg.Any<int?>(),
                Arg.Any<IReadOnlyList<RequestOutcome>>(),
                Arg.Any<TimeSpan>(),
                LoadMode.FixedRate,
                Arg.Any<int>()))
            .Do(_ => cycleOneSummarized.TrySetResult());

        var runner = CreateRunner(fakeTime);
        var options = CreateOptions(
            requests: 2,
            cycles: 2,
            intervalMs: 1000,
            cycleIntervalMs: 60_000,
            load: LoadMode.FixedRate);

        var runTask = runner.RunAsync(options, TestCancellation.Token);

        await WaitUntilAsync(() => ReceivedCycleOneSendCount() == 1, TestCancellation.Token);
        fakeTime.Advance(TimeSpan.FromSeconds(1));
        await WaitUntilAsync(() => ReceivedCycleOneSendCount() == 2, TestCancellation.Token);
        Assert.Equal(0, cycleTwoSendObserved);

        releaseCycleOne.SetResult();
        await cycleOneSummarized.Task.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation.Token);

        Assert.Equal(0, cycleTwoSendObserved);

        fakeTime.Advance(TimeSpan.FromMinutes(2));
        await runTask.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation.Token);

        Assert.Equal(2, cycleTwoSendObserved);
    }

    [Fact]
    public async Task Should_StopWarmupWithinBudget_When_FixedRate()
    {
        ConfigureSuccessfulRequest();
        var advancingTime = new AdvancingTimeProvider();
        var runner = CreateRunner(advancingTime);
        var options = CreateOptions(
                requests: 1,
                cycles: 1,
                intervalMs: 1000,
                load: LoadMode.FixedRate,
                cycleIntervalMs: 1000)
            with
        { Warmup = TimeSpan.FromSeconds(3) };

        var report = await runner.RunAsync(options, TestCancellation.Token);

        Assert.NotNull(report.WarmupSummary);
        Assert.Equal(2, report.WarmupSummary.TotalRequests);
        Assert.Equal(1, report.TotalRequests);
    }

    [Fact]
    public async Task Should_StopDurationWithinBudget_When_FixedRate()
    {
        ConfigureSuccessfulRequest();
        var advancingTime = new AdvancingTimeProvider();
        var runner = CreateRunner(advancingTime);
        var options = CreateOptions(
            requests: 1,
            cycles: 1,
            intervalMs: 1000,
            load: LoadMode.FixedRate,
            cycleIntervalMs: 1000,
            duration: TimeSpan.FromSeconds(3));

        var report = await runner.RunAsync(options, TestCancellation.Token);

        Assert.Equal(2, report.TotalRequests);
    }

    [Fact]
    public async Task Should_ReportTwoRequestsPerSecond_When_TwoRequestsOneSecondIntervalInstantResponses()
    {
        ConfigureSuccessfulRequest();
        TimeSpan? firstCycleElapsed = null;
        _reporter
            .When(r => r.WriteCycleSummary(
                Arg.Is<int>(cycle => cycle == 1),
                Arg.Any<int?>(),
                Arg.Any<IReadOnlyList<RequestOutcome>>(),
                Arg.Any<TimeSpan>(),
                LoadMode.FixedRate,
                Arg.Any<int>()))
            .Do(callInfo => firstCycleElapsed = callInfo.ArgAt<TimeSpan>(3));

        var advancingTime = new AdvancingTimeProvider();
        var runner = CreateRunner(advancingTime);
        var options = CreateOptions(requests: 2, cycles: 1, intervalMs: 1000, load: LoadMode.FixedRate);

        await runner.RunAsync(options, TestCancellation.Token);

        Assert.NotNull(firstCycleElapsed);
        AssertApproximateDelay(TimeSpan.FromSeconds(1), firstCycleElapsed.Value);
        var rate = ThroughputCalculator.ComputeRequestsPerSecond(2, firstCycleElapsed.Value);
        Assert.NotNull(rate);
        Assert.InRange(rate.Value, 1.9, 2.1);
    }

    [Fact]
    public async Task Should_ReportNonNaRate_When_SingleRequestPerCycle()
    {
        ConfigureSuccessfulRequest(latency: TimeSpan.FromMilliseconds(100));
        double? cycleRate = null;
        _reporter
            .When(r => r.WriteCycleSummary(
                Arg.Is<int>(cycle => cycle == 1),
                Arg.Any<int?>(),
                Arg.Any<IReadOnlyList<RequestOutcome>>(),
                Arg.Any<TimeSpan>(),
                LoadMode.FixedRate,
                Arg.Any<int>()))
            .Do(callInfo =>
            {
                var elapsed = callInfo.ArgAt<TimeSpan>(3);
                var outcomes = callInfo.ArgAt<IReadOnlyList<RequestOutcome>>(2);
                cycleRate = ThroughputCalculator.ComputeRequestsPerSecond(
                    ThroughputCalculator.CountCompletedRequests(outcomes),
                    elapsed);
            });

        var runner = CreateRunner(_timeProvider);
        var options = CreateOptions(requests: 1, cycles: 1, load: LoadMode.FixedRate);

        await runner.RunAsync(options, TestCancellation.Token);

        Assert.NotNull(cycleRate);
        Assert.NotEqual("N/A", ThroughputFormatter.FormatRequestsPerSecond(cycleRate));
    }

    private int ReceivedCycleOneSendCount()
    {
        return _httpClient.ReceivedCalls()
            .Count(call =>
                call.GetMethodInfo().Name == nameof(IHttpStressTestClient.SendAsync)
                && call.GetArguments()[2] is int cycle
                && cycle == 1);
    }

    private static async Task WaitUntilAsync(Func<bool> condition, CancellationToken cancellationToken)
    {
        while (!condition())
        {
            await Task.Yield();
            cancellationToken.ThrowIfCancellationRequested();
        }
    }

    private void ConfigureSuccessfulRequest(TimeSpan? latency = null)
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result("{}"));

        _httpClient.SendAsync(
                Arg.Any<StressTestOptions>(),
                Arg.Any<ResolvedHttpRequest>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var requestNumber = call.ArgAt<int>(3);
                var cycleNumber = call.ArgAt<int>(2);
                return Task.FromResult(new RequestOutcome(
                    cycleNumber,
                    requestNumber,
                    true,
                    false,
                    200,
                    latency ?? TimeSpan.Zero,
                    null));
            });
    }

    private StressTestRunner CreateRunner(TimeProvider timeProvider) =>
        new(
            _payloadReader,
            _httpClient,
            _reporter,
            timeProvider,
            new StressTestTemplatePreparer(),
            new RequestTemplateRenderer(),
            new RandomUuidGenerator(),
            new FakeEnvironmentVariableReader());

    private static void AssertApproximateDelay(TimeSpan expected, TimeSpan actual)
    {
        var difference = Math.Abs((expected - actual).TotalMilliseconds);
        Assert.True(difference < 5, $"Expected delay near {expected}, but was {actual}.");
    }

    private static StressTestOptions CreateOptions(
        int requests = 1,
        int cycles = 1,
        int intervalMs = 1000,
        LoadMode load = LoadMode.FixedRate,
        int cycleIntervalMs = 0,
        TimeSpan? duration = null) =>
        new("https://example.com", "payload.json", HttpMethod.Post, requests, TimeSpan.FromMilliseconds(intervalMs), cycles, Load: load)
        {
            CycleInterval = TimeSpan.FromMilliseconds(cycleIntervalMs),
            Duration = duration
        };
}
