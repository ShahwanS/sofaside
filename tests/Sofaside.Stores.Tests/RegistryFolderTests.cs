using Microsoft.Win32;
using Sofaside.Stores.Reading;

namespace Sofaside.Stores.Tests;

/// <summary>Works in a place of its own in the registry, gone after the test.</summary>
public sealed class RegistryFolderTests : IDisposable
{
    private readonly string _path = $@"Software\Sofaside tests\{Guid.NewGuid():N}";

    public void Dispose() => Registry.CurrentUser.DeleteSubKeyTree(_path, throwOnMissingSubKey: false);

    [Fact]
    public void Reads_again_only_after_something_changed()
    {
        using var folder = new RegistryFolder(_path, RegistryHive.CurrentUser, RegistryView.Default);
        Assert.Empty(folder.Read());

        Write("hades", "Hades");
        var first = folder.Read();
        Assert.Equal("Hades", Assert.Single(first)["DisplayName"]);
        Assert.Same(first, folder.Read());

        // Windows tells only once, so a second change shows whether it was asked again.
        Write("hades", "Hades II");
        Assert.Equal("Hades II", Assert.Single(folder.Read())["DisplayName"]);
        Write("portal", "Portal");
        var last = folder.Read();
        Assert.Equal(2, last.Count);
        Assert.Same(last, folder.Read());

        Registry.CurrentUser.DeleteSubKeyTree($@"{_path}\hades");
        Assert.Equal("Portal", Assert.Single(folder.Read())["DisplayName"]);
    }

    private void Write(string name, string title)
    {
        using var key = Registry.CurrentUser.CreateSubKey($@"{_path}\{name}");
        key.SetValue("DisplayName", title);
    }
}
