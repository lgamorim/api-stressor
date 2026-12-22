namespace Stressor.Core.UnitTests;

using Stressor.Core;

public sealed class RequestTemplateRendererTests
{
    [Fact]
    public void Should_RenderSameUuid_When_RenderCalledMultipleTimesWithSameContext()
    {
        var parsed = TemplateParser.Parse("{{uuid}}");
        var compiled = TemplateCompiler.CompileEnvironment(
            parsed,
            new FakeEnvironmentVariableReader(),
            jsonEscapeReplacementValues: false);
        var renderer = new RequestTemplateRenderer();
        var uuid = Guid.Parse("11111111-1111-4111-8111-111111111111");
        var context = new RequestTemplateContext(1, 1, 1, DateTimeOffset.Parse("2026-01-02T03:04:05.0067890+00:00"), uuid);

        var first = renderer.Render(compiled, context, jsonEscapeBuiltInValues: false);
        var second = renderer.Render(compiled, context, jsonEscapeBuiltInValues: false);

        Assert.Equal(first, second);
        Assert.Equal("11111111-1111-4111-8111-111111111111", first);
    }

    [Fact]
    public void Should_RenderDifferentUuid_When_ContextsHaveDifferentUuids()
    {
        var parsed = TemplateParser.Parse("{{uuid}}");
        var compiled = TemplateCompiler.CompileEnvironment(
            parsed,
            new FakeEnvironmentVariableReader(),
            jsonEscapeReplacementValues: false);
        var renderer = new RequestTemplateRenderer();
        var timestamp = DateTimeOffset.Parse("2026-01-02T03:04:05.0067890+00:00");
        var firstContext = new RequestTemplateContext(
            1,
            1,
            1,
            timestamp,
            Guid.Parse("11111111-1111-4111-8111-111111111111"));
        var secondContext = new RequestTemplateContext(
            2,
            1,
            1,
            timestamp,
            Guid.Parse("22222222-2222-4222-8222-222222222222"));

        var first = renderer.Render(compiled, firstContext, jsonEscapeBuiltInValues: false);
        var second = renderer.Render(compiled, secondContext, jsonEscapeBuiltInValues: false);

        Assert.NotEqual(first, second);
    }

    [Fact]
    public void Should_RenderSessionIndexCycleAndRequest_When_BuiltInsPresent()
    {
        var parsed = TemplateParser.Parse("{{sessionIndex}}/{{cycle}}/{{request}}");
        var compiled = TemplateCompiler.CompileEnvironment(
            parsed,
            new FakeEnvironmentVariableReader(),
            jsonEscapeReplacementValues: false);
        var renderer = new RequestTemplateRenderer();
        var context = new RequestTemplateContext(5, 2, 3, DateTimeOffset.Parse("2026-01-02T03:04:05Z"), Guid.Empty);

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
        var renderer = new RequestTemplateRenderer();
        var context = new RequestTemplateContext(1, 1, 1, DateTimeOffset.Parse("2026-01-02T03:04:05.0067890+00:00"), Guid.Empty);

        var result = renderer.Render(compiled, context, jsonEscapeBuiltInValues: false);

        Assert.Equal("2026-01-02T03:04:05.0067890Z", result);
    }
}
