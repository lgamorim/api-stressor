namespace Stressor.Core;

internal sealed class SessionProgressCounters
{
    private int _completedRequests;
    private int _succeeded;
    private int _failed;
    private int _cancelled;
    private int _completedWaves;
    private readonly LoadMode _loadMode;
    private readonly int _batchSize;
    private readonly Dictionary<int, int> _nonCancelledPerCycle = new();
    private readonly object _waveLock = new();

    public SessionProgressCounters(LoadMode loadMode, int batchSize)
    {
        _loadMode = loadMode;
        _batchSize = batchSize;
    }

    public void Record(RequestOutcome outcome)
    {
        Interlocked.Increment(ref _completedRequests);
        if (outcome.IsSuccess)
        {
            Interlocked.Increment(ref _succeeded);
        }

        if (outcome.IsCancelled)
        {
            Interlocked.Increment(ref _cancelled);
        }
        else if (!outcome.IsSuccess)
        {
            Interlocked.Increment(ref _failed);
        }

        if (_loadMode == LoadMode.Batch && !outcome.IsCancelled)
        {
            lock (_waveLock)
            {
                _nonCancelledPerCycle.TryGetValue(outcome.CycleNumber, out var count);
                var oldWaves = ThroughputCalculator.CountCompletedWavesInCycle(count, _batchSize);
                count++;
                _nonCancelledPerCycle[outcome.CycleNumber] = count;
                var newWaves = ThroughputCalculator.CountCompletedWavesInCycle(count, _batchSize);
                Interlocked.Add(ref _completedWaves, newWaves - oldWaves);
            }
        }
    }

    public SessionProgressCounterSnapshot ReadSnapshot() =>
        new(
            Volatile.Read(ref _completedRequests),
            Volatile.Read(ref _succeeded),
            Volatile.Read(ref _failed),
            Volatile.Read(ref _cancelled),
            Volatile.Read(ref _completedWaves));
}

internal readonly record struct SessionProgressCounterSnapshot(
    int CompletedRequests,
    int Succeeded,
    int Failed,
    int Cancelled,
    int CompletedWaves);
