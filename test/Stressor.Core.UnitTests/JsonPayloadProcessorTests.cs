namespace Stressor.Core.UnitTests;

using Stressor.Core;

public sealed class JsonPayloadProcessorTests
{
    [Fact]
    public void Should_ParseSingleBody_When_UnquotedEnvironmentNumber()
    {
        var environment = new FakeEnvironmentVariableReader(new Dictionary<string, string> { ["AMOUNT"] = "5" });

        var result = JsonPayloadProcessor.Process("""{"amount": ${AMOUNT}}""", environment);

        Assert.Single(result.Payloads);
        Assert.Equal("""{"amount": 5}""", result.Payloads[0]);
        Assert.Contains("AMOUNT", result.EnvironmentVariableNames);
    }

    [Fact]
    public void Should_ParseEnvelopeElement_When_UnquotedEnvironmentNumber()
    {
        var environment = new FakeEnvironmentVariableReader(new Dictionary<string, string> { ["AMOUNT"] = "5" });

        var result = JsonPayloadProcessor.Process("""{"payloads":[{"amount": ${AMOUNT}}]}""", environment);

        Assert.Single(result.Payloads);
        Assert.Equal("""{"amount": 5}""", result.Payloads[0]);
    }

    [Fact]
    public void Should_RemainValidJson_When_EnvironmentValueContainsQuotesOrBackslashes()
    {
        var environment = new FakeEnvironmentVariableReader(new Dictionary<string, string> { ["TOKEN"] = """a"b\c""" });

        var result = JsonPayloadProcessor.Process("""{"token": "${TOKEN}"}""", environment);

        Assert.Equal("""{"token": "a\"b\\c"}""", result.Payloads[0]);
    }

    [Fact]
    public void Should_ThrowTemplateValidationException_When_EnvironmentVariableUnset()
    {
        var environment = new FakeEnvironmentVariableReader();

        var ex = Assert.Throws<TemplateValidationException>(() =>
            JsonPayloadProcessor.Process("""{"amount": ${AMOUNT}}""", environment));

        Assert.Contains("AMOUNT", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("5", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Should_ThrowJsonPayloadValidationException_When_UnquotedBuiltInPlaceholder()
    {
        var environment = new FakeEnvironmentVariableReader();

        var ex = Assert.Throws<JsonPayloadValidationException>(() =>
            JsonPayloadProcessor.Process("""{"sessionIndex": {{sessionIndex}}}""", environment));

        Assert.Contains("inside JSON strings", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Should_KeepBuiltInUnresolved_When_QuotedBuiltInPlaceholder()
    {
        var environment = new FakeEnvironmentVariableReader();

        var result = JsonPayloadProcessor.Process("""{"sessionIndex": "{{sessionIndex}}"}""", environment);

        Assert.Equal("""{"sessionIndex": "{{sessionIndex}}"}""", result.Payloads[0]);
    }
}
