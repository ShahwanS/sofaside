using System.Xml.Linq;

namespace Shelf.Architecture.Tests;

/// <summary>Dependencies only point down: programs, then stores and infrastructure, then core.</summary>
public class LayerTests
{
    private static readonly Dictionary<string, string[]> Allowed = new()
    {
        ["Shelf.Core"] = [],
        ["Shelf.Stores"] = ["Shelf.Core"],
        ["Shelf.Infrastructure"] = ["Shelf.Core"],
        ["Shelf.Tracker"] = ["Shelf.Core", "Shelf.Infrastructure"],
        ["Shelf.App"] = ["Shelf.Core", "Shelf.Infrastructure", "Shelf.Stores"],
    };

    private static readonly Dictionary<string, string[]> AllowedPackages = new()
    {
        ["Shelf.Core"] = [],
        ["Shelf.Stores"] = [],
        ["Shelf.Infrastructure"] = ["Microsoft.Data.Sqlite"],
        ["Shelf.Tracker"] = [],
        ["Shelf.App"] = ["CommunityToolkit.Mvvm"],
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
