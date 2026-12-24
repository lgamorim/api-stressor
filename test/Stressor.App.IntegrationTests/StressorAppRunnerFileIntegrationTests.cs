namespace Stressor.App.IntegrationTests;

using Microsoft.Extensions.DependencyInjection;
using Stressor.App;
using Stressor.Core;
using Stressor.Core.UnitTests;

public sealed class StressorAppRunnerFileIntegrationTests : IDisposable
{
    private readonly IntegrationTestTempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public async Task Should_ReturnExitCodeOne_When_MissingEnvironmentVariableInPayload()
    {
        var payloadPath = await WritePayloadAsync("""{"t":"${MISSING_VAR}"}""");

        var exitCode = await new StressorAppRunner(CreateIntegrationProvider()).RunAsync(
            ["--url", "https://example.com", "--payload", payloadPath, "--requests", "1", "--interval", "1s", "--dry-run"],
            TestCancellation.Token);

        Assert.Equal(1, exitCode);
    }

    [Fact]
    public async Task Should_AcceptDryRun_When_UrlAndPayloadUseEnvironmentPlaceholders()
    {
        var payloadPath = await WritePayloadAsync("""{"amount": ${AMOUNT}}""");

        Environment.SetEnvironmentVariable("AMOUNT", "5");
        Environment.SetEnvironmentVariable("BASE_URL", "https://example.com");
        try
        {
            var exitCode = await new StressorAppRunner(CreateIntegrationProvider()).RunAsync(
                [
                    "--url", "${BASE_URL}/orders",
                    "--payload", payloadPath,
                    "--requests", "1",
                    "--interval", "1s",
                    "--cycles", "1",
                    "--dry-run"
                ],
                TestCancellation.Token);

            Assert.Equal(0, exitCode);
        }
        finally
        {
            Environment.SetEnvironmentVariable("AMOUNT", null);
            Environment.SetEnvironmentVariable("BASE_URL", null);
        }
    }

    private static ServiceProvider CreateIntegrationProvider()
    {
        var services = new ServiceCollection();
        services.AddStressorCore();
        services.AddHttpClient("stressor");
        return services.BuildServiceProvider();
    }

    private async Task<string> WritePayloadAsync(string content)
    {
        var path = _temp.GetUniquePath("payload.json");
        await File.WriteAllTextAsync(path, content, TestCancellation.Token);
        return path;
    }
}
