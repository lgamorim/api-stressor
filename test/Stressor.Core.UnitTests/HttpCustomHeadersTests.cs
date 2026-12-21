namespace Stressor.Core.UnitTests;

public sealed class HttpCustomHeadersTests
{
    [Fact]
    public void Should_ThrowTemplateValidationException_When_ContentLengthHeader()
    {
        var ex = Assert.Throws<TemplateValidationException>(() =>
            HttpCustomHeaders.ValidateForMethod(HttpMethod.Post, "Content-Length", "0"));

        Assert.Contains("Content-Length", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Should_ThrowTemplateValidationException_When_ApplyIncludesContentLength()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://example.com/");
        request.Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");

        var ex = Assert.Throws<TemplateValidationException>(() =>
            HttpCustomHeaders.Apply(request, new Dictionary<string, string> { ["Content-Length"] = "0" }));

        Assert.Contains("Content-Length", ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Should_ThrowTemplateValidationException_When_HeaderNameIsEmptyOrWhitespace(string name)
    {
        Assert.Throws<TemplateValidationException>(() => HttpCustomHeaders.ValidateHeaderName(name));
    }

    [Fact]
    public void Should_ApplyContentEncodingToContentHeaders_When_PostWithBody()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://example.com/");
        request.Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");

        HttpCustomHeaders.Apply(request, new Dictionary<string, string> { ["Content-Encoding"] = "gzip" });

        Assert.True(request.Content.Headers.TryGetValues("Content-Encoding", out var values));
        Assert.Equal("gzip", Assert.Single(values));
    }
}
