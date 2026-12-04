namespace Stressor.Core;

/// <summary>Renders built-in placeholders for a single HTTP request.</summary>
public interface IRequestTemplateRenderer
{
    /// <summary>Materializes the template using built-in values for this request.</summary>
    string Render(EnvCompiledTemplate template, RequestTemplateContext context, bool jsonEscapeBuiltInValues);
}
