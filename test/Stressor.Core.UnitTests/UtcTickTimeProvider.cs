namespace Stressor.Core.UnitTests;

using System.Diagnostics;

/// <summary>Base fake time whose timestamps advance in lockstep with <see cref="GetUtcNow"/>.</summary>
public abstract class UtcTickTimeProvider : TimeProvider
{
    private static readonly double TimestampTicksPerTimeSpanTick =
        (double)Stopwatch.Frequency / TimeSpan.TicksPerSecond;

    private long _timestamp;

    protected UtcTickTimeProvider(DateTimeOffset? utcNow = null)
    {
        UtcNow = utcNow ?? new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    }

    protected DateTimeOffset UtcNow { get; set; }

    public override DateTimeOffset GetUtcNow() => UtcNow;

    public override long GetTimestamp() => _timestamp;

    protected void Advance(TimeSpan amount)
    {
        UtcNow += amount;
        _timestamp += (long)(amount.Ticks * TimestampTicksPerTimeSpanTick);
    }
}
