namespace Stressor.Core.UnitTests;

public class ThroughputFormatterTests
{
    [Fact]
    public void Should_FormatOneDecimalInvariant_When_FormattingRequestsPerSecond()
    {
        var formatted = ThroughputFormatter.FormatRequestsPerSecond(12.456);

        Assert.Equal("12.5 req/s", formatted);
    }

    [Fact]
    public void Should_ReturnNotApplicable_When_FormattingNullRequestsPerSecond()
    {
        var formatted = ThroughputFormatter.FormatRequestsPerSecond(null);

        Assert.Equal("N/A", formatted);
    }
}
