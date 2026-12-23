namespace Stressor.Core.UnitTests;

using Stressor.Core;

public sealed class TemplateParserTests
{
    [Fact]
    public void Should_RecognizeEnvironmentVariablePlaceholder_When_TextContainsDollarBraceNameBrace()
    {
        var parsed = TemplateParser.Parse("prefix-${TOKEN}-suffix");

        Assert.Collection(
            parsed.Segments,
            s => Assert.Equal(new LiteralTemplateSegment("prefix-"), s),
            s => Assert.Equal(new EnvironmentTemplateSegment("TOKEN"), s),
            s => Assert.Equal(new LiteralTemplateSegment("-suffix"), s));
    }

    [Fact]
    public void Should_RecognizeBuiltInPlaceholder_When_TextContainsDoubleBraceUuid()
    {
        var parsed = TemplateParser.Parse("id={{uuid}}");

        Assert.Collection(
            parsed.Segments,
            s => Assert.Equal(new LiteralTemplateSegment("id="), s),
            s => Assert.Equal(new BuiltInTemplateSegment("uuid"), s));
    }

    [Fact]
    public void Should_ProduceLiteralDollarBrace_When_EnvEscapeUsed()
    {
        var parsed = TemplateParser.Parse("prefix$${not-a-var}suffix");

        Assert.Collection(
            parsed.Segments,
            s => Assert.Equal(new LiteralTemplateSegment("prefix${not-a-var}suffix"), s));
    }

    [Fact]
    public void Should_ProduceLiteralDoubleBrace_When_BuiltinEscapeUsed()
    {
        var parsed = TemplateParser.Parse("a{{{{b");

        Assert.Collection(
            parsed.Segments,
            s => Assert.Equal(new LiteralTemplateSegment("a{{b"), s));
    }

    [Fact]
    public void Should_ThrowTemplateValidationException_When_UnknownBuiltInReferenced()
    {
        var parsed = TemplateParser.Parse("{{foo}}");

        var ex = Assert.Throws<TemplateValidationException>(() => TemplateValidator.ValidateBuiltIns(parsed));

        Assert.Contains("foo", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Should_ReturnSingleLiteralSegment_When_TextHasNoPlaceholders()
    {
        var parsed = TemplateParser.Parse("plain-text");

        Assert.Collection(
            parsed.Segments,
            s => Assert.Equal(new LiteralTemplateSegment("plain-text"), s));
    }

    [Fact]
    public void Should_TreatUnterminatedEnvironmentPlaceholderAsLiteral_When_ClosingBraceMissing()
    {
        var parsed = TemplateParser.Parse("a${TOKEN");

        Assert.Collection(
            parsed.Segments,
            s => Assert.Equal(new LiteralTemplateSegment("a${TOKEN"), s));
    }

    [Fact]
    public void Should_TreatUnterminatedBuiltInPlaceholderAsLiteral_When_ClosingBracesMissing()
    {
        var parsed = TemplateParser.Parse("a{{uuid");

        Assert.Collection(
            parsed.Segments,
            s => Assert.Equal(new LiteralTemplateSegment("a{{uuid"), s));
    }

    [Fact]
    public void Should_ParseEmptyEnvironmentPlaceholder_When_DollarBracesEmpty()
    {
        var parsed = TemplateParser.Parse("a${}b");

        Assert.Collection(
            parsed.Segments,
            s => Assert.Equal(new LiteralTemplateSegment("a"), s),
            s => Assert.Equal(new EnvironmentTemplateSegment(string.Empty), s),
            s => Assert.Equal(new LiteralTemplateSegment("b"), s));
    }

    [Fact]
    public void Should_ParseEmptyBuiltInPlaceholder_When_DoubleBracesEmpty()
    {
        var parsed = TemplateParser.Parse("a{{}}b");

        Assert.Collection(
            parsed.Segments,
            s => Assert.Equal(new LiteralTemplateSegment("a"), s),
            s => Assert.Equal(new BuiltInTemplateSegment(string.Empty), s),
            s => Assert.Equal(new LiteralTemplateSegment("b"), s));
    }

    [Fact]
    public void Should_ThrowTemplateValidationException_When_EmptyBuiltInReferenced()
    {
        var parsed = TemplateParser.Parse("{{}}");

        var ex = Assert.Throws<TemplateValidationException>(() => TemplateValidator.ValidateBuiltIns(parsed));

        Assert.Contains("built-in", ex.Message, StringComparison.OrdinalIgnoreCase);
    }
}
