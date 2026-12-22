namespace Stressor.Core.UnitTests;

/// <summary>Advances time by the requested delay plus a fixed overshoot when a timer fires.</summary>
public sealed class OvershootingDelayTimeProvider : UtcTickTimeProvider
{
    private readonly TimeSpan _overshootPerDelay;

    public OvershootingDelayTimeProvider(TimeSpan overshootPerDelay)
        : base()
    {
        _overshootPerDelay = overshootPerDelay;
    }

    public List<TimeSpan> Delays { get; } = [];

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        Delays.Add(dueTime);
        Advance(dueTime + _overshootPerDelay);
        callback(state);
        return new NoOpTimer();
    }

    private sealed class NoOpTimer : ITimer
    {
        public bool Change(TimeSpan dueTime, TimeSpan period) => true;

        public void Dispose()
        {
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
