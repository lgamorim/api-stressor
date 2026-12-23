namespace Stressor.Core.UnitTests;

using Stressor.Core;

public sealed class StressTestTemplatePreparerTests
{
    [Fact]
    public void Should_ThrowTemplateValidationException_When_PayloadInvalidJsonAfterSubstitution()
    {
        var options = CreateOptions();
        var preparer = new StressTestTemplatePreparer();
        var environment = new FakeEnvironmentVariableReader(new Dictionary<string, string> { ["X"] = "not-json" });

        var ex = Assert.Throws<TemplateValidationException>(() =>
            preparer.Prepare(options, ["${X}"], [], environment));

        Assert.Contains("valid JSON", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Should_ThrowTemplateValidationException_When_UrlIsNotHttpOrHttpsAfterSubstitution()
    {
        var options = CreateOptions() with { Url = "ftp://example.com/resource" };
        var preparer = new StressTestTemplatePreparer();
        var environment = new FakeEnvironmentVariableReader();

        var ex = Assert.Throws<TemplateValidationException>(() =>
            preparer.Prepare(options, ["{}"], [], environment));

        Assert.Contains("http", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Should_ThrowTemplateValidationException_When_UrlBecomesFtpAfterEnvironmentSubstitution()
    {
        var options = CreateOptions() with { Url = "${BASE_URL}/orders" };
        var preparer = new StressTestTemplatePreparer();
        var environment = new FakeEnvironmentVariableReader(new Dictionary<string, string> { ["BASE_URL"] = "ftp://example.com" });

        var ex = Assert.Throws<TemplateValidationException>(() =>
            preparer.Prepare(options, ["{}"], [], environment));

        Assert.Contains("http", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("${BASE_URL}/orders", "BASE_URL", "https://example.com")]
    [InlineData("https://${HOST}/x", "HOST", "api.example.com")]
    [InlineData("https://{{uuid}}.example.com/x", null, null)]
    public void Should_AcceptTemplatedUrl_When_ValidAfterSubstitution(string url, string? envName, string? envValue)
    {
        IReadOnlyDictionary<string, string>? env = envName is null
            ? null
            : new Dictionary<string, string> { [envName] = envValue! };
        var options = CreateOptions() with { Url = url };
        var preparer = new StressTestTemplatePreparer();
        var environment = new FakeEnvironmentVariableReader(env);

        var plan = preparer.Prepare(options, ["{}"], [], environment);

        Assert.NotNull(plan);
    }

    [Fact]
    public void Should_ThrowTemplateValidationException_When_UrlBecomesRelativeAfterSubstitution()
    {
        var options = CreateOptions() with { Url = "${BASE_URL}/orders" };
        var preparer = new StressTestTemplatePreparer();
        var environment = new FakeEnvironmentVariableReader(new Dictionary<string, string> { ["BASE_URL"] = "/api" });

        Assert.Throws<TemplateValidationException>(() =>
            preparer.Prepare(options, ["{}"], [], environment));
    }

    [Fact]
    public void Should_ThrowTemplateValidationException_When_PlainUrlIsInvalid()
    {
        var options = CreateOptions() with { Url = "not-a-valid-url" };
        var preparer = new StressTestTemplatePreparer();

        Assert.Throws<TemplateValidationException>(() =>
            preparer.Prepare(options, ["{}"], [], new FakeEnvironmentVariableReader()));
    }

    [Fact]
    public void Should_ThrowTemplateValidationException_When_ContentTypeIsInvalidMediaType()
    {
        var options = CreateOptions() with
        {
            Headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Content-Type"] = "json"
            }
        };
        var preparer = new StressTestTemplatePreparer();

        var ex = Assert.Throws<TemplateValidationException>(() =>
            preparer.Prepare(options, ["{}"], [], new FakeEnvironmentVariableReader()));

        Assert.Contains("Content-Type", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Should_ThrowTemplateValidationException_When_TemplatedContentTypeInvalidAfterSubstitution()
    {
        var options = CreateOptions() with
        {
            Headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Content-Type"] = "${MIME}"
            }
        };
        var preparer = new StressTestTemplatePreparer();
        var environment = new FakeEnvironmentVariableReader(new Dictionary<string, string> { ["MIME"] = "json" });

        var ex = Assert.Throws<TemplateValidationException>(() =>
            preparer.Prepare(options, ["{}"], [], environment));

        Assert.Contains("Content-Type", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Should_ThrowTemplateValidationException_When_ContentEncodingOnGet()
    {
        var options = CreateOptions() with
        {
            Method = HttpMethod.Get,
            Headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Content-Encoding"] = "gzip"
            }
        };
        var preparer = new StressTestTemplatePreparer();

        var ex = Assert.Throws<TemplateValidationException>(() =>
            preparer.Prepare(options, ["{}"], [], new FakeEnvironmentVariableReader()));

        Assert.Contains("Content-Encoding", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Should_ThrowTemplateValidationException_When_HeaderNameIsInvalid()
    {
        var options = CreateOptions() with
        {
            Headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["X Bad Header"] = "value"
            }
        };
        var preparer = new StressTestTemplatePreparer();

        Assert.Throws<TemplateValidationException>(() =>
            preparer.Prepare(options, ["{}"], [], new FakeEnvironmentVariableReader()));
    }

    [Fact]
    public void Should_ThrowTemplateValidationException_When_ContentLengthConfigured()
    {
        var options = CreateOptions() with
        {
            Headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Content-Length"] = "0"
            }
        };
        var preparer = new StressTestTemplatePreparer();

        var ex = Assert.Throws<TemplateValidationException>(() =>
            preparer.Prepare(options, ["{}"], [], new FakeEnvironmentVariableReader()));

        Assert.Contains("Content-Length", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Should_ThrowTemplateValidationException_When_UnterminatedEnvPlaceholderInsideJsonString()
    {
        var options = CreateOptions();
        var preparer = new StressTestTemplatePreparer();
        var environment = new FakeEnvironmentVariableReader(new Dictionary<string, string> { ["TOKEN"] = "abc" });

        var ex = Assert.Throws<TemplateValidationException>(() =>
            preparer.Prepare(options, ["{\"value\":\"prefix-${TOKEN"], [], environment));

        Assert.Contains("valid JSON", ex.Message, StringComparison.Ordinal);
    }

    private static StressTestOptions CreateOptions() =>
        new("https://example.com", "payload.json", HttpMethod.Post, 1, TimeSpan.FromSeconds(1), 1);
}
