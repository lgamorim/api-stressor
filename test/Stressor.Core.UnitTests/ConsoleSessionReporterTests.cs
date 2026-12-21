namespace Stressor.Core.UnitTests;

using System.Globalization;

public class ConsoleSessionReporterTests
{
    [Fact]
    public void Should_PrintPercentileLatencies_When_SuccessfulSession()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = CreateOptions();
        var outcomes = new[]
        {
            new RequestOutcome(1, 1, true, false, 200, TimeSpan.FromMilliseconds(30), null),
            new RequestOutcome(1, 2, true, false, 200, TimeSpan.FromMilliseconds(50), null),
            new RequestOutcome(1, 3, true, false, 200, TimeSpan.FromMilliseconds(70), null)
        };
        var report = new SessionReport(options, outcomes, false);

        reporter.WriteSessionComplete(report);

        var output = writer.ToString();
        Assert.Contains("p50 50ms", output, StringComparison.Ordinal);
        Assert.Contains("p95 70ms", output, StringComparison.Ordinal);
        Assert.Contains("p99 70ms", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Should_ContainUrlMethodAndSucceededCount_When_FullSuccessSession()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = new StressTestOptions(
            "https://example.com/api",
            "payload.json",
            HttpMethod.Post,
            2,
            TimeSpan.FromSeconds(1),
            1);
        var outcomes = new[]
        {
            new RequestOutcome(1, 1, true, false, 200, TimeSpan.FromMilliseconds(40), null),
            new RequestOutcome(1, 2, true, false, 200, TimeSpan.FromMilliseconds(60), null)
        };
        var report = new SessionReport(options, outcomes, false);

        reporter.WriteSessionStart(options);
        reporter.WriteSessionComplete(report);

        var output = writer.ToString();
        Assert.Contains("https://example.com/api", output, StringComparison.Ordinal);
        Assert.Contains("POST", output, StringComparison.Ordinal);
        Assert.Contains("Succeeded: 2", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Should_ContainFailedCount_When_FailuresPresent()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = CreateOptions();
        var outcomes = new[]
        {
            new RequestOutcome(1, 1, false, false, 500, TimeSpan.FromMilliseconds(40), "error")
        };
        var report = new SessionReport(options, outcomes, false);

        reporter.WriteSessionComplete(report);

        Assert.Contains("Failed:    1", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_ContainCancelledIndicator_When_CancelledSession()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = CreateOptions();
        var report = new SessionReport(options, [], true);

        reporter.WriteSessionComplete(report);

        Assert.Contains("Cancelled", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_PrintNotApplicable_When_NoSuccessfulLatencies()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = CreateOptions();
        var outcomes = new[]
        {
            new RequestOutcome(1, 1, false, false, 500, TimeSpan.FromMilliseconds(40), "error")
        };
        var report = new SessionReport(options, outcomes, false);

        reporter.WriteSessionComplete(report);

        Assert.Contains("Latency:   N/A", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_ShowReportPath_When_ReportConfigured()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = CreateOptions() with { ReportFilePath = "./results/session-report.json" };
        var report = new SessionReport(options, [], false);

        reporter.WriteSessionComplete(report);

        Assert.Contains("Report:   ./results/session-report.json", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_ShowExpectedStatusCodes_When_Configured()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = CreateOptions() with
        {
            ExpectedStatusCodes = new HashSet<int> { 201, 200, 204 }
        };

        reporter.WriteSessionStart(options);

        Assert.Contains("Expected: 200, 201, 204", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_ShowHeadersCount_When_HeadersConfigured()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = CreateOptions() with
        {
            Headers = new Dictionary<string, string>
            {
                ["X-Api-Key"] = "secret",
                ["Accept"] = "application/json"
            }
        };

        reporter.WriteSessionStart(options);

        var output = writer.ToString();
        Assert.Contains("Headers:  2 configured", output, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Should_ShowConfiguredIndicator_When_AuthConfigured()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = CreateOptions() with { Auth = "Bearer secret-token" };

        reporter.WriteSessionStart(options);

        var output = writer.ToString();
        Assert.Contains("Auth:     configured", output, StringComparison.Ordinal);
        Assert.DoesNotContain("secret-token", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Should_NotShowAuthLine_When_AuthOmitted()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);

        reporter.WriteSessionStart(CreateOptions());

        Assert.DoesNotContain("Auth:", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_PrintIntervalBetweenStart_When_WriteSessionStart()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = new StressTestOptions(
            "https://example.com/api",
            "payload.json",
            HttpMethod.Post,
            150,
            TimeSpan.FromSeconds(15),
            1);

        reporter.WriteSessionStart(options);

        var output = writer.ToString();
        Assert.Contains("150 requests/cycle, 15s between starts", output, StringComparison.Ordinal);
        Assert.DoesNotContain("150 requests / 15s", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Should_PrintMilliseconds_When_SubSecondInterval()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = CreateOptions() with { Interval = TimeSpan.FromMilliseconds(500) };

        reporter.WriteSessionStart(options);

        Assert.Contains("500ms between starts", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_PrintMilliseconds_When_FractionalSecondInterval()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = CreateOptions() with { Interval = TimeSpan.FromMilliseconds(1500) };

        reporter.WriteSessionStart(options);

        Assert.Contains("1500ms between starts", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_PrintRequestTimeout_When_WriteSessionStart()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = CreateOptions() with { RequestTimeout = TimeSpan.FromSeconds(30) };

        reporter.WriteSessionStart(options);

        Assert.Contains("Timeout:  30s", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_PrintDefaultRequestTimeout_When_WriteSessionStart()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);

        reporter.WriteSessionStart(CreateOptions());

        Assert.Contains("Timeout:  100s", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_PrintCycleGap_When_PositiveCycleInterval()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = CreateOptions() with { CycleInterval = TimeSpan.FromSeconds(30) };

        reporter.WriteSessionStart(options);

        Assert.Contains("Cycle gap: 30s", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_OmitCycleGap_When_ZeroCycleInterval()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);

        reporter.WriteSessionStart(CreateOptions());

        Assert.DoesNotContain("Cycle gap:", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_PrintMilliseconds_When_SubSecondCycleInterval()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = CreateOptions() with { CycleInterval = TimeSpan.FromMilliseconds(1500) };

        reporter.WriteSessionStart(options);

        Assert.Contains("Cycle gap: 1500ms", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_PrintMilliseconds_When_SubSecondRequestTimeout()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = CreateOptions() with { RequestTimeout = TimeSpan.FromMilliseconds(500) };

        reporter.WriteSessionStart(options);

        Assert.Contains("Timeout:  500ms", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_PrintZeroAverage_When_AllFailures()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var outcomes = new[]
        {
            new RequestOutcome(1, 1, false, false, 500, TimeSpan.FromMilliseconds(40), "error"),
            new RequestOutcome(1, 2, false, false, 500, TimeSpan.FromMilliseconds(60), "error")
        };

        reporter.WriteCycleSummary(1, 1, outcomes, TimeSpan.Zero, LoadMode.GentlePacing, batchSize: 1);

        Assert.Contains("Cycle 1/1  OK 0  Fail 2  Avg 0ms  N/A", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_CancelledExcludedFromFailCount_When_WriteCycleSummary()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var outcomes = new[]
        {
            new RequestOutcome(1, 1, true, false, 200, TimeSpan.FromMilliseconds(40), null),
            new RequestOutcome(1, 2, false, false, 500, TimeSpan.FromMilliseconds(40), "error"),
            new RequestOutcome(1, 3, false, true, null, TimeSpan.Zero, "cancelled")
        };

        reporter.WriteCycleSummary(1, 2, outcomes, TimeSpan.FromSeconds(1), LoadMode.GentlePacing, batchSize: 1);

        Assert.Contains("Cycle 1/2  OK 1  Fail 1  Avg 40ms  2.0 req/s", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_ComputeAverage_When_MixedSuccesses()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var outcomes = new[]
        {
            new RequestOutcome(1, 1, true, false, 200, TimeSpan.FromMilliseconds(40), null),
            new RequestOutcome(1, 2, true, false, 200, TimeSpan.FromMilliseconds(60), null)
        };

        reporter.WriteCycleSummary(1, 1, outcomes, TimeSpan.FromSeconds(2), LoadMode.GentlePacing, batchSize: 1);

        Assert.Contains("Cycle 1/1  OK 2  Fail 0  Avg 50ms  1.0 req/s", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_WriteVerboseBlockInSingleWrite_When_Success()
    {
        var recordingWriter = new WriteRecordingTextWriter();
        var reporter = new ConsoleSessionReporter(recordingWriter);
        var outcome = new RequestOutcome(1, 2, true, false, 200, TimeSpan.FromMilliseconds(40), null, """{"id":123}""");

        reporter.WriteVerboseRequest(1, 3, 2, 10, """{"foo":"bar"}""", 2, 30, 2, 4, outcome);

        var expectedWriter = new StringWriter(CultureInfo.InvariantCulture);
        new ConsoleSessionReporter(expectedWriter).WriteVerboseRequest(
            1,
            3,
            2,
            10,
            """{"foo":"bar"}""",
            2,
            30,
            2,
            4,
            outcome);

        Assert.Single(recordingWriter.Writes);
        Assert.Equal(expectedWriter.ToString(), recordingWriter.Writes[0]);
    }

    [Fact]
    public void Should_WriteVerboseBlockInSingleWrite_When_HttpFailure()
    {
        var recordingWriter = new WriteRecordingTextWriter();
        var reporter = new ConsoleSessionReporter(recordingWriter);
        var outcome = new RequestOutcome(
            1,
            1,
            false,
            false,
            503,
            TimeSpan.FromMilliseconds(40),
            "HTTP 503 Service Unavailable — detail: over capacity",
            """{"detail":"over capacity"}""");

        reporter.WriteVerboseRequest(1, 6, 47, 100, """{"orderId":47}""", 47, 600, 3, 8, outcome);

        var expectedWriter = new StringWriter(CultureInfo.InvariantCulture);
        new ConsoleSessionReporter(expectedWriter).WriteVerboseRequest(
            1,
            6,
            47,
            100,
            """{"orderId":47}""",
            47,
            600,
            3,
            8,
            outcome);

        Assert.Single(recordingWriter.Writes);
        Assert.Equal(expectedWriter.ToString(), recordingWriter.Writes[0]);
    }

    [Fact]
    public void Should_PrintHeaderPayloadResponseAndStatus_When_Success()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var outcome = new RequestOutcome(1, 2, true, false, 200, TimeSpan.FromMilliseconds(40), null, """{"id":123}""");

        reporter.WriteVerboseRequest(1, 3, 2, 10, """{"foo":"bar"}""", 2, 30, 2, 4, outcome);

        var output = writer.ToString();
        Assert.Contains("(2/30) Request 2/10 (cycle 1/3) payload 2/4", output, StringComparison.Ordinal);
        Assert.Contains("""{"foo":"bar"}""", output, StringComparison.Ordinal);
        Assert.Contains("""{"id":123}""", output, StringComparison.Ordinal);
        Assert.Contains("OK: HTTP 200 40ms", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Should_OmitRequestBodyLine_When_GetRequest()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var outcome = new RequestOutcome(1, 1, true, false, 200, TimeSpan.FromMilliseconds(40), null);

        reporter.WriteVerboseRequest(1, 1, 1, 1, null, 1, 1, 1, 1, outcome);

        var output = writer.ToString();
        Assert.DoesNotContain("foo", output, StringComparison.Ordinal);
        Assert.Contains("OK: HTTP 200 40ms", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Should_PrintBodiesAndError_When_HttpFailure()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var outcome = new RequestOutcome(
            1,
            1,
            false,
            false,
            503,
            TimeSpan.FromMilliseconds(40),
            "HTTP 503 Service Unavailable — detail: over capacity",
            """{"detail":"over capacity"}""");

        reporter.WriteVerboseRequest(1, 6, 47, 100, """{"orderId":47}""", 47, 600, 3, 8, outcome);

        var output = writer.ToString();
        Assert.Contains("(47/600) Request 47/100 (cycle 1/6) payload 3/8", output, StringComparison.Ordinal);
        Assert.Contains("""{"orderId":47}""", output, StringComparison.Ordinal);
        Assert.Contains("""{"detail":"over capacity"}""", output, StringComparison.Ordinal);
        Assert.Contains("Fail: HTTP 503 Service Unavailable — detail: over capacity", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Should_OmitErrorLine_When_FailureWithNullErrorMessage()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var outcome = new RequestOutcome(1, 1, false, false, null, TimeSpan.FromMilliseconds(40), null);

        reporter.WriteVerboseRequest(1, 1, 1, 1, "{}", 1, 1, 1, 1, outcome);

        Assert.DoesNotContain("Fail:", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_PrintExceptionMessage_When_NetworkFailure()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var outcome = new RequestOutcome(1, 1, false, false, null, TimeSpan.FromMilliseconds(40), "Connection refused");

        reporter.WriteVerboseRequest(1, 1, 1, 1, "{}", 1, 1, 1, 1, outcome);

        Assert.Contains("Fail: Connection refused", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_PrintErrorReason_When_CancelledRequest()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var outcome = new RequestOutcome(1, 1, false, true, null, TimeSpan.FromMilliseconds(40), "Request was cancelled.");

        reporter.WriteVerboseRequest(1, 1, 1, 1, "{}", 1, 1, 1, 1, outcome);

        Assert.Contains("Fail: Request was cancelled.", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_NotEmitAnsiColorCodesInTests_When_Success()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var outcome = new RequestOutcome(1, 1, true, false, 200, TimeSpan.FromMilliseconds(40), null);

        reporter.WriteVerboseRequest(1, 1, 1, 1, "{}", 1, 1, 1, 1, outcome);

        Assert.DoesNotContain("\x1b[", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_OmitResponseLine_When_EmptyResponseBody()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var outcome = new RequestOutcome(1, 1, true, false, 200, TimeSpan.FromMilliseconds(40), null, null);

        reporter.WriteVerboseRequest(1, 1, 1, 1, "{}", 1, 1, 1, 1, outcome);

        var lines = writer.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(3, lines.Length);
    }

    [Fact]
    public void Should_AppendBlankLineAfterRequest_When_WriteVerboseRequest()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var outcome = new RequestOutcome(1, 1, true, false, 200, TimeSpan.FromMilliseconds(40), null);

        reporter.WriteVerboseRequest(1, 1, 1, 1, "{}", 1, 1, 1, 1, outcome);

        Assert.EndsWith($"{Environment.NewLine}{Environment.NewLine}", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_PrintVerboseMode_When_VerboseFailures()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = CreateOptions() with { Verbose = VerboseMode.Failures };

        reporter.WriteSessionStart(options);

        Assert.Contains("Verbose:  failures", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_OmitVerboseLine_When_VerboseOff()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);

        reporter.WriteSessionStart(CreateOptions());

        Assert.DoesNotContain("Verbose:", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_NoFailureDigest_When_VerboseOff()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = CreateOptions() with { Verbose = VerboseMode.Off, RequestsPerInterval = 10, Cycles = 60 };
        var outcomes = new[]
        {
            new RequestOutcome(1, 1, false, false, 503, TimeSpan.FromMilliseconds(120), "fail", PayloadIndex: 3, PayloadCount: 8)
        };
        var report = new SessionReport(options, outcomes, false);

        reporter.WriteSessionComplete(report);

        Assert.DoesNotContain("Failures (", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_PrintDigest_When_VerboseFailures_WithFailures()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = CreateOptions() with { Verbose = VerboseMode.Failures, RequestsPerInterval = 100, Cycles = 6 };
        var outcomes = new[]
        {
            new RequestOutcome(1, 12, false, false, 503, TimeSpan.FromMilliseconds(120), "fail", PayloadIndex: 3, PayloadCount: 8),
            new RequestOutcome(1, 47, false, false, null, TimeSpan.FromMilliseconds(80), "Request timed out.", PayloadIndex: 1, PayloadCount: 8)
        };
        var report = new SessionReport(options, outcomes, false);

        reporter.WriteSessionComplete(report);

        var output = writer.ToString();
        Assert.Contains("Failures (2):", output, StringComparison.Ordinal);
        Assert.Contains("(12/600) HTTP 503 payload 3/8 120ms", output, StringComparison.Ordinal);
        Assert.Contains("(47/600) timeout payload 1/8 80ms", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Should_NoDigest_When_VerboseFull_AllSuccess()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = CreateOptions() with { Verbose = VerboseMode.Full };
        var outcomes = new[] { new RequestOutcome(1, 1, true, false, 200, TimeSpan.FromMilliseconds(40), null) };
        var report = new SessionReport(options, outcomes, false);

        reporter.WriteSessionComplete(report);

        Assert.DoesNotContain("Failures (", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_IncludeInDigest_When_VerboseFailures_Cancelled()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = CreateOptions() with { Verbose = VerboseMode.Failures };
        var outcomes = new[] { new RequestOutcome(1, 1, false, true, null, TimeSpan.Zero, "cancelled") };
        var report = new SessionReport(options, outcomes, true);

        reporter.WriteSessionComplete(report);

        Assert.Contains("(1/1) cancelled payload 1/1", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_PrintLoadMode_When_FixedRate()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = CreateOptions() with { Load = LoadMode.FixedRate };

        reporter.WriteSessionStart(options);

        Assert.Contains("Load:     fixed-rate", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_PrintBatchSizeAndWaveInterval_When_BatchLoad()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = CreateOptions() with { Load = LoadMode.Batch, Batch = 20, RequestsPerInterval = 100, Interval = TimeSpan.FromSeconds(1) };

        reporter.WriteSessionStart(options);

        var output = writer.ToString();
        Assert.Contains("100 requests/cycle, batch 20, 1s between wave starts", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Should_PrintLoadMode_When_BatchLoad()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = CreateOptions() with { Load = LoadMode.Batch, Batch = 5 };

        reporter.WriteSessionStart(options);

        Assert.Contains("Load:     batch", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_PrintProgressIndicator_When_ProgressEnabled()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = CreateOptions() with { Progress = true };

        reporter.WriteSessionStart(options);

        Assert.Contains("Progress: on", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_WriteFormattedProgressLine_When_WriteProgressCalled()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var snapshot = new SessionProgressSnapshot(
            20,
            60,
            20,
            0,
            0,
            2,
            3,
            null,
            null,
            TimeSpan.FromSeconds(20),
            LoadMode.GentlePacing,
            Batch: 1,
            CompletedWaves: 0);

        reporter.WriteProgress(snapshot);

        Assert.Equal("[20/60]  OK 20  Fail 0  1.0 req/s" + Environment.NewLine, writer.ToString());
    }

    [Fact]
    public void Should_PrintDryRunHeaderAndValidationPassed_When_WriteDryRunPlanCalled()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = CreateOptions();

        reporter.WriteDryRunPlan(options, 1);

        var output = writer.ToString();
        Assert.Contains("Dry run — no requests will be sent", output, StringComparison.Ordinal);
        Assert.Contains("Validation passed.", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Should_PrintPayloadPathAndSingleBody_When_WriteDryRunPlanWithOnePayload()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = CreateOptions() with { PayloadFilePath = "./ok.json" };

        reporter.WriteDryRunPlan(options, 1);

        Assert.Contains("Payload:  ./ok.json (1 body)", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_PrintPayloadCountAsBodies_When_WriteDryRunPlanWithMultiplePayloads()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = CreateOptions() with { PayloadFilePath = "./envelope.json" };

        reporter.WriteDryRunPlan(options, 3);

        Assert.Contains("Payload:  ./envelope.json (3 bodies)", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_PrintCycleLimitedSummary_When_WriteDryRunPlanWithCycles()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = CreateOptions() with { RequestsPerInterval = 10, Cycles = 60 };

        reporter.WriteDryRunPlan(options, 1);

        Assert.Contains("Cycles:   60 (600 total requests)", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_PrintDurationLimitedSummary_When_WriteDryRunPlanWithDuration()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = CreateOptions() with { Duration = TimeSpan.FromMinutes(5) };

        reporter.WriteDryRunPlan(options, 1);

        Assert.Contains("Duration: 5m (runs until time elapsed)", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_PrintWarmupInDryRunPlan_When_WarmupSet()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = CreateOptions() with { Warmup = TimeSpan.FromSeconds(30) };

        reporter.WriteDryRunPlan(options, 1);

        Assert.Contains("Warm-up: 30s (excluded from results)", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_PrintWarmupStartLine_When_WriteWarmupStartCalled()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = CreateOptions() with { Warmup = TimeSpan.FromSeconds(30) };

        reporter.WriteWarmupStart(options);

        Assert.Equal("Warm-up starting (30s)", writer.ToString().TrimEnd(), StringComparer.Ordinal);
    }

    [Fact]
    public void Should_PrintWarmupCompleteLine_When_WriteWarmupCompleteCalled()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var summary = new WarmupPhaseSummary(10, 8, 1, 1);

        reporter.WriteWarmupComplete(summary);

        Assert.Equal("Warm-up complete  OK 8  Fail 1  Cancelled 1", writer.ToString().TrimEnd(), StringComparer.Ordinal);
    }

    [Fact]
    public void Should_PrintWarmupInConfigurationSummary_When_WarmupSet()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = CreateOptions() with { Warmup = TimeSpan.FromSeconds(30) };

        reporter.WriteSessionStart(options);

        Assert.Contains("Warm-up: 30s (excluded from results)", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_OmitWarmupFromConfigurationSummary_When_NotSet()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);

        reporter.WriteSessionStart(CreateOptions());

        Assert.DoesNotContain("Warm-up:", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_PrintSkippedReportNote_When_WriteDryRunPlanWithReportPath()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = CreateOptions() with { ReportFilePath = "./out.json" };

        reporter.WriteDryRunPlan(options, 1);

        Assert.Contains("Report:   ./out.json (skipped — dry run)", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_ListPayloadEnvironmentNamesWithoutValues_When_WriteDryRunPlanWithReferences()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = CreateOptions();
        var references = new TemplateReferenceSummary(["AMOUNT", "TOKEN"], ["sessionIndex"]);

        reporter.WriteDryRunPlan(options, 1, references);

        var output = writer.ToString();
        Assert.Contains("AMOUNT", output, StringComparison.Ordinal);
        Assert.Contains("TOKEN", output, StringComparison.Ordinal);
        Assert.DoesNotContain("Environment values", output, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Should_PrintTemplateReferenceNames_When_WriteDryRunPlanWithReferences()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = CreateOptions();
        var references = new TemplateReferenceSummary(["TOKEN"], ["uuid", "sessionIndex"]);

        reporter.WriteDryRunPlan(options, 1, references);

        var output = writer.ToString();
        Assert.Contains("Env vars: TOKEN", output, StringComparison.Ordinal);
        Assert.Contains("Built-ins: uuid, sessionIndex", output, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", output, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Should_ShowCycleWavesPerSecond_When_BatchWriteCycleSummary()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var outcomes = new[]
        {
            new RequestOutcome(1, 1, true, false, 200, TimeSpan.FromMilliseconds(40), null),
            new RequestOutcome(1, 2, true, false, 200, TimeSpan.FromMilliseconds(40), null),
            new RequestOutcome(1, 3, true, false, 200, TimeSpan.FromMilliseconds(40), null),
            new RequestOutcome(1, 4, true, false, 200, TimeSpan.FromMilliseconds(40), null)
        };

        reporter.WriteCycleSummary(1, 1, outcomes, TimeSpan.FromSeconds(4), LoadMode.Batch, batchSize: 2);

        var output = writer.ToString();
        Assert.Contains("1.0 req/s", output, StringComparison.Ordinal);
        Assert.Contains("0.5 waves/s", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Should_ShowSessionThroughput_When_WriteSessionComplete()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var options = CreateOptions();
        var outcomes = new[]
        {
            new RequestOutcome(1, 1, true, false, 200, TimeSpan.FromMilliseconds(30), null),
            new RequestOutcome(1, 2, true, false, 200, TimeSpan.FromMilliseconds(50), null)
        };
        var report = new SessionReport(options, outcomes, false, measuredElapsed: TimeSpan.FromSeconds(4));

        reporter.WriteSessionComplete(report);

        Assert.Contains("Throughput: 0.5 req/s", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Should_ShowCycleRequestsPerSecond_When_WriteCycleSummary()
    {
        var writer = new StringWriter(CultureInfo.InvariantCulture);
        var reporter = new ConsoleSessionReporter(writer);
        var outcomes = new[]
        {
            new RequestOutcome(1, 1, true, false, 200, TimeSpan.FromMilliseconds(40), null),
            new RequestOutcome(1, 2, true, false, 200, TimeSpan.FromMilliseconds(40), null)
        };

        reporter.WriteCycleSummary(1, 1, outcomes, TimeSpan.FromSeconds(2), LoadMode.GentlePacing, batchSize: 1);

        Assert.Contains("1.0 req/s", writer.ToString(), StringComparison.Ordinal);
    }

    private static StressTestOptions CreateOptions() =>
        new("https://example.com", "payload.json", HttpMethod.Post, 1, TimeSpan.FromSeconds(1), 1);
}
