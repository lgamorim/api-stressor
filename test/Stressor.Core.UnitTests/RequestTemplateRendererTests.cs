namespace Stressor.Core.UnitTests;

using Stressor.Core;

public sealed class RequestTemplateRendererTests
{
    [Fact]
    public void Should_RenderDifferentUuid_When_CalledTwice()
    {
        var parsed = TemplateParser.Parse("{{uuid}}");
        var compiled = TemplateCompiler.CompileEnvironment(
            parsed,
            new FakeEnvironmentVariableReader(),
            jsonEscapeReplacementValues: false);
        var generator = new SequenceUuidGenerator(
            Guid.Parse("11111111-1111-4111-8111-111111111111"),
            Guid.Parse("22222222-2222-4222-8222-222222222222"));
        var renderer = new RequestTemplateRenderer(generator);
        var context = new RequestTemplateContext(1, 1, 1, DateTimeOffset.Parse("2026-01-02T03:04:05.0067890+00:00"));

        var first = renderer.Render(compiled, context, jsonEscapeBuiltInValues: false);
        var second = renderer.Render(compiled, context, jsonEscapeBuiltInValues: false);

        Assert.NotEqual(first, second);
        Assert.Equal("11111111-1111-4111-8111-111111111111", first);
        Assert.Equal("22222222-2222-4222-8222-222222222222", second);
    }

    [Fact]
    public void Should_RenderSessionIndexCycleAndRequest_When_BuiltInsPresent()
    {
        var parsed = TemplateParser.Parse("{{sessionIndex}}/{{cycle}}/{{request}}");
        var compiled = TemplateCompiler.CompileEnvironment(
            parsed,
            new FakeEnvironmentVariableReader(),
            jsonEscapeReplacementValues: false);
        var renderer = new RequestTemplateRenderer(new SequenceUuidGenerator(Guid.Empty));
        var context = new RequestTemplateContext(5, 2, 3, DateTimeOffset.Parse("2026-01-02T03:04:05Z"));

        var result = renderer.Render(compiled, context, jsonEscapeBuiltInValues: false);

        Assert.Equal("5/2/3", result);
    }

    [Fact]
    public void Should_RenderTimestampFromContext_When_BuiltInPresent()
    {
        var parsed = TemplateParser.Parse("{{timestamp}}");
        var compiled = TemplateCompiler.CompileEnvironment(
            parsed,
            new FakeEnvironmentVariableReader(),
            jsonEscapeReplacementValues: false);
        var renderer = new RequestTemplateRenderer(new SequenceUuidGenerator(Guid.Empty));
        var context = new RequestTemplateContext(1, 1, 1, DateTimeOffset.Parse("2026-01-02T03:04:05.0067890+00:00"));

        var result = renderer.Render(compiled, context, jsonEscapeBuiltInValues: false);

        Assert.Equal("2026-01-02T03:04:05.0067890Z", result);
    }
}
