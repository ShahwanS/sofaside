namespace Sofaside.Stores.Tests;

/// <summary>A folder that stands in for a store's own files, deleted when the test ends.</summary>
internal sealed class TemporaryFolder(string? parent = null) : IDisposable
{
    public string Path { get; } = Directory.CreateDirectory(System.IO.Path.Combine(
        parent ?? System.IO.Path.GetTempPath(), "sofaside-tests-" + Guid.NewGuid().ToString("N"))).FullName;

    public string Write(string relativePath, string content = "")
    {
        var path = System.IO.Path.Combine(Path, relativePath);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }

    public void Dispose() => Directory.Delete(Path, recursive: true);
}
