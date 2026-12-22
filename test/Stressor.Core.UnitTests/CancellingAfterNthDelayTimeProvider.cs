namespace Stressor.Core.UnitTests;

public sealed class CancellingAfterNthDelayTimeProvider : UtcTickTimeProvider
{
    private readonly CancellationTokenSource _cancellationTokenSource;
    private readonly int _cancelAfterDelayCount;

    public CancellingAfterNthDelayTimeProvider(CancellationTokenSource cancellationTokenSource, int cancelAfterDelayCount)
        : base()
    {
        _cancellationTokenSource = cancellationTokenSource;
        _cancelAfterDelayCount = cancelAfterDelayCount;
    }

    public List<TimeSpan> Delays { get; } = [];

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        Delays.Add(dueTime);
        callback(state);

        if (Delays.Count == _cancelAfterDelayCount)
        {
            _cancellationTokenSource.Cancel();
        }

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
