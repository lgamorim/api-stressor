namespace Stressor.Core;

/// <summary>Generates random UUIDs using <see cref="Guid.NewGuid"/>.</summary>
public sealed class RandomUuidGenerator : IUuidGenerator
{
    /// <inheritdoc />
    public Guid Next() => Guid.NewGuid();
}
