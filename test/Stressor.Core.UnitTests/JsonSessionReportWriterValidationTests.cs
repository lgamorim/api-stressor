namespace Stressor.Core.UnitTests;

public class JsonSessionReportWriterValidationTests
{
    [Fact]
    public async Task Should_ThrowArgumentException_When_PathEmpty()
    {
        var writer = new JsonSessionReportWriter(TimeProvider.System);
        var report = new SessionReport(CreateOptions(), [], false);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            writer.WriteAsync(report, "  ", 0, "1.0.0-beta", TestCancellation.Token));
    }

    private static StressTestOptions CreateOptions() =>
        new("https://example.com", "payload.json", HttpMethod.Post, 1, TimeSpan.FromSeconds(1), 1);
}
