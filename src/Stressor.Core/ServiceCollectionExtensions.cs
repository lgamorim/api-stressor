namespace Stressor.Core;

using Microsoft.Extensions.DependencyInjection;

/// <summary>Dependency-injection registration for stressor core services.</summary>
public static class ServiceCollectionExtensions
{
    /// <summary>Registers core stressor services with the service collection.</summary>
    public static IServiceCollection AddStressorCore(this IServiceCollection services)
    {
        services.AddSingleton<IJsonPayloadReader, JsonPayloadReader>();
        services.AddSingleton<IStressTestScenarioReader, JsonStressTestScenarioReader>();
        services.AddSingleton<IHttpHeadersReader, JsonHttpHeadersReader>();
        services.AddSingleton<IHttpStressTestClient, HttpStressTestClient>();
        services.AddSingleton<IStressTestRunner, StressTestRunner>();
        services.AddSingleton<IConsoleSessionReporter, ConsoleSessionReporter>();
        services.AddSingleton<IJsonSessionReportWriter, JsonSessionReportWriter>();
        services.AddSingleton<IEnvironmentVariableReader, ProcessEnvironmentVariableReader>();
        services.AddSingleton<IUuidGenerator, RandomUuidGenerator>();
        services.AddSingleton<IRequestTemplateRenderer, RequestTemplateRenderer>();
        services.AddSingleton<StressTestTemplatePreparer>();
        services.AddSingleton(TimeProvider.System);
        return services;
    }
}
