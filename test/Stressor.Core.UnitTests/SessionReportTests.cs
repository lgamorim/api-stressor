namespace Stressor.Core.UnitTests;

public class SessionReportTests
{
    private static StressTestOptions CreateOptions() =>
        new(new Uri("https://example.com"), "payload.json", HttpMethod.Post, 1, TimeSpan.FromSeconds(1), 1);

    [Fact]
    public void Should_HaveZeroCounts_When_EmptyOutcomeList()
    {
        var report = new SessionReport(CreateOptions(), [], false);

        Assert.Equal(0, report.TotalRequests);
        Assert.Equal(0, report.SucceededCount);
        Assert.Equal(0, report.FailedCount);
        Assert.Equal(0, report.CancelledCount);
        Assert.Null(report.MinLatency);
        Assert.Null(report.AverageLatency);
        Assert.Null(report.MaxLatency);
        Assert.Null(report.P50Latency);
        Assert.Null(report.P95Latency);
        Assert.Null(report.P99Latency);
    }

    [Fact]
    public void Should_ComputeLatencyStats_When_AllSuccesses()
    {
        var outcomes = new[]
        {
            new RequestOutcome(1, 1, true, false, 200, TimeSpan.FromMilliseconds(30), null),
            new RequestOutcome(1, 2, true, false, 200, TimeSpan.FromMilliseconds(50), null),
            new RequestOutcome(1, 3, true, false, 200, TimeSpan.FromMilliseconds(70), null)
        };

        var report = new SessionReport(CreateOptions(), outcomes, false);

        Assert.Equal(3, report.SucceededCount);
        Assert.Equal(TimeSpan.FromMilliseconds(30), report.MinLatency);
        Assert.Equal(TimeSpan.FromMilliseconds(70), report.MaxLatency);
        Assert.Equal(TimeSpan.FromMilliseconds(50), report.AverageLatency);
        Assert.Equal(TimeSpan.FromMilliseconds(50), report.P50Latency);
        Assert.Equal(TimeSpan.FromMilliseconds(70), report.P95Latency);
        Assert.Equal(TimeSpan.FromMilliseconds(70), report.P99Latency);
    }

    [Fact]
    public void Should_MinEqualsAvgEqualsMax_When_SingleSuccess()
    {
        var outcomes = new[]
        {
            new RequestOutcome(1, 1, true, false, 200, TimeSpan.FromMilliseconds(42), null)
        };

        var report = new SessionReport(CreateOptions(), outcomes, false);

        Assert.Equal(report.MinLatency, report.AverageLatency);
        Assert.Equal(report.AverageLatency, report.MaxLatency);
    }

    [Fact]
    public void Should_HaveNullLatencyStats_When_NoSuccesses()
    {
        var outcomes = new[]
        {
            new RequestOutcome(1, 1, false, false, 500, TimeSpan.FromMilliseconds(42), "error")
        };

        var report = new SessionReport(CreateOptions(), outcomes, false);

        Assert.Null(report.MinLatency);
        Assert.Null(report.AverageLatency);
        Assert.Null(report.MaxLatency);
        Assert.Null(report.P50Latency);
        Assert.Null(report.P95Latency);
        Assert.Null(report.P99Latency);
    }

    [Fact]
    public void Should_ComputeSessionRequestsPerSecond_When_MeasuredElapsedProvided()
    {
        var outcomes = new[]
        {
            new RequestOutcome(1, 1, true, false, 200, TimeSpan.FromMilliseconds(10), null),
            new RequestOutcome(1, 2, true, false, 200, TimeSpan.FromMilliseconds(10), null)
        };
        var report = new SessionReport(
            CreateOptions(),
            outcomes,
            false,
            measuredElapsed: TimeSpan.FromSeconds(2));

        Assert.Equal(1.0, report.RequestsPerSecond);
    }

    [Fact]
    public void Should_SumPerCycleWaves_When_SessionBatchWavesPerSecond()
    {
        var options = new StressTestOptions(
            new Uri("https://example.com"),
            "payload.json",
            HttpMethod.Post,
            20,
            TimeSpan.FromSeconds(1),
            2,
            Load: LoadMode.Batch,
            Batch: 15);
        var outcomes = new List<RequestOutcome>();
        for (var request = 1; request <= 20; request++)
        {
            outcomes.Add(new RequestOutcome(1, request, true, false, 200, TimeSpan.Zero, null));
        }

        for (var request = 1; request <= 20; request++)
        {
            outcomes.Add(new RequestOutcome(2, request, true, false, 200, TimeSpan.Zero, null));
        }

        var report = new SessionReport(options, outcomes, false, measuredElapsed: TimeSpan.FromSeconds(4));

        Assert.Equal(1.0, report.WavesPerSecond);
    }
}
