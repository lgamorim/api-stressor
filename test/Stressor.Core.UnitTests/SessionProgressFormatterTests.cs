namespace Stressor.Core.UnitTests;

public class SessionProgressFormatterTests
{
    [Fact]
    public void Should_FormatCycleLimitedProgress_When_TotalRequestsKnown()
    {
        var snapshot = new SessionProgressSnapshot(
            CompletedRequests: 50,
            TotalRequests: 600,
            Succeeded: 48,
            Failed: 2,
            Cancelled: 0,
            CycleNumber: 5,
            TotalCycles: 60,
            Elapsed: null,
            TotalDuration: null,
            MeasuredSessionElapsed: TimeSpan.FromSeconds(10),
            Load: LoadMode.GentlePacing,
            Batch: 1,
            CompletedWaves: 0);

        var line = SessionProgressFormatter.Format(snapshot);

        Assert.Equal("[50/600]  OK 48  Fail 2  5.0 req/s", line);
    }

    [Fact]
    public void Should_IncludeCancelledCount_When_CancelledGreaterThanZero()
    {
        var snapshot = new SessionProgressSnapshot(
            CompletedRequests: 10,
            TotalRequests: 100,
            Succeeded: 8,
            Failed: 1,
            Cancelled: 1,
            CycleNumber: 1,
            TotalCycles: 10,
            Elapsed: null,
            TotalDuration: null,
            MeasuredSessionElapsed: TimeSpan.FromSeconds(5),
            Load: LoadMode.GentlePacing,
            Batch: 1,
            CompletedWaves: 0);

        var line = SessionProgressFormatter.Format(snapshot);

        Assert.Equal("[10/100]  OK 8  Fail 1  Cancel 1  1.8 req/s", line);
    }

    [Fact]
    public void Should_FormatDurationLimitedProgress_When_ElapsedAndTotalKnown()
    {
        var snapshot = new SessionProgressSnapshot(
            CompletedRequests: 150,
            TotalRequests: null,
            Succeeded: 150,
            Failed: 0,
            Cancelled: 0,
            CycleNumber: 15,
            TotalCycles: null,
            Elapsed: TimeSpan.FromMinutes(2) + TimeSpan.FromSeconds(30),
            TotalDuration: TimeSpan.FromMinutes(5),
            MeasuredSessionElapsed: TimeSpan.FromMinutes(2) + TimeSpan.FromSeconds(30),
            Load: LoadMode.GentlePacing,
            Batch: 1,
            CompletedWaves: 0);

        var line = SessionProgressFormatter.Format(snapshot);

        Assert.Equal("[2m30s/5m00s]  cycle 15  OK 150  Fail 0  1.0 req/s", line);
    }

    [Fact]
    public void Should_ShowWavesPerSecond_When_BatchProgressLine()
    {
        var snapshot = new SessionProgressSnapshot(
            CompletedRequests: 40,
            TotalRequests: 100,
            Succeeded: 40,
            Failed: 0,
            Cancelled: 0,
            CycleNumber: 2,
            TotalCycles: 5,
            Elapsed: null,
            TotalDuration: null,
            MeasuredSessionElapsed: TimeSpan.FromSeconds(10),
            Load: LoadMode.Batch,
            Batch: 10,
            CompletedWaves: 4);

        var line = SessionProgressFormatter.Format(snapshot);

        Assert.Equal("[40/100]  OK 40  Fail 0  4.0 req/s  0.4 waves/s", line);
    }

    [Fact]
    public void Should_ShowSessionCorrectWavesPerSecond_When_BatchProgressMultiCycle()
    {
        var snapshot = new SessionProgressSnapshot(
            CompletedRequests: 40,
            TotalRequests: 100,
            Succeeded: 40,
            Failed: 0,
            Cancelled: 0,
            CycleNumber: 2,
            TotalCycles: 5,
            Elapsed: null,
            TotalDuration: null,
            MeasuredSessionElapsed: TimeSpan.FromSeconds(10),
            Load: LoadMode.Batch,
            Batch: 15,
            CompletedWaves: 4);

        var line = SessionProgressFormatter.Format(snapshot);

        Assert.Equal("[40/100]  OK 40  Fail 0  4.0 req/s  0.4 waves/s", line);
    }
}
