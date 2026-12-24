namespace Stressor.Core.IntegrationTests;

using System.Text.Json;
using NSubstitute;

public sealed class TemplateSecretLeakJsonReportIntegrationTests : IDisposable
{
    private const string Secret = "s3cr3t";

    private readonly IntegrationTestTempDirectory _temp = new();
    private readonly IJsonPayloadReader _payloadReader = Substitute.For<IJsonPayloadReader>();
    private readonly IHttpStressTestClient _httpClient = Substitute.For<IHttpStressTestClient>();
    private readonly RecordingTimeProvider _timeProvider = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public async Task Should_OmitEnvironmentSecretFromJsonReport_When_TemplatesUseToken()
    {
        var reporter = Substitute.For<IConsoleSessionReporter>();
        var runner = CreateRunner(reporter);
        ConfigureHappyPath();
        var reportPath = _temp.GetUniquePath("report.json");

        var report = await runner.RunAsync(CreateTemplatedOptions(), TestCancellation.Token);
        var writer = new JsonSessionReportWriter(TimeProvider.System);
        await writer.WriteAsync(report, reportPath, 0, "1.0.0-beta", TestCancellation.Token);

        var json = await File.ReadAllTextAsync(reportPath, TestCancellation.Token);
        Assert.DoesNotContain(Secret, json, StringComparison.Ordinal);
        using var document = JsonDocument.Parse(json);
        Assert.True(document.RootElement.GetProperty("configuration").GetProperty("authConfigured").GetBoolean());
    }

    private void ConfigureHappyPath()
    {
        _payloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result(["{\"token\":\"${TOKEN}\"}"], ["TOKEN"]));

        _httpClient.SendAsync(
                Arg.Any<StressTestOptions>(),
                Arg.Any<ResolvedHttpRequest>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var cycle = call.ArgAt<int>(2);
                var request = call.ArgAt<int>(3);
                return Task.FromResult(new RequestOutcome(cycle, request, true, false, 200, TimeSpan.Zero, null));
            });
    }

    private StressTestRunner CreateRunner(IConsoleSessionReporter reporter)
    {
        var environment = new FakeEnvironmentVariableReader(new Dictionary<string, string>
        {
            ["USER"] = "svc",
            ["TOKEN"] = Secret
        });

        return new StressTestRunner(
            _payloadReader,
            _httpClient,
            reporter,
            _timeProvider,
            new StressTestTemplatePreparer(),
            new RequestTemplateRenderer(),
            new RandomUuidGenerator(),
            environment);
    }

    private static StressTestOptions CreateTemplatedOptions() =>
        new(
            "https://${USER}:${TOKEN}@api.example.com/resource?api_key=${TOKEN}",
            "payload.json",
            HttpMethod.Post,
            1,
            TimeSpan.FromSeconds(1),
            1)
        {
            Auth = "Bearer ${TOKEN}",
            Headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["X-Api-Key"] = "${TOKEN}"
            }
        };
}
