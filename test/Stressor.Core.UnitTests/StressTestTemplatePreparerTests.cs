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
            preparer.Prepare(options, ["${X}"], environment));

        Assert.Contains("valid JSON", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Should_ThrowTemplateValidationException_When_UrlIsNotHttpOrHttpsAfterSubstitution()
    {
        var options = CreateOptions() with { Url = new Uri("ftp://example.com/resource", UriKind.Absolute) };
        var preparer = new StressTestTemplatePreparer();
        var environment = new FakeEnvironmentVariableReader();

        var ex = Assert.Throws<TemplateValidationException>(() =>
            preparer.Prepare(options, ["{}"], environment));

        Assert.Contains("http", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Should_ThrowTemplateValidationException_When_UrlBecomesFtpAfterEnvironmentSubstitution()
    {
        Assert.True(Uri.TryCreate("file://example.com/${PATH}", UriKind.Absolute, out var url));
        var options = CreateOptions() with { Url = url };
        var preparer = new StressTestTemplatePreparer();
        var environment = new FakeEnvironmentVariableReader(new Dictionary<string, string> { ["PATH"] = "resource" });

        var ex = Assert.Throws<TemplateValidationException>(() =>
            preparer.Prepare(options, ["{}"], environment));

        Assert.Contains("http", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    private static StressTestOptions CreateOptions() =>
        new(new Uri("https://example.com"), "payload.json", HttpMethod.Post, 1, TimeSpan.FromSeconds(1), 1);
}
