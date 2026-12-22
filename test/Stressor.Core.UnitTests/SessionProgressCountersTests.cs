namespace Stressor.Core.UnitTests;

public class SessionProgressCountersTests
{
    [Fact]
    public void Should_MatchListCounts_When_RecordingMixedOutcomes()
    {
        var outcomes = new[]
        {
            new RequestOutcome(1, 1, true, false, 200, TimeSpan.Zero, null),
            new RequestOutcome(1, 2, false, false, 500, TimeSpan.Zero, "err"),
            new RequestOutcome(2, 1, false, true, null, TimeSpan.Zero, "cancelled"),
            new RequestOutcome(2, 2, true, false, 200, TimeSpan.Zero, null)
        };

        var counters = new SessionProgressCounters(LoadMode.GentlePacing, batchSize: 1);
        foreach (var outcome in outcomes)
        {
            counters.Record(outcome);
        }

        var snapshot = counters.ReadSnapshot();
        Assert.Equal(outcomes.Length, snapshot.CompletedRequests);
        Assert.Equal(outcomes.Count(o => o.IsSuccess), snapshot.Succeeded);
        Assert.Equal(outcomes.Count(o => !o.IsSuccess && !o.IsCancelled), snapshot.Failed);
        Assert.Equal(outcomes.Count(o => o.IsCancelled), snapshot.Cancelled);
        Assert.Equal(0, snapshot.CompletedWaves);
    }

    [Fact]
    public void Should_MatchSessionWaves_When_BatchModeMultiCycle()
    {
        var outcomes = new List<RequestOutcome>();
        for (var request = 1; request <= 20; request++)
        {
            outcomes.Add(new RequestOutcome(1, request, true, false, 200, TimeSpan.Zero, null));
        }

        for (var request = 1; request <= 20; request++)
        {
            outcomes.Add(new RequestOutcome(2, request, true, false, 200, TimeSpan.Zero, null));
        }

        var counters = new SessionProgressCounters(LoadMode.Batch, batchSize: 15);
        foreach (var outcome in outcomes)
        {
            counters.Record(outcome);
        }

        var expectedWaves = ThroughputCalculator.CountSessionCompletedWaves(outcomes, batchSize: 15);
        Assert.Equal(expectedWaves, counters.ReadSnapshot().CompletedWaves);
    }

    [Fact]
    public void Should_IgnoreCancelled_When_CountingBatchWaves()
    {
        var counters = new SessionProgressCounters(LoadMode.Batch, batchSize: 2);
        counters.Record(new RequestOutcome(1, 1, true, false, 200, TimeSpan.Zero, null));
        counters.Record(new RequestOutcome(1, 2, false, true, null, TimeSpan.Zero, "cancelled"));
        counters.Record(new RequestOutcome(1, 3, true, false, 200, TimeSpan.Zero, null));

        Assert.Equal(1, counters.ReadSnapshot().CompletedWaves);
    }

    [Fact]
    public void Should_MatchListCounts_When_RecordedConcurrently()
    {
        const int threads = 8;
        const int perThread = 250;
        var outcomes = Enumerable.Range(0, threads * perThread)
            .Select(index => new RequestOutcome(
                CycleNumber: index % 3 + 1,
                RequestNumber: index % 10 + 1,
                IsSuccess: index % 5 != 0,
                IsCancelled: index % 17 == 0,
                StatusCode: 200,
                Latency: TimeSpan.Zero,
                ErrorMessage: null))
            .ToArray();

        var counters = new SessionProgressCounters(LoadMode.Batch, batchSize: 4);
        Parallel.ForEach(outcomes, outcome => counters.Record(outcome));

        var snapshot = counters.ReadSnapshot();
        Assert.Equal(outcomes.Length, snapshot.CompletedRequests);
        Assert.Equal(outcomes.Count(o => o.IsSuccess), snapshot.Succeeded);
        Assert.Equal(outcomes.Count(o => !o.IsSuccess && !o.IsCancelled), snapshot.Failed);
        Assert.Equal(outcomes.Count(o => o.IsCancelled), snapshot.Cancelled);
        Assert.Equal(
            ThroughputCalculator.CountSessionCompletedWaves(outcomes, batchSize: 4),
            snapshot.CompletedWaves);
    }
}
