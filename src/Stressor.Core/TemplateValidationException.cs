namespace Stressor.Core;

/// <summary>Thrown when template syntax or references are invalid.</summary>
public sealed class TemplateValidationException : Exception
{
    /// <summary>Creates an exception with the given message.</summary>
    public TemplateValidationException(string message)
        : base(message)
    {
    }

    /// <summary>Creates an exception with the given message and inner cause.</summary>
    public TemplateValidationException(string message, Exception inner)
        : base(message, inner)
    {
    }
}
