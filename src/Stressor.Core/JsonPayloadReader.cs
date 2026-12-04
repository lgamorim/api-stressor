namespace Stressor.Core;

/// <summary>Reads JSON payload files from disk.</summary>
public sealed class JsonPayloadReader(IEnvironmentVariableReader environment) : IJsonPayloadReader
{
    private readonly IEnvironmentVariableReader _environment = environment;

    /// <inheritdoc />
    public async Task<JsonPayloadReadResult> ReadAsync(string filePath, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException($"Payload file not found: {filePath}", filePath);
        }

        var content = await File.ReadAllTextAsync(filePath, cancellationToken).ConfigureAwait(false);
        return JsonPayloadProcessor.Process(content, _environment);
    }
}
