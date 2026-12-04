namespace Stressor.Core.UnitTests;

public sealed class StressTestOptionParserTemplatingTests
{
    [Theory]
    [InlineData("${BASE_URL}/orders")]
    [InlineData("https://${HOST}/x")]
    [InlineData("https://{{uuid}}.example.com/x")]
    public void Should_CreateOptions_When_UrlContainsPlaceholders(string url)
    {
        var values = new StressTestConfigurationValues
        {
            Url = url,
            Payload = "payload.json",
            Method = "POST",
            Requests = 1,
            Interval = "1s",
            Cycles = 1
        };

        var (options, errors) = StressTestOptionParser.TryCreateOptions(values);

        Assert.NotNull(options);
        Assert.Empty(errors);
        Assert.Equal(url, options.Url);
    }
}
