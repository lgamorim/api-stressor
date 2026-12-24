namespace Stressor.Core.IntegrationTests;

using System.Text.Json;

public class JsonSessionReportWriterTests : IDisposable
{
    private readonly IntegrationTestTempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();
    [Fact]
    public async Task Should_WriteValidJson_When_ReportProvided()
    {
        var reportPath = _temp.GetUniquePath("report.json");
        var writer = new JsonSessionReportWriter(TimeProvider.System);
        var options = CreateOptions() with
        {
            Auth = "Bearer secret",
            Headers = new Dictionary<string, string> { ["X-Api-Key"] = "abc123" }
        };
        var report = new SessionReport(
            options,
            [new RequestOutcome(1, 1, true, false, 200, TimeSpan.FromMilliseconds(45), null)],
            false);

        await writer.WriteAsync(report, reportPath, 0, "1.0.0-beta", TestCancellation.Token);

        var json = await File.ReadAllTextAsync(reportPath, TestCancellation.Token);
        using var document = JsonDocument.Parse(json);
        Assert.Equal(1, document.RootElement.GetProperty("schemaVersion").GetInt32());
        Assert.Equal("1.0.0-beta", document.RootElement.GetProperty("stressorVersion").GetString());
        Assert.Equal(0, document.RootElement.GetProperty("exitCode").GetInt32());
        Assert.False(document.RootElement.GetProperty("wasCancelled").GetBoolean());
        Assert.DoesNotContain("secret", json, StringComparison.Ordinal);
        Assert.DoesNotContain("abc123", json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Should_CreateParentDirectory_When_Missing()
    {
        var reportPath = _temp.GetUniquePath(Path.Combine("nested", "report.json"));
        var writer = new JsonSessionReportWriter(TimeProvider.System);
        var report = new SessionReport(CreateOptions(), [], false);

        await writer.WriteAsync(report, reportPath, 0, "1.0.0-beta", TestCancellation.Token);

        Assert.True(File.Exists(reportPath));
    }

    [Fact]
    public async Task Should_OverwriteExistingFile_When_PathExists()
    {
        var reportPath = _temp.GetUniquePath("report.json");
        await File.WriteAllTextAsync(reportPath, "old", TestCancellation.Token);

        var writer = new JsonSessionReportWriter(TimeProvider.System);
        var report = new SessionReport(
            CreateOptions(),
            [new RequestOutcome(1, 1, false, false, 500, TimeSpan.Zero, "error")],
            false);

        await writer.WriteAsync(report, reportPath, 1, "1.0.0-beta", TestCancellation.Token);

        var json = await File.ReadAllTextAsync(reportPath, TestCancellation.Token);
        Assert.Contains("\"exitCode\": 1", json, StringComparison.Ordinal);
        Assert.DoesNotContain("old", json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Should_WriteMaskedUrl_When_ConfigurationContainsSecrets()
    {
        var reportPath = _temp.GetUniquePath("report.json");
        var writer = new JsonSessionReportWriter(TimeProvider.System);
        var options = CreateOptions() with { Url = "https://user:pass@host/path?api_key=abc&page=2" };
        var report = new SessionReport(
            options,
            [new RequestOutcome(1, 1, true, false, 200, TimeSpan.FromMilliseconds(45), null)],
            false);

        await writer.WriteAsync(report, reportPath, 0, "1.0.0-beta", TestCancellation.Token);

        var json = await File.ReadAllTextAsync(reportPath, TestCancellation.Token);
        using var document = JsonDocument.Parse(json);
        Assert.Equal(
            "https://***@host/path?api_key=***&page=***",
            document.RootElement.GetProperty("configuration").GetProperty("url").GetString());
        Assert.DoesNotContain("user:pass", json, StringComparison.Ordinal);
        Assert.DoesNotContain("api_key=abc", json, StringComparison.Ordinal);
        Assert.Equal(1, document.RootElement.GetProperty("schemaVersion").GetInt32());
    }

    private static StressTestOptions CreateOptions() =>
        new("https://example.com", "payload.json", HttpMethod.Post, 1, TimeSpan.FromSeconds(1), 1);
}
