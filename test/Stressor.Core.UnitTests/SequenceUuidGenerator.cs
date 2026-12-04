namespace Stressor.Core.UnitTests;

using Stressor.Core;

internal sealed class SequenceUuidGenerator : IUuidGenerator
{
    private readonly Queue<Guid> _guids;

    public SequenceUuidGenerator(params Guid[] guids)
    {
        _guids = new Queue<Guid>(guids);
    }

    public Guid Next() =>
        _guids.Count > 0 ? _guids.Dequeue() : Guid.NewGuid();
}
