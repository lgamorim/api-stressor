namespace Stressor.Core.UnitTests;

using Stressor.Core;

public sealed class TemplateCompilerTests
{
    [Fact]
    public void Should_SubstituteEnvironmentVariable_When_CompilingTemplate()
    {
        var parsed = TemplateParser.Parse("tok-${TOKEN}");
        var environment = new FakeEnvironmentVariableReader(new Dictionary<string, string> { ["TOKEN"] = "abc" });

        var compiled = TemplateCompiler.CompileEnvironment(parsed, environment, jsonEscapeReplacementValues: false);

        Assert.Collection(
            compiled.Segments,
            s => Assert.Equal(new LiteralTemplateSegment("tok-"), s),
            s => Assert.Equal(new LiteralTemplateSegment("abc"), s));
    }

    [Fact]
    public void Should_ThrowTemplateValidationException_When_EnvironmentVariableMissing()
    {
        var parsed = TemplateParser.Parse("${MISSING}");
        var environment = new FakeEnvironmentVariableReader();

        var ex = Assert.Throws<TemplateValidationException>(() =>
            TemplateCompiler.CompileEnvironment(parsed, environment, jsonEscapeReplacementValues: false));

        Assert.Contains("MISSING", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Should_JsonEscapeEnvironmentValue_When_CompilingForJsonBody()
    {
        var parsed = TemplateParser.Parse("${TOKEN}");
        var environment = new FakeEnvironmentVariableReader(new Dictionary<string, string> { ["TOKEN"] = "a\"b" });

        var compiled = TemplateCompiler.CompileEnvironment(parsed, environment, jsonEscapeReplacementValues: true);

        Assert.Collection(
            compiled.Segments,
            s => Assert.Equal(new LiteralTemplateSegment("a\\\"b"), s));
    }
}
