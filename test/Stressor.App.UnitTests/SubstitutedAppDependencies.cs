namespace Stressor.App.UnitTests;

using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Stressor.Core;
using Stressor.Core.UnitTests;

/// <summary>Substitutes file-backed services so app runner unit tests avoid disk I/O.</summary>
internal sealed class SubstitutedAppDependencies
{
    public SubstitutedAppDependencies(IStressTestRunner? stressTestRunner = null)
    {
        StressTestRunner = stressTestRunner ?? Substitute.For<IStressTestRunner>();
        ScenarioReader = Substitute.For<IStressTestScenarioReader>();
        HeadersReader = Substitute.For<IHttpHeadersReader>();
        PayloadReader = Substitute.For<IJsonPayloadReader>();
        ReportWriter = Substitute.For<IJsonSessionReportWriter>();

        ReportWriter.WriteAsync(
                Arg.Any<SessionReport>(),
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        PayloadReader.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(JsonPayloadReadTestHelper.Result(["{}"], []));
    }

    public IStressTestRunner StressTestRunner { get; }

    public IStressTestScenarioReader ScenarioReader { get; }

    public IHttpHeadersReader HeadersReader { get; }

    public IJsonPayloadReader PayloadReader { get; }

    public IJsonSessionReportWriter ReportWriter { get; }

    public IServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddStressorCore();
        services.AddHttpClient("stressor");
        services.AddSingleton(StressTestRunner);
        services.AddSingleton(ScenarioReader);
        services.AddSingleton(HeadersReader);
        services.AddSingleton(PayloadReader);
        services.AddSingleton(ReportWriter);
        return services.BuildServiceProvider();
    }
}
