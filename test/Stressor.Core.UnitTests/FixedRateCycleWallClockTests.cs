namespace Stressor.Core.UnitTests;

public class FixedRateCycleWallClockTests
{
    [Fact]
    public void Should_ReturnZeroCycleElapsed_When_NoRequestsCompleted()
    {
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var elapsed = FixedRateLoadModeScheduler.GetFixedRateCycleElapsed(start, [], []);

        Assert.Equal(TimeSpan.Zero, elapsed);
    }

    [Fact]
    public void Should_MeasureThroughLastCompletion_When_MultipleRequestsInCycle()
    {
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var requestStarts = new[]
        {
            start,
            start.AddSeconds(1)
        };
        var outcomes = new[]
        {
            new RequestOutcome(1, 1, true, false, 200, TimeSpan.Zero, null),
            new RequestOutcome(1, 2, true, false, 200, TimeSpan.FromMilliseconds(500), null)
        };

        var elapsed = FixedRateLoadModeScheduler.GetFixedRateCycleElapsed(start, requestStarts, outcomes);

        Assert.Equal(TimeSpan.FromMilliseconds(1500), elapsed);
    }
}
