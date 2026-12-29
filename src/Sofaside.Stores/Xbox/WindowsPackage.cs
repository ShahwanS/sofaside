using Microsoft.Win32;

namespace Sofaside.Stores.Xbox;

/// <summary>One app from the Microsoft Store, as Windows remembers it for this user.</summary>
/// <param name="FullName">Name, version and publisher, like <c>Microsoft.Game_1.0.0.0_x64__8wekyb3d8bbwe</c>.</param>
/// <param name="DisplayName">Its title, or a reference to a translated one.</param>
/// <param name="Folder">Where its files are.</param>
public sealed record WindowsPackage(string FullName, string? DisplayName, string Folder)
{
    private const string PackagesPath =
        @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages";

    /// <summary>The part of the name that stays the same when the app is updated.</summary>
    public string FamilyName => $"{FullName.Split('_')[0]}_{FullName.Split('_')[^1]}";

    public static IReadOnlyList<WindowsPackage> ReadAll()
    {
        using var packages = Registry.CurrentUser.OpenSubKey(PackagesPath);
        var found = new List<WindowsPackage>();
        foreach (var name in packages?.GetSubKeyNames() ?? [])
        {
            using var package = packages!.OpenSubKey(name);
            if (package?.GetValue("PackageRootFolder") is string folder)
            {
                found.Add(new WindowsPackage(name, package.GetValue("DisplayName") as string, folder));
            }
        }

        return found;
    }
}
