namespace Stressor.Core;

/// <summary>Returns a fixed UUID for every request.</summary>
public sealed class FixedUuidGenerator : IUuidGenerator
{
    private readonly Guid _value;

    /// <summary>Creates a generator that always returns the given UUID.</summary>
    public FixedUuidGenerator(Guid value)
    {
        _value = value;
    }

    /// <inheritdoc />
    public Guid Next() => _value;
}
