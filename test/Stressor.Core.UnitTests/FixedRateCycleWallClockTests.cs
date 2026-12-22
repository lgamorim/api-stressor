namespace Stressor.Core.UnitTests;

public class FixedRateCycleWallClockTests
{
    [Fact]
    public void Should_CloseOpenCycleWallEnds_When_FixedRateWallStartsOutnumberEnds()
    {
        var time = new RecordingTimeProvider();
        var start = time.GetUtcNow();
        var starts = new List<DateTimeOffset> { start, start };
        var ends = new List<DateTimeOffset> { start };

        FixedRateLoadModeScheduler.CloseOpenFixedRateCycleWallEnds(starts, ends, time);

        Assert.Equal(starts.Count, ends.Count);
    }

    [Fact]
    public void Should_ReturnZeroCycleElapsed_When_FixedRateCycleWallEndStillMissing()
    {
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var elapsed = FixedRateLoadModeScheduler.GetFixedRateCycleElapsed(0, [start], []);

        Assert.Equal(TimeSpan.Zero, elapsed);
    }
}
