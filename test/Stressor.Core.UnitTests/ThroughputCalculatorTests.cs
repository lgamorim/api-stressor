namespace Stressor.Core.UnitTests;

public class ThroughputCalculatorTests
{
    [Fact]
    public void Should_ComputeRequestsPerSecond_When_CompletedRequestsOverElapsedTime()
    {
        var elapsed = TimeSpan.FromSeconds(2);

        var rate = ThroughputCalculator.ComputeRequestsPerSecond(10, elapsed);

        Assert.Equal(5.0, rate);
    }

    [Fact]
    public void Should_ReturnNull_When_ElapsedTimeIsZero()
    {
        var rate = ThroughputCalculator.ComputeRequestsPerSecond(5, TimeSpan.Zero);

        Assert.Null(rate);
    }

    [Fact]
    public void Should_ExcludeCancelled_When_CountingCompletedRequests()
    {
        var outcomes = new[]
        {
            new RequestOutcome(1, 1, true, false, 200, TimeSpan.FromMilliseconds(10), null),
            new RequestOutcome(1, 2, false, false, 500, TimeSpan.FromMilliseconds(10), "err"),
            new RequestOutcome(1, 3, false, true, null, TimeSpan.Zero, "cancelled")
        };

        var completed = ThroughputCalculator.CountCompletedRequests(outcomes);

        Assert.Equal(2, completed);
    }

    [Fact]
    public void Should_ComputeWavesPerSecond_When_CompletedWavesOverElapsedTime()
    {
        var rate = ThroughputCalculator.ComputeWavesPerSecond(10, TimeSpan.FromSeconds(4));

        Assert.Equal(2.5, rate);
    }

    [Fact]
    public void Should_CountCompletedWavesInCycle_When_BatchModeCycle()
    {
        var waves = ThroughputCalculator.CountCompletedWavesInCycle(25, batchSize: 10);

        Assert.Equal(3, waves);
    }

    [Fact]
    public void Should_SumPerCycleWaves_When_SessionBatchMultiCycle()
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

        var waves = ThroughputCalculator.CountSessionCompletedWaves(outcomes, batchSize: 15);

        Assert.Equal(4, waves);
    }
}
