namespace Stressor.Core.UnitTests;

using System.Text;

/// <summary>Records each <see cref="TextWriter.Write(string)"/> call for deterministic output tests.</summary>
internal sealed class WriteRecordingTextWriter : TextWriter
{
    private readonly List<string> _writes = [];

    public IReadOnlyList<string> Writes => _writes;

    public override Encoding Encoding { get; } = Encoding.UTF8;

    public override void Write(string? value)
    {
        if (value is not null)
        {
            _writes.Add(value);
        }
    }
}
