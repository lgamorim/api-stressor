namespace Stressor.Core.UnitTests;

using NSubstitute;

public class StressTestRunnerTests
{
    private readonly IJsonPayloadReader _payloadReader = Substitute.For<IJsonPayloadReader>();
    private readonly IHttpStressTestClient _httpClient = Substitute.For<IHttpStressTestClient>();
    private readonly IConsoleSessionReporter _reporter = Substitute.For<IConsoleSessionReporter>();
    private readonly RecordingTimeProvider _timeProvider = new();

    [Fact]
    public async Task Should_SendSingleRequest_When_OneCycleOneRequest()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();
        var options = CreateOptions(requests: 1, cycles: 1);

        var report = await runner.RunAsync(options, TestCancellation.Token);

        Assert.Equal(1, report.TotalRequests);
        await _httpClient.Received(1).SendAsync(options, Arg.Is<ResolvedHttpRequest>(r => r.Body == "{}"),
            1,
            1,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_SendSixRequests_When_TwoCyclesThreeRequests()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();
        var options = CreateOptions(requests: 3, cycles: 2, intervalMs: 3000);

        var report = await runner.RunAsync(options, TestCancellation.Token);

        Assert.Equal(6, report.TotalRequests);
        await _httpClient.Received(6).SendAsync(
            Arg.Any<StressTestOptions>(),
            Arg.Any<ResolvedHttpRequest>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_InvokeExpectedDelay_When_RatePacing()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();
        var options = CreateOptions(requests: 3, cycles: 1, intervalMs: 3000);

        await runner.RunAsync(options, TestCancellation.Token);

        Assert.Equal(2, _timeProvider.Delays.Count);
        AssertApproximateDelay(TimeSpan.FromMilliseconds(3000), _timeProvider.Delays[0]);
        AssertApproximateDelay(TimeSpan.FromMilliseconds(3000), _timeProvider.Delays[1]);
    }

    [Fact]
    public async Task Should_WaitIntervalBetweenConsecutiveRequests_When_MultipleCycles()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();
        var options = CreateOptions(requests: 1, cycles: 2, intervalMs: 5000);

        await runner.RunAsync(options, TestCancellation.Token);

        Assert.Single(_timeProvider.Delays);
        AssertApproximateDelay(TimeSpan.FromMilliseconds(5000), _timeProvider.Delays[0]);
    }

    [Fact]
    public async Task Should_SkipWaitWhenLatencyExceedInterval_When_SlowRequest()
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result("{}"));

        _httpClient.SendAsync(
                Arg.Any<StressTestOptions>(),
                Arg.Any<ResolvedHttpRequest>(),
                Arg.Any<int>(),
                Arg.Is<int>(n => n == 1),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new RequestOutcome(1, 1, true, false, 200, TimeSpan.FromSeconds(2), null)));

        _httpClient.SendAsync(
                Arg.Any<StressTestOptions>(),
                Arg.Any<ResolvedHttpRequest>(),
                Arg.Any<int>(),
                Arg.Is<int>(n => n == 2),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new RequestOutcome(1, 2, true, false, 200, TimeSpan.Zero, null)));

        var runner = CreateRunner();
        var options = CreateOptions(requests: 2, cycles: 1, intervalMs: 1000);

        await runner.RunAsync(options, TestCancellation.Token);

        Assert.Empty(_timeProvider.Delays);
    }

    [Fact]
    public async Task Should_NeverDelayBeforeSend_When_FirstRequestInSession()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();
        var options = CreateOptions(requests: 1, cycles: 1, intervalMs: 5000);

        await runner.RunAsync(options, TestCancellation.Token);

        Assert.Empty(_timeProvider.Delays);
    }

    [Fact]
    public async Task Should_ReturnEmptyReport_When_CancelledBeforeFirstRequest()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var report = await runner.RunAsync(CreateOptions(), cts.Token);

        Assert.Empty(report.Outcomes);
        Assert.True(report.WasCancelled);
        await _httpClient.DidNotReceive().SendAsync(
            Arg.Any<StressTestOptions>(),
            Arg.Any<ResolvedHttpRequest>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_StopAfterInFlightRequest_When_CancelledMidCycle()
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result("{}"));

        _httpClient.SendAsync(
                Arg.Any<StressTestOptions>(),
                Arg.Any<ResolvedHttpRequest>(),
                Arg.Any<int>(),
                Arg.Is<int>(n => n == 1),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new RequestOutcome(1, 1, true, false, 200, TimeSpan.Zero, null)));

        _httpClient.SendAsync(
                Arg.Any<StressTestOptions>(),
                Arg.Any<ResolvedHttpRequest>(),
                Arg.Any<int>(),
                Arg.Is<int>(n => n == 2),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new RequestOutcome(1, 2, false, true, null, TimeSpan.Zero, "cancelled")));

        var runner = CreateRunner();
        var options = CreateOptions(requests: 3, cycles: 1);

        var report = await runner.RunAsync(options, TestCancellation.Token);

        Assert.Equal(2, report.TotalRequests);
        Assert.True(report.WasCancelled);
    }

    [Fact]
    public async Task Should_IncludeAllInReport_When_MixedOutcomes()
    {
        ConfigureSuccessfulRequest();
        _httpClient.SendAsync(
                Arg.Any<StressTestOptions>(),
                Arg.Any<ResolvedHttpRequest>(),
                Arg.Any<int>(),
                Arg.Is<int>(n => n == 2),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new RequestOutcome(1, 2, false, false, 500, TimeSpan.Zero, "fail")));

        var runner = CreateRunner();
        var report = await runner.RunAsync(CreateOptions(requests: 2, cycles: 1), TestCancellation.Token);

        Assert.Equal(2, report.TotalRequests);
        Assert.Equal(1, report.SucceededCount);
        Assert.Equal(1, report.FailedCount);
    }

    [Fact]
    public async Task Should_ContinueRemainingRequests_When_ClientThrowOnOneRequest()
    {
        ConfigureSuccessfulRequest();
        _httpClient.SendAsync(
                Arg.Any<StressTestOptions>(),
                Arg.Any<ResolvedHttpRequest>(),
                Arg.Any<int>(),
                Arg.Is<int>(n => n == 1),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new RequestOutcome(1, 1, false, false, null, TimeSpan.Zero, "boom")));

        var runner = CreateRunner();
        var report = await runner.RunAsync(CreateOptions(requests: 2, cycles: 1), TestCancellation.Token);

        Assert.Equal(2, report.TotalRequests);
        Assert.Equal(1, report.FailedCount);
        Assert.Equal(1, report.SucceededCount);
    }

    [Fact]
    public async Task Should_SendSamePayloadEveryRequest_When_SinglePayloadList()
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result("\"same\""));
        ConfigureSuccessfulRequestForAnyPayload();

        var runner = CreateRunner();
        await runner.RunAsync(CreateOptions(requests: 3, cycles: 2), TestCancellation.Token);

        await _httpClient.Received(6).SendAsync(
            Arg.Any<StressTestOptions>(),
            Arg.Is<ResolvedHttpRequest>(r => r.Body == "\"same\""),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_RotateAndWrapsWithinCycle_When_MultiplePayloads()
    {
        ConfigureMultiplePayloads(["\"a\"", "\"b\"", "\"c\""]);
        var runner = CreateRunner();

        await runner.RunAsync(CreateOptions(requests: 5, cycles: 1), TestCancellation.Token);

        await AssertPayloadSequenceAsync(["\"a\"", "\"b\"", "\"c\"", "\"a\"", "\"b\""]);
    }

    [Fact]
    public async Task Should_ExactCountNoWrap_When_MultiplePayloads()
    {
        ConfigureMultiplePayloads(["\"a\"", "\"b\"", "\"c\""]);
        var runner = CreateRunner();

        await runner.RunAsync(CreateOptions(requests: 3, cycles: 1), TestCancellation.Token);

        await AssertPayloadSequenceAsync(["\"a\"", "\"b\"", "\"c\""]);
    }

    [Fact]
    public async Task Should_PartialCountNoWrap_When_MultiplePayloads()
    {
        ConfigureMultiplePayloads(["\"a\"", "\"b\"", "\"c\""]);
        var runner = CreateRunner();

        await runner.RunAsync(CreateOptions(requests: 2, cycles: 1), TestCancellation.Token);

        await AssertPayloadSequenceAsync(["\"a\"", "\"b\""]);
    }

    [Fact]
    public async Task Should_OneRequestUseFirstOnly_When_MultiplePayloads()
    {
        ConfigureMultiplePayloads(["\"a\"", "\"b\"", "\"c\""]);
        var runner = CreateRunner();

        await runner.RunAsync(CreateOptions(requests: 1, cycles: 1), TestCancellation.Token);

        await AssertPayloadSequenceAsync(["\"a\""]);
    }

    [Fact]
    public async Task Should_ResetAtStartOfNextCycle_When_MultiplePayloads()
    {
        ConfigureMultiplePayloads(["\"a\"", "\"b\"", "\"c\""]);
        var runner = CreateRunner();

        await runner.RunAsync(CreateOptions(requests: 4, cycles: 2), TestCancellation.Token);

        await AssertPayloadSequenceAsync(["\"a\"", "\"b\"", "\"c\"", "\"a\"", "\"a\"", "\"b\"", "\"c\"", "\"a\""]);
    }

    [Fact]
    public async Task Should_FailureContinueRotation_When_MultiplePayloads()
    {
        ConfigureMultiplePayloads(["\"a\"", "\"b\"", "\"c\""]);
        _httpClient.SendAsync(
                Arg.Any<StressTestOptions>(),
                Arg.Any<ResolvedHttpRequest>(),
                Arg.Any<int>(),
                Arg.Is<int>(n => n == 2),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new RequestOutcome(1, 2, false, false, 500, TimeSpan.Zero, "fail")));

        var runner = CreateRunner();
        var report = await runner.RunAsync(CreateOptions(requests: 3, cycles: 1), TestCancellation.Token);

        Assert.Equal(3, report.TotalRequests);
        await AssertPayloadSequenceAsync(["\"a\"", "\"b\"", "\"c\""]);
    }

    [Fact]
    public async Task Should_StopRotation_When_MultiplePayloads_CancelledMidCycle()
    {
        ConfigureMultiplePayloads(["\"a\"", "\"b\"", "\"c\""]);

        _httpClient.SendAsync(
                Arg.Any<StressTestOptions>(),
                Arg.Any<ResolvedHttpRequest>(),
                Arg.Any<int>(),
                Arg.Is<int>(n => n == 1),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new RequestOutcome(1, 1, true, false, 200, TimeSpan.Zero, null)));

        _httpClient.SendAsync(
                Arg.Any<StressTestOptions>(),
                Arg.Any<ResolvedHttpRequest>(),
                Arg.Any<int>(),
                Arg.Is<int>(n => n == 2),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new RequestOutcome(1, 2, false, true, null, TimeSpan.Zero, "cancelled")));

        var runner = CreateRunner();
        var report = await runner.RunAsync(CreateOptions(requests: 3, cycles: 1), TestCancellation.Token);

        Assert.Equal(2, report.TotalRequests);
        Assert.True(report.WasCancelled);
        await AssertPayloadSequenceAsync(["\"a\"", "\"b\""]);
    }

    [Fact]
    public async Task Should_NotCallWriteVerboseRequest_When_VerboseOff()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();

        await runner.RunAsync(CreateOptions(requests: 3, cycles: 1), TestCancellation.Token);

        _reporter.DidNotReceive().WriteVerboseRequest(
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<string?>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<RequestOutcome>());
    }

    [Fact]
    public async Task Should_CallWriteVerboseRequestPerRequest_When_VerboseFull()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();

        await runner.RunAsync(CreateOptions(requests: 3, cycles: 1, verbose: VerboseMode.Full), TestCancellation.Token);

        _reporter.Received(3).WriteVerboseRequest(
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<string?>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<RequestOutcome>());
    }

    [Fact]
    public async Task Should_CallForEveryRequest_When_VerboseFull_MultipleCycles()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();

        await runner.RunAsync(CreateOptions(requests: 3, cycles: 2, verbose: VerboseMode.Full), TestCancellation.Token);

        _reporter.Received(6).WriteVerboseRequest(
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<string?>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<RequestOutcome>());
    }

    [Fact]
    public async Task Should_PassCorrectPositionPayloadAndIndex_When_VerboseFull()
    {
        ConfigureMultiplePayloads(["\"a\"", "\"b\"", "\"c\""]);
        var runner = CreateRunner();

        await runner.RunAsync(CreateOptions(requests: 3, cycles: 2, verbose: VerboseMode.Full), TestCancellation.Token);

        _reporter.Received(1).WriteVerboseRequest(
            2,
            2,
            2,
            3,
            "\"b\"",
            5,
            6,
            2,
            3,
            Arg.Any<RequestOutcome>());
    }

    [Fact]
    public async Task Should_NeverCallWriteVerboseRequest_When_VerboseFailures_AllSuccess()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();

        await runner.RunAsync(CreateOptions(requests: 3, cycles: 1, verbose: VerboseMode.Failures), TestCancellation.Token);

        _reporter.DidNotReceive().WriteVerboseRequest(
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<string?>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<RequestOutcome>());
    }

    [Fact]
    public async Task Should_CallOnlyForFailures_When_VerboseFailures_Mixed()
    {
        ConfigureSuccessfulRequest();
        _httpClient.SendAsync(
                Arg.Any<StressTestOptions>(),
                Arg.Any<ResolvedHttpRequest>(),
                Arg.Any<int>(),
                Arg.Is<int>(n => n == 2),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new RequestOutcome(1, 2, false, false, 500, TimeSpan.Zero, "fail")));

        var runner = CreateRunner();

        await runner.RunAsync(CreateOptions(requests: 3, cycles: 1, verbose: VerboseMode.Failures), TestCancellation.Token);

        _reporter.Received(1).WriteVerboseRequest(
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Is<int>(n => n == 2),
            Arg.Any<int>(),
            Arg.Any<string?>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Is<RequestOutcome>(o => !o.IsSuccess));
    }

    [Fact]
    public async Task Should_PassOutcomeWithError_When_VerboseFull_FailedRequest()
    {
        ConfigureSuccessfulRequest();
        _httpClient.SendAsync(
                Arg.Any<StressTestOptions>(),
                Arg.Any<ResolvedHttpRequest>(),
                Arg.Any<int>(),
                Arg.Is<int>(n => n == 1),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new RequestOutcome(1, 1, false, false, 500, TimeSpan.Zero, "fail")));

        var runner = CreateRunner();

        await runner.RunAsync(CreateOptions(requests: 1, cycles: 1, verbose: VerboseMode.Full), TestCancellation.Token);

        _reporter.Received(1).WriteVerboseRequest(
            1,
            1,
            1,
            1,
            "{}",
            1,
            1,
            1,
            1,
            Arg.Is<RequestOutcome>(o => !o.IsSuccess && o.ErrorMessage == "fail"));
    }

    [Fact]
    public async Task Should_NeverCallWriteVerboseRequest_When_VerboseFull_CancelledBeforeFirstRequest()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await runner.RunAsync(CreateOptions(verbose: VerboseMode.Full), cts.Token);

        _reporter.DidNotReceive().WriteVerboseRequest(
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<string?>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<RequestOutcome>());
    }

    [Fact]
    public async Task Should_CallOnlyForCompletedRequests_When_VerboseFull_CancelledMidCycle()
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result("{}"));

        _httpClient.SendAsync(
                Arg.Any<StressTestOptions>(),
                Arg.Any<ResolvedHttpRequest>(),
                Arg.Any<int>(),
                Arg.Is<int>(n => n == 1),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new RequestOutcome(1, 1, true, false, 200, TimeSpan.Zero, null)));

        _httpClient.SendAsync(
                Arg.Any<StressTestOptions>(),
                Arg.Any<ResolvedHttpRequest>(),
                Arg.Any<int>(),
                Arg.Is<int>(n => n == 2),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new RequestOutcome(1, 2, false, true, null, TimeSpan.Zero, "cancelled")));

        var runner = CreateRunner();

        await runner.RunAsync(CreateOptions(requests: 3, cycles: 1, verbose: VerboseMode.Full), TestCancellation.Token);

        _reporter.Received(2).WriteVerboseRequest(
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<string?>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<RequestOutcome>());
    }

    [Theory]
    [InlineData(VerboseMode.Off, true, false)]
    [InlineData(VerboseMode.Full, true, true)]
    [InlineData(VerboseMode.Failures, true, false)]
    [InlineData(VerboseMode.Failures, false, true)]
    public void Should_ReturnExpectedResult_When_ShouldReportVerbose(VerboseMode mode, bool isSuccess, bool expected)
    {
        var outcome = new RequestOutcome(1, 1, isSuccess, false, isSuccess ? 200 : 500, TimeSpan.Zero, isSuccess ? null : "fail");

        Assert.Equal(expected, StressTestRunner.ShouldReportVerbose(mode, outcome));
    }

    [Fact]
    public async Task Should_StillDelayBetweenStart_When_FixedRate_SlowRequest()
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
                var latency = requestNumber == 1 ? TimeSpan.FromSeconds(2) : TimeSpan.Zero;
                return Task.FromResult(new RequestOutcome(1, requestNumber, true, false, 200, latency, null));
            });

        var runner = CreateRunner();
        var options = CreateOptions(requests: 2, cycles: 1, intervalMs: 1000, load: LoadMode.FixedRate);

        await runner.RunAsync(options, TestCancellation.Token);

        Assert.Single(_timeProvider.Delays);
        AssertApproximateDelay(TimeSpan.FromMilliseconds(1000), _timeProvider.Delays[0]);
    }

    [Fact]
    public async Task Should_StartSecondBeforeFirstComplete_When_FixedRate_OverlappingSend()
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result("{}"));

        var releaseFirst = new TaskCompletionSource<RequestOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondInvoked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        _httpClient.SendAsync(
                Arg.Any<StressTestOptions>(),
                Arg.Any<ResolvedHttpRequest>(),
                Arg.Any<int>(),
                Arg.Is<int>(n => n == 1),
                Arg.Any<CancellationToken>())
            .Returns(releaseFirst.Task);

        _httpClient.SendAsync(
                Arg.Any<StressTestOptions>(),
                Arg.Any<ResolvedHttpRequest>(),
                Arg.Any<int>(),
                Arg.Is<int>(n => n == 2),
                Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                secondInvoked.TrySetResult();
                return Task.FromResult(new RequestOutcome(1, 2, true, false, 200, TimeSpan.Zero, null));
            });

        var runner = CreateRunner();
        var options = CreateOptions(requests: 2, cycles: 1, intervalMs: 1000, load: LoadMode.FixedRate);

        var runTask = runner.RunAsync(options, TestCancellation.Token);

        await secondInvoked.Task.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation.Token);
        Assert.False(releaseFirst.Task.IsCompleted);

        releaseFirst.SetResult(new RequestOutcome(1, 1, true, false, 200, TimeSpan.FromSeconds(2), null));
        await runTask;
    }

    [Fact]
    public async Task Should_ScheduleAcrossCycleBoundary_When_FixedRate_MultipleCycles()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();
        var options = CreateOptions(requests: 1, cycles: 2, intervalMs: 5000, load: LoadMode.FixedRate);

        await runner.RunAsync(options, TestCancellation.Token);

        Assert.Single(_timeProvider.Delays);
        AssertApproximateDelay(TimeSpan.FromMilliseconds(5000), _timeProvider.Delays[0]);
    }

    [Fact]
    public async Task Should_ReturnEmptyReport_When_FixedRate_CancelledBeforeFirstRequest()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var report = await runner.RunAsync(CreateOptions(load: LoadMode.FixedRate), cts.Token);

        Assert.Empty(report.Outcomes);
        Assert.True(report.WasCancelled);
        await _httpClient.DidNotReceive().SendAsync(
            Arg.Any<StressTestOptions>(),
            Arg.Any<ResolvedHttpRequest>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_StopSchedulingRemaining_When_FixedRate_CancelledMidSchedule()
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result("{}"));

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestCancellation.Token);
        var cancellingTimeProvider = new CancellingAfterFirstDelayTimeProvider(cts);

        ConfigureSuccessfulRequestForAnyPayload();

        var runner = CreateRunner(cancellingTimeProvider);
        var options = CreateOptions(requests: 3, cycles: 1, load: LoadMode.FixedRate);

        var report = await runner.RunAsync(options, cts.Token);

        Assert.Equal(2, report.TotalRequests);
        Assert.True(report.WasCancelled);
        await _httpClient.Received(2).SendAsync(
            Arg.Any<StressTestOptions>(),
            Arg.Any<ResolvedHttpRequest>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_RotateWithinCycle_When_FixedRate_MultiplePayloads()
    {
        ConfigureMultiplePayloads(["\"a\"", "\"b\"", "\"c\""]);
        var runner = CreateRunner();
        var options = CreateOptions(requests: 4, cycles: 1, load: LoadMode.FixedRate);

        await runner.RunAsync(options, TestCancellation.Token);

        await AssertPayloadSequenceAsync(["\"a\"", "\"b\"", "\"c\"", "\"a\""]);
    }

    [Fact]
    public async Task Should_IncludeAllInReport_When_FixedRate_MixedOutcomes()
    {
        ConfigureSuccessfulRequest();
        _httpClient.SendAsync(
                Arg.Any<StressTestOptions>(),
                Arg.Any<ResolvedHttpRequest>(),
                Arg.Any<int>(),
                Arg.Is<int>(n => n == 2),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new RequestOutcome(1, 2, false, false, 500, TimeSpan.Zero, "fail")));

        var runner = CreateRunner();
        var report = await runner.RunAsync(CreateOptions(requests: 2, cycles: 1, load: LoadMode.FixedRate), TestCancellation.Token);

        Assert.Equal(2, report.TotalRequests);
        Assert.Equal(1, report.SucceededCount);
        Assert.Equal(1, report.FailedCount);
    }

    [Fact]
    public async Task Should_ContinueRemaining_When_FixedRate_ClientThrowOnOneRequest()
    {
        ConfigureSuccessfulRequest();
        _httpClient.SendAsync(
                Arg.Any<StressTestOptions>(),
                Arg.Any<ResolvedHttpRequest>(),
                Arg.Any<int>(),
                Arg.Is<int>(n => n == 1),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new RequestOutcome(1, 1, false, false, null, TimeSpan.Zero, "boom")));

        var runner = CreateRunner();
        var report = await runner.RunAsync(CreateOptions(requests: 2, cycles: 1, load: LoadMode.FixedRate), TestCancellation.Token);

        Assert.Equal(2, report.TotalRequests);
        Assert.Equal(1, report.FailedCount);
        Assert.Equal(1, report.SucceededCount);
    }

    [Fact]
    public async Task Should_PassSessionIndexToReporter_When_FixedRate_VerboseFull()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();
        var options = CreateOptions(requests: 3, cycles: 2, verbose: VerboseMode.Full, load: LoadMode.FixedRate);

        await runner.RunAsync(options, TestCancellation.Token);

        _reporter.Received(1).WriteVerboseRequest(
            2,
            2,
            2,
            3,
            Arg.Any<string?>(),
            5,
            6,
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<RequestOutcome>());
    }

    [Fact]
    public async Task Should_StillWriteCycleSummary_When_FixedRate()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();

        await runner.RunAsync(CreateOptions(requests: 2, cycles: 2, load: LoadMode.FixedRate), TestCancellation.Token);

        _reporter.Received(2).WriteCycleSummary(
            Arg.Any<int>(),
            2,
            Arg.Any<IReadOnlyList<RequestOutcome>>(),
            Arg.Any<TimeSpan>(),
            LoadMode.FixedRate,
            Arg.Any<int>());
    }

    [Fact]
    public async Task Should_StillWriteCycleSummary_When_VerboseTrue()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();

        await runner.RunAsync(CreateOptions(requests: 2, cycles: 2, verbose: VerboseMode.Full), TestCancellation.Token);

        _reporter.Received(2).WriteCycleSummary(
            Arg.Any<int>(),
            2,
            Arg.Any<IReadOnlyList<RequestOutcome>>(),
            Arg.Any<TimeSpan>(),
            Arg.Any<LoadMode>(),
            Arg.Any<int>());
    }

    [Fact]
    public async Task Should_ThrowArgumentException_When_InvalidOptions()
    {
        var runner = CreateRunner();
        var options = CreateOptions(cycles: 0);

        var exception = await Assert.ThrowsAsync<ArgumentException>(
            () => runner.RunAsync(options, TestCancellation.Token));

        Assert.Contains("Cycles", exception.Message, StringComparison.OrdinalIgnoreCase);
        await _payloadReader.DidNotReceive().ReadAsync(
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_PropagateException_When_PayloadFileNotFound()
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns<Task<JsonPayloadReadResult>>(_ => throw new FileNotFoundException("Payload file not found: missing.json", "missing.json"));

        var runner = CreateRunner();

        await Assert.ThrowsAsync<FileNotFoundException>(
            () => runner.RunAsync(CreateOptions(), TestCancellation.Token));
    }

    [Fact]
    public async Task Should_PropagateJsonPayloadValidationException_When_InvalidPayload()
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns<Task<JsonPayloadReadResult>>(_ => throw new JsonPayloadValidationException("Payload file is empty or contains only whitespace."));

        var runner = CreateRunner();

        await Assert.ThrowsAsync<JsonPayloadValidationException>(
            () => runner.RunAsync(CreateOptions(), TestCancellation.Token));
    }

    [Fact]
    public async Task Should_SendSingleRequest_When_Batch_OneCycleOneRequest()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();
        var options = CreateOptions(requests: 1, cycles: 1, load: LoadMode.Batch);

        var report = await runner.RunAsync(options, TestCancellation.Token);

        Assert.Equal(1, report.TotalRequests);
        await _httpClient.Received(1).SendAsync(options, Arg.Is<ResolvedHttpRequest>(r => r.Body == "{}"),
            1,
            1,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_AllRequestsStartInParallel_When_Batch_SingleWave()
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result("{}"));

        var releaseFirst = new TaskCompletionSource<RequestOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondInvoked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        _httpClient.SendAsync(
                Arg.Any<StressTestOptions>(),
                Arg.Any<ResolvedHttpRequest>(),
                Arg.Any<int>(),
                Arg.Is<int>(n => n == 1),
                Arg.Any<CancellationToken>())
            .Returns(releaseFirst.Task);

        _httpClient.SendAsync(
                Arg.Any<StressTestOptions>(),
                Arg.Any<ResolvedHttpRequest>(),
                Arg.Any<int>(),
                Arg.Is<int>(n => n == 2),
                Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                secondInvoked.TrySetResult();
                return Task.FromResult(new RequestOutcome(1, 2, true, false, 200, TimeSpan.Zero, null));
            });

        _httpClient.SendAsync(
                Arg.Any<StressTestOptions>(),
                Arg.Any<ResolvedHttpRequest>(),
                Arg.Any<int>(),
                Arg.Is<int>(n => n == 3),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new RequestOutcome(1, 3, true, false, 200, TimeSpan.Zero, null)));

        var runner = CreateRunner();
        var options = CreateOptions(requests: 3, cycles: 1, load: LoadMode.Batch, batch: 3);

        var runTask = runner.RunAsync(options, TestCancellation.Token);

        await secondInvoked.Task.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation.Token);
        Assert.False(releaseFirst.Task.IsCompleted);

        releaseFirst.SetResult(new RequestOutcome(1, 1, true, false, 200, TimeSpan.FromSeconds(2), null));
        await runTask;
    }

    [Fact]
    public async Task Should_SendAllRequests_When_Batch_MultipleWaves()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();
        var options = CreateOptions(requests: 5, cycles: 1, load: LoadMode.Batch, batch: 2);

        var report = await runner.RunAsync(options, TestCancellation.Token);

        Assert.Equal(5, report.TotalRequests);
        await _httpClient.Received(5).SendAsync(
            Arg.Any<StressTestOptions>(),
            Arg.Any<ResolvedHttpRequest>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_UseCorrectPayloadRotation_When_Batch_PartialFinalWave()
    {
        ConfigureMultiplePayloads(["\"a\"", "\"b\"", "\"c\""]);
        var runner = CreateRunner();
        var options = CreateOptions(requests: 7, cycles: 1, load: LoadMode.Batch, batch: 3);

        await runner.RunAsync(options, TestCancellation.Token);

        await AssertPayloadSequenceAsync(["\"a\"", "\"b\"", "\"c\"", "\"a\"", "\"b\"", "\"c\"", "\"a\""]);
    }

    [Fact]
    public async Task Should_InvokeExpectedDelay_When_Batch_IntervalBetweenWaveStart()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();
        var options = CreateOptions(requests: 6, cycles: 1, intervalMs: 3000, load: LoadMode.Batch, batch: 2);

        await runner.RunAsync(options, TestCancellation.Token);

        Assert.Equal(2, _timeProvider.Delays.Count);
        AssertApproximateDelay(TimeSpan.FromMilliseconds(3000), _timeProvider.Delays[0]);
        AssertApproximateDelay(TimeSpan.FromMilliseconds(3000), _timeProvider.Delays[1]);
    }

    [Fact]
    public async Task Should_NeverDelayBeforeSend_When_Batch_FirstWaveInSession()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();
        var options = CreateOptions(requests: 3, cycles: 1, intervalMs: 5000, load: LoadMode.Batch, batch: 3);

        await runner.RunAsync(options, TestCancellation.Token);

        Assert.Empty(_timeProvider.Delays);
    }

    [Fact]
    public async Task Should_SkipWaitWhenLatencyExceedInterval_When_Batch_SlowWave()
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result("{}"));

        _httpClient.SendAsync(
                Arg.Any<StressTestOptions>(),
                Arg.Any<ResolvedHttpRequest>(),
                Arg.Any<int>(),
                Arg.Is<int>(n => n == 1),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new RequestOutcome(1, 1, true, false, 200, TimeSpan.FromSeconds(2), null)));

        _httpClient.SendAsync(
                Arg.Any<StressTestOptions>(),
                Arg.Any<ResolvedHttpRequest>(),
                Arg.Any<int>(),
                Arg.Is<int>(n => n == 2),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new RequestOutcome(1, 2, true, false, 200, TimeSpan.Zero, null)));

        var runner = CreateRunner();
        var options = CreateOptions(requests: 2, cycles: 1, intervalMs: 1000, load: LoadMode.Batch, batch: 1);

        await runner.RunAsync(options, TestCancellation.Token);

        Assert.Empty(_timeProvider.Delays);
    }

    [Fact]
    public async Task Should_WaitIntervalBetweenLastWaveAndNextCycleFirstWave_When_Batch_MultipleCycles()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();
        var options = CreateOptions(requests: 1, cycles: 2, intervalMs: 5000, load: LoadMode.Batch, batch: 1);

        await runner.RunAsync(options, TestCancellation.Token);

        Assert.Single(_timeProvider.Delays);
        AssertApproximateDelay(TimeSpan.FromMilliseconds(5000), _timeProvider.Delays[0]);
    }

    [Fact]
    public async Task Should_NoDelayBetweenWaves_When_Batch_ZeroInterval()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();
        var options = CreateOptions(requests: 6, cycles: 1, intervalMs: 0, load: LoadMode.Batch, batch: 2);

        await runner.RunAsync(options, TestCancellation.Token);

        Assert.Empty(_timeProvider.Delays);
    }

    [Fact]
    public async Task Should_ReturnEmptyReport_When_Batch_CancelledBeforeFirstWave()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var report = await runner.RunAsync(CreateOptions(requests: 3, load: LoadMode.Batch, batch: 3), cts.Token);

        Assert.Empty(report.Outcomes);
        Assert.True(report.WasCancelled);
        await _httpClient.DidNotReceive().SendAsync(
            Arg.Any<StressTestOptions>(),
            Arg.Any<ResolvedHttpRequest>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_StopSchedulingRemainingWaves_When_Batch_CancelledMidCycle()
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result("{}"));

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestCancellation.Token);
        var cancellingTimeProvider = new CancellingAfterFirstDelayTimeProvider(cts);

        ConfigureSuccessfulRequestForAnyPayload();

        var runner = CreateRunner(cancellingTimeProvider);
        var options = CreateOptions(requests: 6, cycles: 1, load: LoadMode.Batch, batch: 2);

        var report = await runner.RunAsync(options, cts.Token);

        Assert.Equal(4, report.TotalRequests);
        Assert.True(report.WasCancelled);
    }

    [Fact]
    public async Task Should_IncludeAllInReport_When_Batch_MixedOutcomes()
    {
        ConfigureSuccessfulRequest();
        _httpClient.SendAsync(
                Arg.Any<StressTestOptions>(),
                Arg.Any<ResolvedHttpRequest>(),
                Arg.Any<int>(),
                Arg.Is<int>(n => n == 2),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new RequestOutcome(1, 2, false, false, 500, TimeSpan.Zero, "fail")));

        var runner = CreateRunner();
        var report = await runner.RunAsync(CreateOptions(requests: 2, cycles: 1, load: LoadMode.Batch, batch: 2), TestCancellation.Token);

        Assert.Equal(2, report.TotalRequests);
        Assert.Equal(1, report.SucceededCount);
        Assert.Equal(1, report.FailedCount);
    }

    [Fact]
    public async Task Should_PassSessionIndexToReporter_When_Batch_VerboseFull()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();
        var options = CreateOptions(requests: 3, cycles: 2, verbose: VerboseMode.Full, load: LoadMode.Batch, batch: 3);

        await runner.RunAsync(options, TestCancellation.Token);

        _reporter.Received().WriteVerboseRequest(
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<string?>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<RequestOutcome>());
    }

    [Fact]
    public async Task Should_StillWriteCycleSummary_When_Batch()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();

        await runner.RunAsync(CreateOptions(requests: 4, cycles: 2, load: LoadMode.Batch, batch: 2), TestCancellation.Token);

        _reporter.Received(2).WriteCycleSummary(
            Arg.Any<int>(),
            2,
            Arg.Any<IReadOnlyList<RequestOutcome>>(),
            Arg.Any<TimeSpan>(),
            LoadMode.Batch,
            Arg.Any<int>());
    }

    [Fact]
    public async Task Should_ThrowArgumentException_When_Batch_InvalidOptions()
    {
        var runner = CreateRunner();
        var options = CreateOptions(requests: 5, load: LoadMode.Batch, batch: 10);

        var exception = await Assert.ThrowsAsync<ArgumentException>(
            () => runner.RunAsync(options, TestCancellation.Token));

        Assert.Contains("Batch size", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Should_NoCycleGapDelay_When_GentlePacing_SingleCycleWithCycleInterval()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();
        var options = CreateOptions(requests: 1, cycles: 1, cycleIntervalMs: 5000);

        await runner.RunAsync(options, TestCancellation.Token);

        Assert.Empty(_timeProvider.Delays);
    }

    [Fact]
    public async Task Should_WaitOnceBetweenCycles_When_GentlePacing_TwoCyclesWithCycleIntervalOnly()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();
        var options = CreateOptions(requests: 1, cycles: 2, cycleIntervalMs: 5000);

        await runner.RunAsync(options, TestCancellation.Token);

        Assert.Single(_timeProvider.Delays);
        AssertApproximateDelay(TimeSpan.FromMilliseconds(5000), _timeProvider.Delays[0]);
    }

    [Fact]
    public async Task Should_WaitBetweenEachCycle_When_GentlePacing_ThreeCyclesWithCycleIntervalOnly()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();
        var options = CreateOptions(requests: 1, cycles: 3, cycleIntervalMs: 5000);

        await runner.RunAsync(options, TestCancellation.Token);

        Assert.Equal(2, _timeProvider.Delays.Count);
        Assert.All(_timeProvider.Delays, delay => AssertApproximateDelay(TimeSpan.FromMilliseconds(5000), delay));
    }

    [Fact]
    public async Task Should_CycleIntervalReplaceIntervalAtBoundary_When_GentlePacing()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();
        var options = CreateOptions(requests: 1, cycles: 2, intervalMs: 5000, cycleIntervalMs: 5000);

        await runner.RunAsync(options, TestCancellation.Token);

        Assert.Single(_timeProvider.Delays);
        AssertApproximateDelay(TimeSpan.FromMilliseconds(5000), _timeProvider.Delays[0]);
    }

    [Fact]
    public async Task Should_CycleIntervalStartNextCycleImmediately_When_GentlePacing()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();
        var options = CreateOptions(requests: 2, cycles: 2, intervalMs: 1000, cycleIntervalMs: 5000);

        await runner.RunAsync(options, TestCancellation.Token);

        Assert.Equal(3, _timeProvider.Delays.Count);
        AssertApproximateDelay(TimeSpan.FromMilliseconds(1000), _timeProvider.Delays[0]);
        AssertApproximateDelay(TimeSpan.FromMilliseconds(5000), _timeProvider.Delays[1]);
        AssertApproximateDelay(TimeSpan.FromMilliseconds(1000), _timeProvider.Delays[2]);
    }

    [Fact]
    public async Task Should_StopBeforeNextCycle_When_GentlePacing_CancelledDuringCycleGap()
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result("{}"));

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestCancellation.Token);
        var cancellingTimeProvider = new CancellingAfterFirstDelayTimeProvider(cts);

        ConfigureSuccessfulRequestForAnyPayload();

        var runner = CreateRunner(cancellingTimeProvider);
        var options = CreateOptions(requests: 1, cycles: 2, cycleIntervalMs: 5000);

        var report = await runner.RunAsync(options, cts.Token);

        Assert.Equal(1, report.TotalRequests);
        Assert.True(report.WasCancelled);
        await _httpClient.Received(1).SendAsync(
            Arg.Any<StressTestOptions>(),
            Arg.Any<ResolvedHttpRequest>(),
            Arg.Is<int>(cycle => cycle == 1),
            Arg.Any<int>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_NotWaitForCycleGap_When_GentlePacing_CancelledMidCycle()
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result("{}"));

        _httpClient.SendAsync(
                Arg.Any<StressTestOptions>(),
                Arg.Any<ResolvedHttpRequest>(),
                Arg.Any<int>(),
                Arg.Is<int>(n => n == 1),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new RequestOutcome(1, 1, true, false, 200, TimeSpan.Zero, null)));

        _httpClient.SendAsync(
                Arg.Any<StressTestOptions>(),
                Arg.Any<ResolvedHttpRequest>(),
                Arg.Any<int>(),
                Arg.Is<int>(n => n == 2),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new RequestOutcome(1, 2, false, true, null, TimeSpan.Zero, "cancelled")));

        var runner = CreateRunner();
        var options = CreateOptions(requests: 3, cycles: 2, cycleIntervalMs: 5000);

        var report = await runner.RunAsync(options, TestCancellation.Token);

        Assert.Equal(2, report.TotalRequests);
        Assert.True(report.WasCancelled);
        Assert.Single(_timeProvider.Delays);
        AssertApproximateDelay(TimeSpan.FromMilliseconds(1000), _timeProvider.Delays[0]);
    }

    [Fact]
    public async Task Should_ResetAtNextCycle_When_GentlePacing_CycleIntervalWithMultiplePayloads()
    {
        ConfigureMultiplePayloads(["\"a\"", "\"b\"", "\"c\""]);
        var runner = CreateRunner();
        var options = CreateOptions(requests: 4, cycles: 2, cycleIntervalMs: 1000);

        await runner.RunAsync(options, TestCancellation.Token);

        await AssertPayloadSequenceAsync(["\"a\"", "\"b\"", "\"c\"", "\"a\"", "\"a\"", "\"b\"", "\"c\"", "\"a\""]);
        AssertApproximateDelay(TimeSpan.FromMilliseconds(1000), _timeProvider.Delays[3]);
    }

    [Fact]
    public async Task Should_WaitOnceBetweenCycles_When_Batch_TwoCyclesWithCycleIntervalOnly()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();
        var options = CreateOptions(requests: 1, cycles: 2, load: LoadMode.Batch, batch: 1, cycleIntervalMs: 5000);

        await runner.RunAsync(options, TestCancellation.Token);

        Assert.Single(_timeProvider.Delays);
        AssertApproximateDelay(TimeSpan.FromMilliseconds(5000), _timeProvider.Delays[0]);
    }

    [Fact]
    public async Task Should_WaitBetweenCycles_When_Batch_PartialFinalWaveWithCycleInterval()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();
        var options = CreateOptions(requests: 7, cycles: 2, load: LoadMode.Batch, batch: 3, cycleIntervalMs: 5000);

        await runner.RunAsync(options, TestCancellation.Token);

        Assert.Equal(5, _timeProvider.Delays.Count);
        AssertApproximateDelay(TimeSpan.FromMilliseconds(5000), _timeProvider.Delays[2]);
    }

    [Fact]
    public async Task Should_CycleIntervalReplaceIntervalAtBoundary_When_Batch()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();
        var options = CreateOptions(requests: 1, cycles: 2, intervalMs: 5000, load: LoadMode.Batch, batch: 1, cycleIntervalMs: 5000);

        await runner.RunAsync(options, TestCancellation.Token);

        Assert.Single(_timeProvider.Delays);
        AssertApproximateDelay(TimeSpan.FromMilliseconds(5000), _timeProvider.Delays[0]);
    }

    [Fact]
    public async Task Should_StopBeforeNextCycle_When_Batch_CancelledDuringCycleGap()
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result("{}"));

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestCancellation.Token);
        var cancellingTimeProvider = new CancellingAfterFirstDelayTimeProvider(cts);

        ConfigureSuccessfulRequestForAnyPayload();

        var runner = CreateRunner(cancellingTimeProvider);
        var options = CreateOptions(requests: 1, cycles: 2, load: LoadMode.Batch, batch: 1, cycleIntervalMs: 5000);

        var report = await runner.RunAsync(options, cts.Token);

        Assert.Equal(1, report.TotalRequests);
        Assert.True(report.WasCancelled);
    }

    [Fact]
    public async Task Should_InsertGapInSchedule_When_FixedRate_TwoCyclesWithCycleInterval()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();
        var options = CreateOptions(requests: 2, cycles: 2, intervalMs: 1000, load: LoadMode.FixedRate, cycleIntervalMs: 5000);

        await runner.RunAsync(options, TestCancellation.Token);

        Assert.Equal(3, _timeProvider.Delays.Count);
        AssertApproximateDelay(TimeSpan.FromMilliseconds(1000), _timeProvider.Delays[0]);
        AssertApproximateDelay(TimeSpan.FromMilliseconds(6000), _timeProvider.Delays[1]);
        AssertApproximateDelay(TimeSpan.FromMilliseconds(1000), _timeProvider.Delays[2]);
    }

    [Fact]
    public async Task Should_InsertGapBetweenEachCycle_When_FixedRate_ThreeCyclesWithCycleInterval()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();
        var options = CreateOptions(requests: 1, cycles: 3, intervalMs: 1000, load: LoadMode.FixedRate, cycleIntervalMs: 5000);

        await runner.RunAsync(options, TestCancellation.Token);

        Assert.Equal(2, _timeProvider.Delays.Count);
        Assert.All(_timeProvider.Delays, delay => AssertApproximateDelay(TimeSpan.FromMilliseconds(6000), delay));
    }

    [Fact]
    public async Task Should_StopBeforeNextCycle_When_FixedRate_CancelledDuringCycleGap()
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result("{}"));

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestCancellation.Token);
        var cancellingTimeProvider = new CancellingAfterFirstDelayTimeProvider(cts);

        ConfigureSuccessfulRequestForAnyPayload();

        var runner = CreateRunner(cancellingTimeProvider);
        var options = CreateOptions(requests: 1, cycles: 2, load: LoadMode.FixedRate, cycleIntervalMs: 5000);

        var report = await runner.RunAsync(options, cts.Token);

        Assert.Equal(2, report.TotalRequests);
        Assert.True(report.WasCancelled);
    }

    [Fact]
    public async Task Should_RouteByLoadSwitch_When_Batch()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();

        var report = await runner.RunAsync(CreateOptions(load: LoadMode.Batch, batch: 1), TestCancellation.Token);

        Assert.Equal(1, report.TotalRequests);
    }

    private void ConfigureSuccessfulRequest()
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result("{}"));

        ConfigureSuccessfulRequestForAnyPayload();
    }

    private void ConfigureSuccessfulRequestForAnyPayload()
    {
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
                return Task.FromResult(new RequestOutcome(cycleNumber, requestNumber, true, false, 200, TimeSpan.Zero, null));
            });
    }

    private void ConfigureMultiplePayloads(string[] payloads)
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result(payloads));

        ConfigureSuccessfulRequestForAnyPayload();
    }

    private async Task AssertPayloadSequenceAsync(string[] expectedPayloads)
    {
        var receivedCalls = _httpClient.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(IHttpStressTestClient.SendAsync))
            .Select(call => (call.GetArguments()[1] as ResolvedHttpRequest)?.Body)
            .ToList();

        Assert.Equal(expectedPayloads.Length, receivedCalls.Count);
        for (var i = 0; i < expectedPayloads.Length; i++)
        {
            Assert.Equal(expectedPayloads[i], receivedCalls[i]);
        }

        await Task.CompletedTask;
    }

    private StressTestRunner CreateRunner(
        TimeProvider? timeProvider = null,
        IRequestTemplateRenderer? templateRenderer = null,
        IUuidGenerator? uuidGenerator = null) =>
        new(
            _payloadReader,
            _httpClient,
            _reporter,
            timeProvider ?? _timeProvider,
            new StressTestTemplatePreparer(),
            templateRenderer ?? new RequestTemplateRenderer(),
            uuidGenerator ?? new RandomUuidGenerator(),
            new FakeEnvironmentVariableReader());

    private StressTestRunner CreateRunnerWithEnvironment(
        FakeEnvironmentVariableReader environment,
        TimeProvider? timeProvider = null,
        IRequestTemplateRenderer? templateRenderer = null,
        IUuidGenerator? uuidGenerator = null) =>
        new(
            _payloadReader,
            _httpClient,
            _reporter,
            timeProvider ?? _timeProvider,
            new StressTestTemplatePreparer(),
            templateRenderer ?? new RequestTemplateRenderer(),
            uuidGenerator ?? new RandomUuidGenerator(),
            environment);

    [Fact]
    public async Task Should_SetWasCancelled_When_CancelledDuringDurationMode()
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result("{}"));

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestCancellation.Token);
        var cancellingTimeProvider = new CancellingOnNthDelayTimeProvider(cts, cancelOnDelayNumber: 1);

        ConfigureSuccessfulRequestForAnyPayload();

        var runner = CreateRunner(cancellingTimeProvider);
        var options = CreateOptions(requests: 3, cycles: 1, duration: TimeSpan.FromHours(1));

        var report = await runner.RunAsync(options, cts.Token);

        Assert.Equal(1, report.TotalRequests);
        Assert.True(report.WasCancelled);
        await _httpClient.Received(1).SendAsync(
            Arg.Any<StressTestOptions>(),
            Arg.Any<ResolvedHttpRequest>(),
            Arg.Is<int>(cycle => cycle == 1),
            Arg.Any<int>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_SetWasCancelled_When_GentlePacing_CancelledDuringPacingWait()
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result("{}"));

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestCancellation.Token);
        var cancellingTimeProvider = new CancellingOnNthDelayTimeProvider(cts, cancelOnDelayNumber: 1);

        ConfigureSuccessfulRequestForAnyPayload();

        var runner = CreateRunner(cancellingTimeProvider);
        var options = CreateOptions(requests: 3, cycles: 1);

        var report = await runner.RunAsync(options, cts.Token);

        Assert.Equal(1, report.TotalRequests);
        Assert.True(report.WasCancelled);
    }

    [Fact]
    public async Task Should_AwaitInFlightRequest_When_FixedRate_CancelledDuringPacingWait()
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result("{}"));

        var releaseFirst = new TaskCompletionSource<RequestOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);

        _httpClient.SendAsync(
                Arg.Any<StressTestOptions>(),
                Arg.Any<ResolvedHttpRequest>(),
                Arg.Any<int>(),
                Arg.Is<int>(n => n == 1),
                Arg.Any<CancellationToken>())
            .Returns(releaseFirst.Task);

        _httpClient.SendAsync(
                Arg.Any<StressTestOptions>(),
                Arg.Any<ResolvedHttpRequest>(),
                Arg.Any<int>(),
                Arg.Is<int>(n => n == 2),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new RequestOutcome(1, 2, true, false, 200, TimeSpan.Zero, null)));

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestCancellation.Token);
        var cancellingTimeProvider = new CancellingOnNthDelayTimeProvider(cts, cancelOnDelayNumber: 1);

        var runner = CreateRunner(cancellingTimeProvider);
        var options = CreateOptions(requests: 2, cycles: 1, load: LoadMode.FixedRate);

        var runTask = runner.RunAsync(options, cts.Token);

        releaseFirst.SetResult(new RequestOutcome(1, 1, true, false, 200, TimeSpan.Zero, null));

        var report = await runTask;

        Assert.True(report.WasCancelled);
        Assert.Equal(1, report.TotalRequests);
        await _httpClient.Received(1).SendAsync(
            Arg.Any<StressTestOptions>(),
            Arg.Any<ResolvedHttpRequest>(),
            Arg.Any<int>(),
            Arg.Is<int>(n => n == 1),
            Arg.Any<CancellationToken>());
        await _httpClient.DidNotReceive().SendAsync(
            Arg.Any<StressTestOptions>(),
            Arg.Any<ResolvedHttpRequest>(),
            Arg.Any<int>(),
            Arg.Is<int>(n => n == 2),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_SetWasCancelled_When_Batch_CancelledDuringWaveWait()
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result("{}"));

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestCancellation.Token);
        var cancellingTimeProvider = new CancellingOnNthDelayTimeProvider(cts, cancelOnDelayNumber: 1);

        ConfigureSuccessfulRequestForAnyPayload();

        var runner = CreateRunner(cancellingTimeProvider);
        var options = CreateOptions(requests: 4, cycles: 1, load: LoadMode.Batch, batch: 2, intervalMs: 1000);

        var report = await runner.RunAsync(options, cts.Token);

        Assert.Equal(2, report.TotalRequests);
        Assert.True(report.WasCancelled);
    }

    [Fact]
    public async Task Should_SetWasCancelled_When_GentlePacing_CancelledDuringCycleIntervalWait()
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result("{}"));

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestCancellation.Token);
        var cancellingTimeProvider = new CancellingOnNthDelayTimeProvider(cts, cancelOnDelayNumber: 1);

        ConfigureSuccessfulRequestForAnyPayload();

        var runner = CreateRunner(cancellingTimeProvider);
        var options = CreateOptions(requests: 1, cycles: 2, cycleIntervalMs: 5000);

        var report = await runner.RunAsync(options, cts.Token);

        Assert.Equal(1, report.TotalRequests);
        Assert.True(report.WasCancelled);
    }

    [Fact]
    public async Task Should_RunMultipleCycles_When_DurationNotYetElapsed()
    {
        ConfigureSuccessfulRequest();
        var advancingTime = new AdvancingTimeProvider();
        var runner = CreateRunner(advancingTime);
        var options = CreateOptions(requests: 1, cycles: 1, cycleIntervalMs: 1000, duration: TimeSpan.FromSeconds(5));

        var report = await runner.RunAsync(options, TestCancellation.Token);

        Assert.Equal(5, report.TotalRequests);
    }

    [Fact]
    public async Task Should_StopAfterCycleBoundary_When_DurationElapsed()
    {
        ConfigureSuccessfulRequest();
        var advancingTime = new AdvancingTimeProvider();
        var runner = CreateRunner(advancingTime);
        var options = CreateOptions(requests: 1, cycles: 1, cycleIntervalMs: 2000, duration: TimeSpan.FromSeconds(3));

        var report = await runner.RunAsync(options, TestCancellation.Token);

        Assert.Equal(2, report.TotalRequests);
    }

    [Fact]
    public async Task Should_RunOneCycle_When_DurationLongerThanOneCycle()
    {
        ConfigureSuccessfulRequest();
        var advancingTime = new AdvancingTimeProvider();
        var runner = CreateRunner(advancingTime);
        var options = CreateOptions(requests: 2, cycles: 1, intervalMs: 1000, cycleIntervalMs: 5000, duration: TimeSpan.FromMilliseconds(1));

        var report = await runner.RunAsync(options, TestCancellation.Token);

        Assert.Equal(2, report.TotalRequests);
    }

    [Fact]
    public async Task Should_WorkInDurationMode_When_FixedRate()
    {
        ConfigureSuccessfulRequest();
        var advancingTime = new AdvancingTimeProvider();
        var runner = CreateRunner(advancingTime);
        var options = CreateOptions(requests: 1, cycles: 1, intervalMs: 1000, load: LoadMode.FixedRate, cycleIntervalMs: 1000, duration: TimeSpan.FromSeconds(3));

        var report = await runner.RunAsync(options, TestCancellation.Token);

        Assert.Equal(2, report.TotalRequests);
    }

    [Fact]
    public async Task Should_WorkInDurationMode_When_Batch()
    {
        ConfigureSuccessfulRequest();
        var advancingTime = new AdvancingTimeProvider();
        var runner = CreateRunner(advancingTime);
        var options = CreateOptions(requests: 2, cycles: 1, intervalMs: 0, load: LoadMode.Batch, batch: 2, cycleIntervalMs: 1000, duration: TimeSpan.FromSeconds(3));

        var report = await runner.RunAsync(options, TestCancellation.Token);

        Assert.Equal(6, report.TotalRequests);
    }

    [Fact]
    public async Task Should_WriteProgressNotCycleSummary_When_ProgressEnabled()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();

        await runner.RunAsync(CreateOptions(requests: 2, cycles: 2, progress: true), TestCancellation.Token);

        _reporter.DidNotReceive().WriteCycleSummary(
            Arg.Any<int>(),
            Arg.Any<int?>(),
            Arg.Any<IReadOnlyList<RequestOutcome>>(),
            Arg.Any<TimeSpan>(),
            Arg.Any<LoadMode>(),
            Arg.Any<int>());
        _reporter.Received(2).WriteProgress(Arg.Any<SessionProgressSnapshot>());
    }

    [Fact]
    public async Task Should_NotWriteProgress_When_VerboseFailures()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();

        await runner.RunAsync(CreateOptions(requests: 2, cycles: 2, progress: true, verbose: VerboseMode.Failures), TestCancellation.Token);

        _reporter.DidNotReceive().WriteProgress(Arg.Any<SessionProgressSnapshot>());
        _reporter.Received(2).WriteCycleSummary(
            Arg.Any<int>(),
            2,
            Arg.Any<IReadOnlyList<RequestOutcome>>(),
            Arg.Any<TimeSpan>(),
            Arg.Any<LoadMode>(),
            Arg.Any<int>());
    }

    [Fact]
    public async Task Should_WriteProgressWithElapsed_When_DurationMode()
    {
        ConfigureSuccessfulRequest();
        var advancingTime = new AdvancingTimeProvider();
        var runner = CreateRunner(advancingTime);
        var options = CreateOptions(requests: 1, cycles: 1, cycleIntervalMs: 1000, duration: TimeSpan.FromSeconds(5), progress: true);

        await runner.RunAsync(options, TestCancellation.Token);

        _reporter.Received().WriteProgress(Arg.Is<SessionProgressSnapshot>(snapshot =>
            snapshot.TotalDuration == TimeSpan.FromSeconds(5)
            && snapshot.Elapsed != null
            && snapshot.TotalRequests == null));
    }

    [Fact]
    public async Task Should_WriteProgressInFixedRate_When_ProgressEnabled()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();

        await runner.RunAsync(CreateOptions(requests: 2, cycles: 2, load: LoadMode.FixedRate, progress: true), TestCancellation.Token);

        _reporter.DidNotReceive().WriteCycleSummary(
            Arg.Any<int>(),
            Arg.Any<int?>(),
            Arg.Any<IReadOnlyList<RequestOutcome>>(),
            Arg.Any<TimeSpan>(),
            Arg.Any<LoadMode>(),
            Arg.Any<int>());
        _reporter.Received(2).WriteProgress(Arg.Any<SessionProgressSnapshot>());
    }

    [Theory]
    [InlineData(LoadMode.GentlePacing, 1)]
    [InlineData(LoadMode.FixedRate, 1)]
    [InlineData(LoadMode.Batch, 2)]
    public async Task Should_WriteAccurateProgressCounts_When_MultipleCycles(LoadMode load, int batch)
    {
        ConfigureSuccessfulRequest();
        var snapshots = new List<SessionProgressSnapshot>();
        _reporter.When(r => r.WriteProgress(Arg.Any<SessionProgressSnapshot>()))
            .Do(call => snapshots.Add(call.Arg<SessionProgressSnapshot>()));

        var runner = CreateRunner();
        const int requestsPerCycle = 2;
        const int cycles = 3;
        await runner.RunAsync(
            CreateOptions(
                requests: requestsPerCycle,
                cycles: cycles,
                intervalMs: 1,
                load: load,
                batch: batch,
                progress: true),
            TestCancellation.Token);

        Assert.Equal(cycles, snapshots.Count);
        for (var cycle = 1; cycle <= cycles; cycle++)
        {
            var snapshot = snapshots[cycle - 1];
            var completed = cycle * requestsPerCycle;
            Assert.Equal(completed, snapshot.CompletedRequests);
            Assert.Equal(completed, snapshot.Succeeded);
            Assert.Equal(0, snapshot.Failed);
            Assert.Equal(0, snapshot.Cancelled);
            Assert.Equal(cycle, snapshot.CycleNumber);
            Assert.Equal(requestsPerCycle * cycles, snapshot.TotalRequests);

            if (load == LoadMode.Batch)
            {
                var wavesPerCycle = ThroughputCalculator.CountCompletedWavesInCycle(requestsPerCycle, batch);
                Assert.Equal(cycle * wavesPerCycle, snapshot.CompletedWaves);
            }
            else
            {
                Assert.Equal(0, snapshot.CompletedWaves);
            }
        }
    }

    [Fact]
    public async Task Should_RunWarmupBeforeMeasured_When_WarmupConfigured()
    {
        ConfigureSuccessfulRequest();
        var advancingTime = new AdvancingTimeProvider();
        var runner = CreateRunner(advancingTime);
        var options = CreateOptions(requests: 1, cycles: 2, intervalMs: 1, cycleIntervalMs: 1000)
            with
        { Warmup = TimeSpan.FromSeconds(3) };

        var report = await runner.RunAsync(options, TestCancellation.Token);

        Assert.Equal(2, report.TotalRequests);
        Assert.NotNull(report.WarmupSummary);
        Assert.Equal(3, report.WarmupSummary.TotalRequests);
        await _httpClient.Received(5).SendAsync(
            Arg.Any<StressTestOptions>(),
            Arg.Any<ResolvedHttpRequest>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_NotSendWarmupTraffic_When_DryRunEnabled()
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result("{\"ok\":true}"));
        var runner = CreateRunner();
        var options = CreateOptions(dryRun: true) with { Warmup = TimeSpan.FromSeconds(30) };

        await runner.RunAsync(options, TestCancellation.Token);

        await _httpClient.DidNotReceive().SendAsync(
            Arg.Any<StressTestOptions>(),
            Arg.Any<ResolvedHttpRequest>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<CancellationToken>());
        _reporter.DidNotReceive().WriteWarmupStart(Arg.Any<StressTestOptions>());
        _reporter.Received(1).WriteDryRunPlan(
            Arg.Is<StressTestOptions>(o => o.Warmup == TimeSpan.FromSeconds(30)),
            1,
            Arg.Any<TemplateReferenceSummary>());
    }

    [Fact]
    public async Task Should_NotWriteProgressDuringWarmup_When_ProgressEnabled()
    {
        ConfigureSuccessfulRequest();
        var sessionStarted = false;
        var progressBeforeSessionStart = false;
        _reporter.When(r => r.WriteSessionStart(Arg.Any<StressTestOptions>()))
            .Do(_ => sessionStarted = true);
        _reporter.When(r => r.WriteProgress(Arg.Any<SessionProgressSnapshot>()))
            .Do(_ =>
            {
                if (!sessionStarted)
                {
                    progressBeforeSessionStart = true;
                }
            });

        var advancingTime = new AdvancingTimeProvider();
        var runner = CreateRunner(advancingTime);
        var options = CreateOptions(requests: 1, cycles: 1, intervalMs: 1000, cycleIntervalMs: 1000, progress: true)
            with
        { Warmup = TimeSpan.FromSeconds(2) };

        await runner.RunAsync(options, TestCancellation.Token);

        Assert.False(progressBeforeSessionStart);
        _reporter.Received().WriteWarmupStart(Arg.Any<StressTestOptions>());
        _reporter.Received().WriteSessionStart(Arg.Any<StressTestOptions>());
    }

    [Fact]
    public async Task Should_ReturnCancelledWithoutMeasured_When_CancelledDuringWarmup()
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result("{}"));

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestCancellation.Token);
        var cancellingTimeProvider = new CancellingOnNthDelayTimeProvider(cts, cancelOnDelayNumber: 1);

        ConfigureSuccessfulRequestForAnyPayload();

        var runner = CreateRunner(cancellingTimeProvider);
        var options = CreateOptions(requests: 3, cycles: 2) with { Warmup = TimeSpan.FromSeconds(30) };

        var report = await runner.RunAsync(options, cts.Token);

        Assert.True(report.WasCancelled);
        Assert.Empty(report.Outcomes);
        Assert.NotNull(report.WarmupSummary);
        _reporter.DidNotReceive().WriteSessionStart(Arg.Any<StressTestOptions>());
    }

    [Fact]
    public async Task Should_StopWarmupAfterCycleBoundary_When_WarmupDurationElapsed()
    {
        ConfigureSuccessfulRequest();
        var advancingTime = new AdvancingTimeProvider();
        var runner = CreateRunner(advancingTime);
        var options = CreateOptions(requests: 1, cycles: 1, cycleIntervalMs: 2000)
            with
        { Warmup = TimeSpan.FromSeconds(3) };

        var report = await runner.RunAsync(options, TestCancellation.Token);

        Assert.Equal(2, report.WarmupSummary!.TotalRequests);
        Assert.Equal(1, report.TotalRequests);
    }

    [Fact]
    public async Task Should_WorkInWarmup_When_FixedRate()
    {
        ConfigureSuccessfulRequest();
        var advancingTime = new AdvancingTimeProvider();
        var runner = CreateRunner(advancingTime);
        var options = CreateOptions(requests: 1, cycles: 1, intervalMs: 1000, load: LoadMode.FixedRate, cycleIntervalMs: 1000)
            with
        { Warmup = TimeSpan.FromSeconds(3) };

        var report = await runner.RunAsync(options, TestCancellation.Token);

        Assert.Equal(2, report.WarmupSummary!.TotalRequests);
        Assert.Equal(1, report.TotalRequests);
    }

    [Fact]
    public async Task Should_WorkInWarmup_When_Batch()
    {
        ConfigureSuccessfulRequest();
        var advancingTime = new AdvancingTimeProvider();
        var runner = CreateRunner(advancingTime);
        var options = CreateOptions(requests: 2, cycles: 1, intervalMs: 0, load: LoadMode.Batch, batch: 2, cycleIntervalMs: 1000)
            with
        { Warmup = TimeSpan.FromSeconds(3) };

        var report = await runner.RunAsync(options, TestCancellation.Token);

        Assert.Equal(6, report.WarmupSummary!.TotalRequests);
        Assert.Equal(2, report.TotalRequests);
    }

    [Fact]
    public async Task Should_NotWriteCycleSummaryDuringWarmup_When_WarmupConfigured()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();
        var options = CreateOptions(cycles: 1) with { Warmup = TimeSpan.FromSeconds(1) };

        await runner.RunAsync(options, TestCancellation.Token);

        _reporter.Received(1).WriteWarmupStart(Arg.Any<StressTestOptions>());
        _reporter.Received(1).WriteWarmupComplete(Arg.Any<WarmupPhaseSummary>());
    }

    [Fact]
    public async Task Should_WorkWithDurationSession_When_WarmupConfigured()
    {
        ConfigureSuccessfulRequest();
        var advancingTime = new AdvancingTimeProvider();
        var runner = CreateRunner(advancingTime);
        var options = CreateOptions(requests: 1, cycles: 1, cycleIntervalMs: 1000, duration: TimeSpan.FromSeconds(2))
            with
        { Warmup = TimeSpan.FromSeconds(2) };

        var report = await runner.RunAsync(options, TestCancellation.Token);

        Assert.NotNull(report.WarmupSummary);
        Assert.Equal(2, report.TotalRequests);
    }

    [Fact]
    public async Task Should_WriteDryRunPlanAndSkipHttp_When_DryRunEnabled()
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result("{\"ok\":true}"));
        var runner = CreateRunner();

        await runner.RunAsync(CreateOptions(dryRun: true), TestCancellation.Token);

        _reporter.Received(1).WriteDryRunPlan(
            Arg.Is<StressTestOptions>(o => o.DryRun),
            1,
            Arg.Any<TemplateReferenceSummary>());
        await _httpClient.DidNotReceive().SendAsync(
            Arg.Any<StressTestOptions>(),
            Arg.Any<ResolvedHttpRequest>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_NotWriteSessionStartOrComplete_When_DryRunEnabled()
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result("{\"ok\":true}"));
        var runner = CreateRunner();

        await runner.RunAsync(CreateOptions(dryRun: true), TestCancellation.Token);

        _reporter.DidNotReceive().WriteSessionStart(Arg.Any<StressTestOptions>());
        _reporter.DidNotReceive().WriteSessionComplete(Arg.Any<SessionReport>());
    }

    [Fact]
    public async Task Should_ThrowArgumentException_When_DryRunAndInvalidOptions()
    {
        var runner = CreateRunner();

        var exception = await Assert.ThrowsAsync<ArgumentException>(
            () => runner.RunAsync(CreateOptions(cycles: 0, dryRun: true), TestCancellation.Token));

        Assert.Contains("Cycles", exception.Message, StringComparison.OrdinalIgnoreCase);
        await _payloadReader.DidNotReceive().ReadAsync(
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_PropagatePayloadError_When_DryRunAndMissingPayload()
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns<Task<JsonPayloadReadResult>>(_ => throw new FileNotFoundException("Payload file not found: missing.json", "missing.json"));

        var runner = CreateRunner();

        await Assert.ThrowsAsync<FileNotFoundException>(
            () => runner.RunAsync(CreateOptions(dryRun: true), TestCancellation.Token));
    }

    [Fact]
    public async Task Should_NotSetMeasuredElapsed_When_DryRunEnabled()
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result("{}"));
        var runner = CreateRunner();

        var report = await runner.RunAsync(CreateOptions(dryRun: true), TestCancellation.Token);

        Assert.Null(report.MeasuredElapsed);
        Assert.Null(report.RequestsPerSecond);
    }

    [Fact]
    public async Task Should_ExcludeWarmupFromMeasuredElapsed_When_WarmupConfigured()
    {
        ConfigureSuccessfulRequest();
        var advancingTime = new AdvancingTimeProvider();
        var runner = CreateRunner(advancingTime);
        var options = CreateOptions(requests: 2, cycles: 1, intervalMs: 1000)
            with
        { Warmup = TimeSpan.FromSeconds(5) };

        var report = await runner.RunAsync(options, TestCancellation.Token);

        Assert.Equal(TimeSpan.FromSeconds(1), report.MeasuredElapsed);
    }

    [Fact]
    public async Task Should_IncludeCycleGapInMeasuredElapsed_When_CycleIntervalSet()
    {
        ConfigureSuccessfulRequest();
        var runner = CreateRunner();
        var options = CreateOptions(requests: 1, cycles: 2, intervalMs: 1, cycleIntervalMs: 5000);

        var report = await runner.RunAsync(options, TestCancellation.Token);

        Assert.Equal(TimeSpan.FromSeconds(5), report.MeasuredElapsed);
    }

    [Fact]
    public async Task Should_PassCycleElapsedExcludingGap_When_CycleIntervalSet()
    {
        ConfigureSuccessfulRequest();
        TimeSpan? firstCycleElapsed = null;
        _reporter
            .When(r => r.WriteCycleSummary(
                Arg.Is<int>(c => c == 1),
                Arg.Any<int?>(),
                Arg.Any<IReadOnlyList<RequestOutcome>>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<LoadMode>(),
                Arg.Any<int>()))
            .Do(callInfo => firstCycleElapsed = callInfo.ArgAt<TimeSpan>(3));

        var runner = CreateRunner();
        var options = CreateOptions(requests: 1, cycles: 2, intervalMs: 1, cycleIntervalMs: 5000);

        await runner.RunAsync(options, TestCancellation.Token);

        Assert.NotNull(firstCycleElapsed);
        Assert.True(firstCycleElapsed < TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task Should_NotThrowAndShouldCloseCycleWallEnd_When_FixedRate_CancelledPartialCycleBeforeLastRequest()
    {
        ConfigureSuccessfulRequest();
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestCancellation.Token);
        var cancellingTimeProvider = new CancellingAfterNthDelayTimeProvider(cts, cancelAfterDelayCount: 3);
        TimeSpan? partialCycleElapsed = null;
        _reporter
            .When(r => r.WriteCycleSummary(
                Arg.Is<int>(c => c == 2),
                Arg.Any<int?>(),
                Arg.Any<IReadOnlyList<RequestOutcome>>(),
                Arg.Any<TimeSpan>(),
                LoadMode.FixedRate,
                Arg.Any<int>()))
            .Do(callInfo => partialCycleElapsed = callInfo.ArgAt<TimeSpan>(3));

        var runner = CreateRunner(cancellingTimeProvider);
        var options = CreateOptions(requests: 2, cycles: 2, intervalMs: 1000, cycleIntervalMs: 5000, load: LoadMode.FixedRate);

        var report = await runner.RunAsync(options, cts.Token);

        Assert.True(report.WasCancelled);
        Assert.NotNull(partialCycleElapsed);
        Assert.True(partialCycleElapsed >= TimeSpan.Zero);
    }

    [Fact]
    public async Task Should_PassFixedRateCycleElapsed_When_PacedThroughWhenAll()
    {
        ConfigureSuccessfulRequest();
        TimeSpan? firstCycleElapsed = null;
        _reporter
            .When(r => r.WriteCycleSummary(
                Arg.Is<int>(c => c == 1),
                Arg.Any<int?>(),
                Arg.Any<IReadOnlyList<RequestOutcome>>(),
                Arg.Any<TimeSpan>(),
                LoadMode.FixedRate,
                Arg.Any<int>()))
            .Do(callInfo => firstCycleElapsed = callInfo.ArgAt<TimeSpan>(3));

        var advancingTime = new AdvancingTimeProvider();
        var runner = CreateRunner(advancingTime);
        var options = CreateOptions(requests: 2, cycles: 2, intervalMs: 1000, cycleIntervalMs: 5000, load: LoadMode.FixedRate);

        await runner.RunAsync(options, TestCancellation.Token);

        Assert.NotNull(firstCycleElapsed);
        AssertApproximateDelay(TimeSpan.FromSeconds(1), firstCycleElapsed.Value);
    }

    [Fact]
    public async Task Should_ReportSessionThroughput_When_CancelledMidRun()
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result("{}"));

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestCancellation.Token);
        var cancellingTimeProvider = new CancellingOnNthDelayTimeProvider(cts, cancelOnDelayNumber: 2);

        ConfigureSuccessfulRequestForAnyPayload();

        var runner = CreateRunner(cancellingTimeProvider);
        var options = CreateOptions(requests: 10, cycles: 5, intervalMs: 1000);

        var report = await runner.RunAsync(options, cts.Token);

        Assert.True(report.WasCancelled);
        Assert.Equal(2, report.TotalRequests);
        Assert.NotNull(report.MeasuredElapsed);
        Assert.NotNull(report.RequestsPerSecond);
    }

    private static StressTestOptions CreateOptions(int requests = 1, int cycles = 1, int intervalMs = 1000, VerboseMode verbose = VerboseMode.Off, LoadMode load = LoadMode.GentlePacing, int batch = 1, int cycleIntervalMs = 0, TimeSpan? duration = null, bool progress = false, bool dryRun = false) =>
        new("https://example.com", "payload.json", HttpMethod.Post, requests, TimeSpan.FromMilliseconds(intervalMs), cycles, Verbose: verbose, Load: load, Batch: batch)
        {
            CycleInterval = TimeSpan.FromMilliseconds(cycleIntervalMs),
            Duration = duration,
            Progress = progress,
            DryRun = dryRun
        };

    private static void AssertApproximateDelay(TimeSpan expected, TimeSpan actual)
    {
        var difference = Math.Abs((expected - actual).TotalMilliseconds);
        Assert.True(difference < 50, $"Expected delay near {expected}, but was {actual}.");
    }

    [Fact]
    public async Task Should_SubstituteBuiltInSessionIndex_When_PayloadContainsTemplate()
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result("{\"i\":\"{{sessionIndex}}\"}"));
        ConfigureSuccessfulRequestForAnyPayload();
        var runner = CreateRunner();

        await runner.RunAsync(CreateOptions(requests: 1, cycles: 1), TestCancellation.Token);

        await _httpClient.Received(1).SendAsync(
            Arg.Any<StressTestOptions>(),
            Arg.Is<ResolvedHttpRequest>(r => r.Body == "{\"i\":\"1\"}"),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_CallTemplateRendererWithJsonEscapeForBody_When_SendingRequest()
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result("{\"i\":{{sessionIndex}}}"));
        ConfigureSuccessfulRequestForAnyPayload();
        var templateRenderer = Substitute.For<IRequestTemplateRenderer>();
        templateRenderer.Render(
                Arg.Any<ParsedTemplate>(),
                Arg.Any<RequestTemplateContext>(),
                Arg.Is(false))
            .Returns(call =>
            {
                var template = call.ArgAt<ParsedTemplate>(0);
                var context = call.ArgAt<RequestTemplateContext>(1);
                return new RequestTemplateRenderer()
                    .Render(template, context, jsonEscapeBuiltInValues: false);
            });
        templateRenderer.Render(
                Arg.Any<ParsedTemplate>(),
                Arg.Any<RequestTemplateContext>(),
                Arg.Is(true))
            .Returns(call =>
            {
                var template = call.ArgAt<ParsedTemplate>(0);
                var context = call.ArgAt<RequestTemplateContext>(1);
                return new RequestTemplateRenderer()
                    .Render(template, context, jsonEscapeBuiltInValues: true);
            });
        var runner = CreateRunner(templateRenderer: templateRenderer);
        var options = CreateOptions(requests: 1, cycles: 1) with { Url = "https://example.com/{{uuid}}" };

        await runner.RunAsync(options, TestCancellation.Token);

        templateRenderer.Received(1)
            .Render(Arg.Any<ParsedTemplate>(), Arg.Any<RequestTemplateContext>(), Arg.Is(true));
        templateRenderer.Received(1)
            .Render(Arg.Any<ParsedTemplate>(), Arg.Any<RequestTemplateContext>(), Arg.Is(false));
    }

    [Fact]
    public async Task Should_UseSameUuidAcrossUrlAuthHeaderAndBody_When_SingleRequest()
    {
        var uuid = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa");
        var uuidText = uuid.ToString("D");
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result($"{{\"id\":\"{{{{uuid}}}}\"}}"));
        ConfigureSuccessfulRequestForAnyPayload();
        var options = CreateOptions(requests: 1, cycles: 1)
            with
        {
            Url = $"https://example.com/{{{{uuid}}}}",
            Auth = $"Bearer {{{{uuid}}}}",
            Headers = new Dictionary<string, string> { ["X-Correlation-Id"] = "{{uuid}}" }
        };
        var runner = CreateRunner(uuidGenerator: new SequenceUuidGenerator(uuid));

        await runner.RunAsync(options, TestCancellation.Token);

        await _httpClient.Received(1).SendAsync(
            Arg.Any<StressTestOptions>(),
            Arg.Is<ResolvedHttpRequest>(r =>
                r.Url.ToString() == $"https://example.com/{uuidText}"
                && r.Auth == $"Bearer {uuidText}"
                && r.Headers["X-Correlation-Id"] == uuidText
                && r.Body == $"{{\"id\":\"{uuidText}\"}}"),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_UseDifferentUuid_When_ConsecutiveRequests()
    {
        var firstUuid = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa");
        var secondUuid = Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb");
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result("{\"id\":\"{{uuid}}\"}"));
        ConfigureSuccessfulRequestForAnyPayload();
        var options = CreateOptions(requests: 2, cycles: 1)
            with
        { Url = "https://example.com/{{uuid}}" };
        var runner = CreateRunner(uuidGenerator: new SequenceUuidGenerator(firstUuid, secondUuid));

        await runner.RunAsync(options, TestCancellation.Token);

        await _httpClient.Received(2).SendAsync(
            Arg.Any<StressTestOptions>(),
            Arg.Any<ResolvedHttpRequest>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<CancellationToken>());
        await _httpClient.Received(1).SendAsync(
            Arg.Any<StressTestOptions>(),
            Arg.Is<ResolvedHttpRequest>(r => r.Url.ToString().EndsWith(firstUuid.ToString("D"), StringComparison.Ordinal)),
            Arg.Any<int>(),
            Arg.Is(1),
            Arg.Any<CancellationToken>());
        await _httpClient.Received(1).SendAsync(
            Arg.Any<StressTestOptions>(),
            Arg.Is<ResolvedHttpRequest>(r => r.Url.ToString().EndsWith(secondUuid.ToString("D"), StringComparison.Ordinal)),
            Arg.Any<int>(),
            Arg.Is(2),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_UseSameUuidAcrossSurfacesDuringWarmup_When_WarmupConfigured()
    {
        var uuid = Guid.Parse("cccccccc-cccc-4ccc-8ccc-cccccccccccc");
        var uuidText = uuid.ToString("D");
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result($"{{\"id\":\"{{{{uuid}}}}\"}}"));
        ConfigureSuccessfulRequestForAnyPayload();
        var advancingTime = new AdvancingTimeProvider();
        var options = CreateOptions(requests: 1, cycles: 1, intervalMs: 100, load: LoadMode.FixedRate)
            with
        {
            Warmup = TimeSpan.FromSeconds(30),
            Url = $"https://example.com/{{{{uuid}}}}",
            Auth = $"Bearer {{{{uuid}}}}",
            Headers = new Dictionary<string, string> { ["X-Correlation-Id"] = "{{uuid}}" }
        };
        var runner = CreateRunner(advancingTime, uuidGenerator: new SequenceUuidGenerator(uuid));

        await runner.RunAsync(options, TestCancellation.Token);

        await _httpClient.Received()
            .SendAsync(
                Arg.Any<StressTestOptions>(),
                Arg.Is<ResolvedHttpRequest>(r =>
                    r.Url.ToString() == $"https://example.com/{uuidText}"
                    && r.Auth == $"Bearer {uuidText}"
                    && r.Headers["X-Correlation-Id"] == uuidText
                    && r.Body == $"{{\"id\":\"{uuidText}\"}}"),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_SubstituteBuiltInOnUrlAuthAndHeader_When_NonBodySurfacesTemplated()
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result("{}"));
        ConfigureSuccessfulRequestForAnyPayload();
        var environment = new FakeEnvironmentVariableReader(new Dictionary<string, string> { ["TOKEN"] = "secret" });
        var options = CreateOptions(requests: 1, cycles: 1)
            with
        {
            Url = "https://example.com/cycles/{{cycle}}/requests/{{request}}",
            Auth = "Bearer ${TOKEN}",
            Headers = new Dictionary<string, string> { ["X-Session"] = "idx-{{sessionIndex}}" }
        };

        var runner = CreateRunnerWithEnvironment(environment);
        await runner.RunAsync(options, TestCancellation.Token);

        await _httpClient.Received(1).SendAsync(
            Arg.Any<StressTestOptions>(),
            Arg.Is<ResolvedHttpRequest>(r =>
                r.Url.ToString().Contains("/cycles/1/requests/1", StringComparison.Ordinal)
                && r.Auth == "Bearer secret"
                && r.Headers["X-Session"] == "idx-1"),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_SubstituteBuiltInDuringWarmupOnFixedRate_When_CancelledBeforeMeasuredPhase()
    {
        var warmupUuid = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa");
        var warmupUuidText = warmupUuid.ToString("D");
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result($"{{\"id\":\"{{{{uuid}}}}\"}}"));
        ConfigureSuccessfulRequestForAnyPayload();

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestCancellation.Token);
        var cancellingTimeProvider = new CancellingOnNthDelayTimeProvider(cts, cancelOnDelayNumber: 1);
        var runner = CreateRunner(
            cancellingTimeProvider,
            uuidGenerator: new SequenceUuidGenerator(warmupUuid, Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb")));
        var options = CreateOptions(requests: 2, cycles: 1, intervalMs: 100, load: LoadMode.FixedRate)
            with
        { Warmup = TimeSpan.FromSeconds(30) };

        var report = await runner.RunAsync(options, cts.Token);

        Assert.True(report.WasCancelled);
        Assert.Empty(report.Outcomes);
        Assert.NotNull(report.WarmupSummary);
        await _httpClient.Received(1).SendAsync(
            Arg.Any<StressTestOptions>(),
            Arg.Is<ResolvedHttpRequest>(r => r.Body == $"{{\"id\":\"{warmupUuidText}\"}}"),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_IncludePayloadEnvironmentNamesInDryRunPlan_When_ReaderReportsReferences()
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result(new[] { "{\"amount\":5}" }, new[] { "AMOUNT" }));
        var runner = CreateRunner();

        await runner.RunAsync(CreateOptions(dryRun: true), TestCancellation.Token);

        _reporter.Received(1).WriteDryRunPlan(
            Arg.Any<StressTestOptions>(),
            1,
            Arg.Is<TemplateReferenceSummary>(references =>
                references.EnvironmentVariables.Contains("AMOUNT")));
    }

    [Fact]
    public async Task Should_ThrowTemplateValidationException_When_EnvironmentVariableMissing()
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result("{\"t\":\"${MISSING}\"}"));
        var runner = CreateRunnerWithEnvironment(new FakeEnvironmentVariableReader());

        await Assert.ThrowsAsync<TemplateValidationException>(() =>
            runner.RunAsync(CreateOptions(), TestCancellation.Token));

        await _httpClient.DidNotReceive().SendAsync(
            Arg.Any<StressTestOptions>(),
            Arg.Any<ResolvedHttpRequest>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<CancellationToken>());
    }

}
