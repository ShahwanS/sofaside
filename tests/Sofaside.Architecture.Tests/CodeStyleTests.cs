namespace Sofaside.Architecture.Tests;

/// <summary>Keeps files readable. The limits are generous; needing more is a sign to split something.</summary>
public class CodeStyleTests
{
    private const int LongestLine = 120;
    private const int LongestFile = 300;

    [Fact]
    public void No_line_is_too_long()
    {
        var tooLong =
            from file in SourceTree.CodeFiles
            from line in File.ReadLines(file).Index()
            where line.Item.Length > LongestLine
            select $"{Path.GetRelativePath(SourceTree.Root, file)}:{line.Index + 1} ({line.Item.Length})";

        Assert.Empty(tooLong);
    }

    [Fact]
    public void No_file_is_too_long()
    {
        var tooLong = SourceTree.CodeFiles
            .Select(file => (Name: Path.GetRelativePath(SourceTree.Root, file), Lines: File.ReadLines(file).Count()))
            .Where(file => file.Lines > LongestFile);

        Assert.Empty(tooLong);
    }
}
