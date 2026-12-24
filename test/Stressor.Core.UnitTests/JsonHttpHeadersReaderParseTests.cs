namespace Stressor.Core.UnitTests;

public class JsonHttpHeadersReaderParseTests
{
    [Fact]
    public void Should_Throw_When_KeysDifferOnlyByCase()
    {
        var ex = Assert.Throws<HttpHeadersValidationException>(() =>
            JsonHttpHeadersReader.ParseJson("""{ "X-Api-Key": "a", "x-api-key": "b" }"""));

        Assert.Contains("duplicate", ex.Message, StringComparison.OrdinalIgnoreCase);
    }
}
