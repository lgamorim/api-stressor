namespace Stressor.Core;

using System.Globalization;

/// <summary>Formats throughput rates for console output.</summary>
public static class ThroughputFormatter
{
    /// <summary>Formats requests per second with one decimal place, or N/A when unknown.</summary>
    public static string FormatRequestsPerSecond(double? requestsPerSecond) =>
        FormatRate(requestsPerSecond, "req/s");

    /// <summary>Formats waves per second with one decimal place, or N/A when unknown.</summary>
    public static string FormatWavesPerSecond(double? wavesPerSecond) =>
        FormatRate(wavesPerSecond, "waves/s");

    private static string FormatRate(double? rate, string unit) =>
        rate is null
            ? "N/A"
            : $"{rate.Value.ToString("F1", CultureInfo.InvariantCulture)} {unit}";
}
