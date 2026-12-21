namespace Stressor.Core.UnitTests;

public class StressTestScenarioJsonTests
{
    [Fact]
    public void Should_ThrowWithUnknownPropertyName_When_ScenarioContainsUnknownKey()
    {
        const string json = """
            {
              "url": "https://example.com",
              "cylces": 60
            }
            """;

        var exception = Assert.Throws<StressTestScenarioValidationException>(() =>
            StressTestScenarioJson.Deserialize(json));

        Assert.Contains("cylces", exception.Message, StringComparison.Ordinal);
        Assert.Contains("unknown", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("""{"requests": "10"}""", "requests", "number")]
    [InlineData("""{"batch": 1.5}""", "batch", "number")]
    public void Should_ThrowWithPropertyPathAndExpectedType_When_ValueHasWrongType(
        string json,
        string propertyPath,
        string expectedType)
    {
        var exception = Assert.Throws<StressTestScenarioValidationException>(() =>
            StressTestScenarioJson.Deserialize(json));

        Assert.Contains(propertyPath, exception.Message, StringComparison.Ordinal);
        Assert.Contains(expectedType, exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("valid JSON", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Should_KeepValidJsonMessage_When_SyntaxInvalid()
    {
        const string json = "{ not json";

        var exception = Assert.Throws<StressTestScenarioValidationException>(() =>
            StressTestScenarioJson.Deserialize(json));

        Assert.Contains("valid JSON", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("10")]
    [InlineData("\"scenario\"")]
    public void Should_ThrowJsonObjectMessage_When_RootIsNotAnObject(string json)
    {
        var exception = Assert.Throws<StressTestScenarioValidationException>(() =>
            StressTestScenarioJson.Deserialize(json));

        Assert.Contains("JSON object", exception.Message, StringComparison.Ordinal);
    }
}
