namespace Stressor.Core.UnitTests;

/// <summary>
/// Cancels the linked <see cref="CancellationTokenSource"/> on the Nth <see cref="CreateTimer"/> call
/// without invoking the timer callback, so <c>Task.Delay</c> remains pending when cancellation fires.
/// </summary>
public sealed class CancellingOnNthDelayTimeProvider : UtcTickTimeProvider
{
    private readonly CancellationTokenSource _cancellationTokenSource;
    private readonly int _cancelOnDelayNumber;

    public CancellingOnNthDelayTimeProvider(CancellationTokenSource cancellationTokenSource, int cancelOnDelayNumber)
        : base()
    {
        _cancellationTokenSource = cancellationTokenSource;
        _cancelOnDelayNumber = cancelOnDelayNumber;
    }

    public List<TimeSpan> Delays { get; } = [];

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        Delays.Add(dueTime);
        var delayNumber = Delays.Count;

        if (delayNumber == _cancelOnDelayNumber)
        {
            _cancellationTokenSource.Cancel();
            return new NoOpTimer();
        }

        Advance(dueTime);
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
