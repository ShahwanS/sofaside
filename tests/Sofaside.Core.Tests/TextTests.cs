using Sofaside.Core.Games;
using Sofaside.Core.Text;

namespace Sofaside.Core.Tests;

public class TextTests
{
    [Fact]
    public void Matches_titles_despite_symbols()
    {
        var match = TitleMatcher.FindMatch(
            "Marvel's Spider-Man 2",
            ["Marvel’s Spider-Man: Miles Morales", "Marvel’s Spider-Man 2"],
            title => title);

        Assert.Equal("Marvel’s Spider-Man 2", match);
    }

    [Fact]
    public void Matches_another_edition_only_when_nothing_is_exact()
    {
        string[] candidates = ["BioShock Infinite", "BioShock™ 2"];

        Assert.Equal("BioShock™ 2", TitleMatcher.FindMatch("BioShock 2: Legacy Edition", candidates, title => title));
        Assert.Null(TitleMatcher.FindMatch("BioShock 3", candidates, title => title));
    }

    [Fact]
    public void Reads_a_store_description_as_plain_blocks()
    {
        var blocks = DescriptionParser.Parse(
            "<h2>Hi</h2><p>One &amp;<br>two</p><video src=x>no</video><ul><li>a <b>b</b></li></ul>");

        Assert.Equal(
            [
                new TextBlockContent(BlockKind.Heading, "Hi"),
                new TextBlockContent(BlockKind.Paragraph, "One &"),
                new TextBlockContent(BlockKind.Paragraph, "two"),
                new TextBlockContent(BlockKind.Bullet, "a b"),
            ],
            blocks);
    }

    [Fact]
    public void The_beginning_of_a_description_is_its_first_paragraph_cut_between_words()
    {
        var words = string.Join(" ", Enumerable.Repeat("word", 100));

        Assert.Null(DescriptionText.BeginningOf([]));
        Assert.Equal("Short", Begin("<h2>Hi</h2><p>Short</p><p>Two</p>"));
        Assert.EndsWith(" word…", Begin(words), StringComparison.Ordinal);

        static string? Begin(string html) => DescriptionText.BeginningOf(DescriptionParser.Parse(html));
    }

    [Fact]
    public void A_title_can_have_more_than_one_edition() => Assert.Equal(
        "the witcher", TitleMatcher.WithoutEdition("The Witcher: Enhanced Edition Director's Cut"));

    [Theory]
    [InlineData(30, "Not played yet")]
    [InlineData(1500, "25 min")]
    [InlineData(5400, "1.5 hours")]
    [InlineData(263520, "73 hours")]
    [InlineData(4320000, "1,200 hours")]
    public void Says_play_time_plainly(int seconds, string expected) =>
        Assert.Equal(expected, Wording.PlayTime(TimeSpan.FromSeconds(seconds)));

    [Theory]
    [InlineData("steam", 0, false, "Not played yet", "Never")]
    [InlineData("steam", 0, true, "No hours yet", "Today")]
    [InlineData("riot", 0, false, "No hours yet", "No hours yet")]
    [InlineData("riot", 90, true, "1.5 hours", "Today")]
    public void Only_calls_a_game_unplayed_when_its_store_would_know(
        string store, int minutes, bool wasOpened, string played, string lastPlayed)
    {
        var now = DateTimeOffset.Now;
        var game = new Game { Id = Guid.NewGuid(), Store = new StoreId(store), StoreGameId = "1", Name = "Game" };
        var entry = new LibraryEntry(game, TimeSpan.FromMinutes(minutes), wasOpened ? now : null);

        Assert.Equal((played, lastPlayed), (Wording.PlayTime(entry), Wording.LastPlayed(entry, now)));
    }
}
