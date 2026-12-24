namespace Stressor.App.IntegrationTests;

public sealed class IntegrationTestTempDirectory : IDisposable
{
    public string DirectoryPath { get; } = Path.Combine(Path.GetTempPath(), "stressor-integration", Guid.NewGuid().ToString("N"));

    public IntegrationTestTempDirectory()
    {
        Directory.CreateDirectory(DirectoryPath);
    }

    public string GetUniquePath(string fileName) => Path.Combine(DirectoryPath, fileName);

    public void Dispose()
    {
        if (Directory.Exists(DirectoryPath))
        {
            Directory.Delete(DirectoryPath, recursive: true);
        }
    }
}
