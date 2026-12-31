using System.Xml.Linq;

namespace Sofaside.Architecture.Tests;

/// <summary>Dependencies only point down: programs, then stores and infrastructure, then core.</summary>
public class LayerTests
{
    private static readonly Dictionary<string, string[]> Allowed = new()
    {
        ["Sofaside.Core"] = [],
        ["Sofaside.Stores"] = ["Sofaside.Core"],
        ["Sofaside.Infrastructure"] = ["Sofaside.Core"],
        ["Sofaside.Tracker"] = ["Sofaside.Core", "Sofaside.Infrastructure"],
        ["Sofaside.App"] = ["Sofaside.Core", "Sofaside.Infrastructure", "Sofaside.Stores"],
    };

    private static readonly Dictionary<string, string[]> AllowedPackages = new()
    {
        ["Sofaside.Core"] = [],
        ["Sofaside.Stores"] = [],
        ["Sofaside.Infrastructure"] = ["Microsoft.Data.Sqlite", "System.Security.Cryptography.ProtectedData"],
        ["Sofaside.Tracker"] = [],
        ["Sofaside.App"] = ["CommunityToolkit.Mvvm", "Microsoft.Web.WebView2", "ppy.SDL3-CS"],
    };

    public static TheoryData<string> Projects =>
        [.. SourceTree.Projects.Select(path => Path.GetFileNameWithoutExtension(path)!)];

    [Theory]
    [MemberData(nameof(Projects))]
    public void A_project_uses_only_the_layers_below_it(string project)
    {
        var used = Includes(project, "ProjectReference").Select(path => Path.GetFileNameWithoutExtension(path));

        Assert.Empty(used.Except(Allowed[project]));
    }

    [Theory]
    [MemberData(nameof(Projects))]
    public void A_project_uses_only_the_packages_agreed_for_it(string project) =>
        Assert.Empty(Includes(project, "PackageReference").Except(AllowedPackages[project]));

    private static IEnumerable<string> Includes(string project, string element) =>
        XDocument.Load(SourceTree.Projects.Single(path => Path.GetFileNameWithoutExtension(path) == project))
            .Descendants(element)
            .Select(reference => reference.Attribute("Include")!.Value);
}
