namespace Stressor.Core;

using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>Deserializes in-memory JSON scenario config content.</summary>
public static class StressTestScenarioJson
{
    private static readonly JsonSerializerOptions SerializerOptions = CreateSerializerOptions();

    /// <summary>Parses a JSON object into a <see cref="StressTestScenarioDocument"/>.</summary>
    public static StressTestScenarioDocument Deserialize(string content)
    {
        try
        {
            var document = JsonSerializer.Deserialize<StressTestScenarioDocument>(content, SerializerOptions);
            return document ?? throw new StressTestScenarioValidationException("Scenario config file does not contain a JSON object.");
        }
        catch (JsonException ex) when (IsUnmappedMemberException(ex))
        {
            var propertyName = TryGetUnmappedPropertyName(ex.Message)
                ?? ex.Path
                ?? "property";
            throw new StressTestScenarioValidationException(
                $"Scenario config file contains unknown property '{propertyName}'.",
                ex);
        }
        catch (JsonException ex) when (IsTypeMismatch(ex))
        {
            throw new StressTestScenarioValidationException(FormatTypeMismatchMessage(ex), ex);
        }
        catch (JsonException ex)
        {
            throw new StressTestScenarioValidationException("Scenario config file does not contain valid JSON.", ex);
        }
    }

    internal static JsonSerializerOptions CreateSerializerOptions() =>
        new()
        {
            PropertyNameCaseInsensitive = true,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
        };

    private static bool IsUnmappedMemberException(JsonException ex) =>
        ex.Message.Contains("could not be mapped", StringComparison.Ordinal);

    private static bool IsTypeMismatch(JsonException ex) =>
        !string.IsNullOrEmpty(ex.Path)
        && ex.Message.Contains("could not be converted", StringComparison.Ordinal);

    private static string FormatTypeMismatchMessage(JsonException ex)
    {
        if (IsRootLevelTypeMismatch(ex.Path))
        {
            return "Scenario config file does not contain a JSON object.";
        }

        var path = ex.Path ?? string.Empty;
        var propertyName = path.TrimStart('$').TrimStart('.');
        var expectedType = TryGetExpectedTypeLabel(propertyName) ?? "a compatible JSON value";
        return $"Scenario config property '{propertyName}' must be {expectedType}.";
    }

    private static bool IsRootLevelTypeMismatch(string? path) =>
        string.IsNullOrEmpty(path)
        || string.Equals(path, "$", StringComparison.Ordinal);

    private static string? TryGetUnmappedPropertyName(string message)
    {
        const string prefix = "The JSON property '";
        var start = message.IndexOf(prefix, StringComparison.Ordinal);
        if (start < 0)
        {
            return null;
        }

        start += prefix.Length;
        var end = message.IndexOf('\'', start);
        return end > start ? message[start..end] : null;
    }

    private static string? TryGetExpectedTypeLabel(string jsonPropertyName)
    {
        var property = typeof(StressTestScenarioDocument)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .FirstOrDefault(candidate =>
                string.Equals(
                    JsonNamingPolicy.CamelCase.ConvertName(candidate.Name),
                    jsonPropertyName,
                    StringComparison.OrdinalIgnoreCase));

        if (property is null)
        {
            return null;
        }

        var propertyType = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
        return propertyType switch
        {
            _ when propertyType == typeof(string) => "a string",
            _ when propertyType == typeof(int) => "a number",
            _ when propertyType == typeof(bool) => "a boolean",
            _ when propertyType == typeof(int[]) => "an array of numbers",
            _ when propertyType.IsGenericType
                 && propertyType.GetGenericTypeDefinition() == typeof(Dictionary<,>)
                 && propertyType.GetGenericArguments()[1] == typeof(string) => "an object with string values",
            _ => null
        };
    }
}
