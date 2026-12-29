namespace Sofaside.Architecture.Tests;

/// <summary>Finds the repository's own files from wherever the tests run.</summary>
internal static class SourceTree
{
    public static string Root { get; } = FindRoot();

    /// <summary>Without the short-lived copies WPF makes while it builds.</summary>
    public static IReadOnlyList<string> Projects { get; } =
        Directory.GetFiles(Path.Combine(Root, "src"), "*.csproj", SearchOption.AllDirectories)
            .Where(path => !path.EndsWith("_wpftmp.csproj", StringComparison.Ordinal))
            .ToList();

    /// <summary>Hand-written C# and XAML, in both the app and its tests.</summary>
    public static IEnumerable<string> CodeFiles { get; } =
        new[] { "src", "tests" }
            .SelectMany(folder => Directory.GetFiles(Path.Combine(Root, folder), "*", SearchOption.AllDirectories))
            .Where(path => Path.GetExtension(path) is ".cs" or ".xaml")
            .Where(path => !path.Split(Path.DirectorySeparatorChar).Any(part => part is "obj" or "bin"))
            .ToList();

    private static string FindRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "Sofaside.slnx")))
        {
            folder = folder.Parent ?? throw new InvalidOperationException("The tests must run inside the repository.");
        }

        return folder.FullName;
    }
}
