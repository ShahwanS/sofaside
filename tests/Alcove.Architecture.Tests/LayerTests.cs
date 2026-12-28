using System.Xml.Linq;

namespace Alcove.Architecture.Tests;

/// <summary>Dependencies only point down: programs, then stores and infrastructure, then core.</summary>
public class LayerTests
{
    private static readonly Dictionary<string, string[]> Allowed = new()
    {
        ["Alcove.Core"] = [],
        ["Alcove.Stores"] = ["Alcove.Core"],
        ["Alcove.Infrastructure"] = ["Alcove.Core"],
        ["Alcove.Tracker"] = ["Alcove.Core", "Alcove.Infrastructure"],
        ["Alcove.App"] = ["Alcove.Core", "Alcove.Infrastructure", "Alcove.Stores"],
    };

    private static readonly Dictionary<string, string[]> AllowedPackages = new()
    {
        ["Alcove.Core"] = [],
        ["Alcove.Stores"] = [],
        ["Alcove.Infrastructure"] = ["Microsoft.Data.Sqlite", "System.Security.Cryptography.ProtectedData"],
        ["Alcove.Tracker"] = [],
        ["Alcove.App"] = ["CommunityToolkit.Mvvm", "Microsoft.Web.WebView2"],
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
