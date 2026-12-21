namespace Stressor.Core;

/// <summary>Reads JSON stress-test scenario files from disk.</summary>
public sealed class JsonStressTestScenarioReader : IStressTestScenarioReader
{
    /// <inheritdoc />
    public async Task<StressTestScenarioDocument> ReadAsync(string filePath, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException($"Scenario config file not found: {filePath}", filePath);
        }

        var content = await File.ReadAllTextAsync(filePath, cancellationToken).ConfigureAwait(false);

        if (string.IsNullOrWhiteSpace(content))
        {
            throw new StressTestScenarioValidationException("Scenario config file is empty or contains only whitespace.");
        }

        return StressTestScenarioJson.Deserialize(content);
    }
}
