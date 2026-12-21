namespace Stressor.Core;

/// <summary>Merges scenario config files with explicit CLI overrides.</summary>
public static class StressTestConfigurationMerger
{
    /// <summary>
    /// Merges a scenario document with CLI overrides. Explicit CLI values win.
    /// Payload paths from the config file are resolved relative to the config file directory.
    /// </summary>
    public static StressTestConfigurationValues Merge(
        StressTestScenarioDocument? document,
        string? configFilePath,
        StressTestCliOverrides cli)
    {
        var values = new StressTestConfigurationValues();

        if (document is not null)
        {
            values = values with
            {
                Url = document.Url,
                Payload = ResolvePayloadPath(document.Payload, configFilePath, fromConfig: true),
                Method = document.Method ?? values.Method,
                Requests = document.Requests,
                Interval = document.Interval,
                Cycles = document.Cycles ?? values.Cycles,
                Auth = document.Auth,
                Headers = document.Headers is null
                    ? values.Headers
                    : HttpHeadersMerger.Merge(values.Headers, document.Headers),
                ExpectStatus = document.ExpectStatus is null
                    ? values.ExpectStatus
                    : new HashSet<int>(document.ExpectStatus),
                Verbose = document.Verbose,
                Load = document.Load ?? values.Load,
                Batch = document.Batch ?? values.Batch,
                Timeout = document.Timeout ?? values.Timeout,
                CycleInterval = document.CycleInterval ?? values.CycleInterval,
                Report = ResolveConfigRelativePath(document.Report, configFilePath, fromConfig: true),
                Duration = document.Duration,
                Warmup = document.Warmup,
                WarmupSpecified = document.Warmup is not null,
                CyclesSpecified = document.Cycles is not null,
                DurationSpecified = document.Duration is not null,
                Progress = document.Progress ?? values.Progress,
                ProgressSpecified = document.Progress is not null,
                DryRun = document.DryRun ?? values.DryRun,
                DryRunSpecified = document.DryRun is not null
            };
        }

        if (cli.IsSpecified(StressTestConfigurationOptionNames.Url) && cli.Url is not null)
        {
            values = values with { Url = cli.Url };
        }

        if (cli.IsSpecified(StressTestConfigurationOptionNames.Payload) && cli.Payload is not null)
        {
            values = values with { Payload = ResolvePayloadPath(cli.Payload, configFilePath, fromConfig: false) };
        }

        if (cli.IsSpecified(StressTestConfigurationOptionNames.Method) && cli.Method is not null)
        {
            values = values with { Method = cli.Method };
        }

        if (cli.IsSpecified(StressTestConfigurationOptionNames.Requests) && cli.Requests is not null)
        {
            values = values with { Requests = cli.Requests };
        }

        if (cli.IsSpecified(StressTestConfigurationOptionNames.Interval) && cli.Interval is not null)
        {
            values = values with { Interval = cli.Interval };
        }

        var cliCyclesSpecified = cli.IsSpecified(StressTestConfigurationOptionNames.Cycles) && cli.Cycles is not null;
        var cliDurationSpecified = cli.IsSpecified(StressTestConfigurationOptionNames.Duration) && cli.Duration is not null;

        if (cliCyclesSpecified && cliDurationSpecified && cli.Cycles is { } cliCyclesValue)
        {
            values = values with
            {
                Cycles = cliCyclesValue,
                CyclesSpecified = true,
                Duration = cli.Duration,
                DurationSpecified = true
            };
        }
        else if (cliCyclesSpecified && cli.Cycles is { } cyclesOverride)
        {
            values = values with
            {
                Cycles = cyclesOverride,
                CyclesSpecified = true,
                Duration = null,
                DurationSpecified = false
            };
        }
        else if (cliDurationSpecified)
        {
            values = values with
            {
                Duration = cli.Duration,
                DurationSpecified = true,
                CyclesSpecified = false
            };
        }

        if (cli.IsSpecified(StressTestConfigurationOptionNames.Warmup) && cli.Warmup is not null)
        {
            values = values with
            {
                Warmup = cli.Warmup,
                WarmupSpecified = true
            };
        }

        if (cli.IsSpecified(StressTestConfigurationOptionNames.Auth))
        {
            values = values with { Auth = cli.Auth };
        }

        if (cli.IsSpecified(StressTestConfigurationOptionNames.Verbose))
        {
            values = values with { Verbose = cli.Verbose };
        }

        if (cli.IsSpecified(StressTestConfigurationOptionNames.Load) && cli.Load is not null)
        {
            values = values with { Load = cli.Load };
        }

        if (cli.IsSpecified(StressTestConfigurationOptionNames.Batch) && cli.Batch is not null)
        {
            values = values with { Batch = cli.Batch.Value };
        }

        if (cli.IsSpecified(StressTestConfigurationOptionNames.Timeout) && cli.Timeout is not null)
        {
            values = values with { Timeout = cli.Timeout };
        }

        if (cli.IsSpecified(StressTestConfigurationOptionNames.CycleInterval) && cli.CycleInterval is not null)
        {
            values = values with { CycleInterval = cli.CycleInterval };
        }

        if (cli.IsSpecified(StressTestConfigurationOptionNames.Report) && cli.Report is not null)
        {
            values = values with { Report = ResolveConfigRelativePath(cli.Report, configFilePath, fromConfig: false) };
        }

        if (cli.IsSpecified(StressTestConfigurationOptionNames.Progress))
        {
            values = values with
            {
                Progress = cli.Progress,
                ProgressSpecified = true
            };
        }

        if (cli.IsSpecified(StressTestConfigurationOptionNames.DryRun))
        {
            values = values with
            {
                DryRun = cli.DryRun,
                DryRunSpecified = true
            };
        }

        return values;
    }

    internal static string? ResolveConfigRelativePath(string? path, string? configFilePath, bool fromConfig)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return path;
        }

        if (!fromConfig || Path.IsPathRooted(path) || string.IsNullOrWhiteSpace(configFilePath))
        {
            return path;
        }

        var configDirectory = Path.GetDirectoryName(Path.GetFullPath(configFilePath));
        if (string.IsNullOrEmpty(configDirectory))
        {
            return path;
        }

        return Path.GetFullPath(Path.Combine(configDirectory, path));
    }

    internal static string? ResolvePayloadPath(string? payloadPath, string? configFilePath, bool fromConfig) =>
        ResolveConfigRelativePath(payloadPath, configFilePath, fromConfig);
}
