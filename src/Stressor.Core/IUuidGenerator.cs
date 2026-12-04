namespace Stressor.Core;

/// <summary>Generates UUIDs for per-request template substitution.</summary>
public interface IUuidGenerator
{
    /// <summary>Returns a new UUID for the current request.</summary>
    Guid Next();
}
