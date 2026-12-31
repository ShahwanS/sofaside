using System.IO;
using Sofaside.App.Editing;
using Sofaside.App.GamePages;
using Sofaside.App.Shell;
using Sofaside.App.Shelves;
using Sofaside.Core.Games;

namespace Sofaside.App.Tests;

public sealed class EditGameTests : IDisposable
{
    private readonly TestApp _app = new();

    public EditGameTests() =>
        _app.Add(StoreId.Steam, TestApp.Found("Portal", hours: 9), TestApp.Found("Hades"));

    public void Dispose() => _app.Dispose();

    [Fact]
    public void Nothing_changes_until_the_user_saves()
    {
        var page = Edit("Portal");
        page.Name = "Portal 1";
        page.CancelCommand.Execute(null);

        Assert.True(_app.WentBack);
        Assert.Equal("Portal", _app.Find("Portal").Name);
    }

    [Fact]
    public void A_new_name_survives_the_next_scan_and_a_restart()
    {
        var page = Edit("Portal");
        page.Name = "  Portal 1 ";
        page.SaveCommand.Execute(null);

        _app.Add(StoreId.Steam, TestApp.Found("Portal"), TestApp.Found("Hades"));
        _app.Restart();

        Assert.Equal("Portal", _app.Find("Portal 1").StoreGameId);
    }

    [Fact]
    public void A_game_cant_lose_its_name()
    {
        var page = Edit("Portal");
        page.Name = " ";
        page.SaveCommand.Execute(null);

        Assert.False(_app.WentBack);
        Assert.Contains("name", _app.Messages.Single());
    }

    [Theory]
    [InlineData("250,5", 250.5)]
    [InlineData("0", 0)]
    [InlineData("many", 9)]
    public void Hours_from_before_can_be_typed_in(string typed, double expected)
    {
        var page = Edit("Portal");
        Assert.Equal("9", page.Hours);
        page.Hours = typed;
        page.SaveCommand.Execute(null);

        // The same figure from the store once more changes nothing.
        _app.Add(StoreId.Steam, TestApp.Found("Portal", hours: 9), TestApp.Found("Hades"));
        _app.Restart();

        Assert.Equal(expected, _app.Services.Library.Find(_app.Find("Portal").Id)!.Played.TotalHours);
    }

    [Fact]
    public void Hours_nobody_counted_are_left_empty_and_do_not_stop_saving()
    {
        var page = Edit("Hades");
        Assert.Equal("", page.Hours);
        page.Name = "Hades 2";
        page.SaveCommand.Execute(null);

        Assert.True(_app.WentBack);
    }

    [Fact]
    public void A_chosen_cover_is_copied_so_the_original_file_may_go()
    {
        var original = Path.Combine(_app.Services.Folders.Data, "mine.png");
        File.WriteAllText(original, "picture");
        var page = Edit("Portal");
        page.UseCover(original);
        page.SaveCommand.Execute(null);
        File.Delete(original);

        var kept = _app.Find("Portal").OwnArtwork.Cover;
        Assert.Equal("picture", File.ReadAllText(kept!));

        var again = Edit("Portal");
        again.ResetCoverCommand.Execute(null);
        again.SaveCommand.Execute(null);
        Assert.Null(_app.Find("Portal").OwnArtwork.Cover);
    }

    [Fact]
    public void What_a_store_says_can_only_be_read_and_gaps_can_be_filled()
    {
        _app.Add(StoreId.Steam, TestApp.Found("Portal", genres: ["Puzzle"]) with
        {
            Details = new GameDetails { Genres = ["Puzzle"], CriticScore = 90 },
        });
        var page = Edit("Portal");
        Assert.True(Field(page, "Genres").IsFixed);
        Assert.False(Field(page, "Made by").IsFixed);

        Field(page, "Genres").Text = "Mine";
        Field(page, "Made by").Text = "Valve";
        page.SaveCommand.Execute(null);
        _app.Restart();

        var game = _app.Find("Portal");
        Assert.Equal(["Puzzle"], game.Facts.Genres);
        Assert.Equal(["Valve"], game.Facts.Developers);
        Assert.Empty(game.OwnDetails.Genres);

        // Later the store does say it.
        Assert.Equal(["Real"], game.FactsWith(new GameDetails { Developers = ["Real"] }).Developers);
    }

    [Fact]
    public void Everything_about_a_game_added_by_hand_can_be_changed()
    {
        _app.Add(StoreId.Manual, TestApp.Found("Own") with
        {
            Details = new GameDetails { Genres = ["Puzzle"], Developers = ["Capcom Co., Ltd."], CriticScore = 90 },
        });
        var page = Edit("Own");
        Field(page, "Genres").Text = "Puzzle, Funny";
        page.Details.Description.Text = "# About\r\nA <great> game\r\n- Cake";
        page.SaveCommand.Execute(null);
        _app.Restart();

        var game = _app.Find("Own");
        Assert.Equal(["Puzzle", "Funny"], game.Facts.Genres);
        Assert.Equal(["Capcom Co., Ltd."], game.Facts.Developers);
        Assert.Empty(game.OwnDetails.Developers);
        Assert.Null(game.OwnDetails.CriticScore);
        Assert.Equal("# About\nA <great> game\n- Cake", Edit("Own").Details.Description.Text);

        var again = Edit("Own");
        Field(again, "Genres").Text = "";
        again.SaveCommand.Execute(null);
        Assert.Equal(["Puzzle"], _app.Find("Own").Facts.Genres);
    }

    [Theory]
    [InlineData("Released", "15 June")]
    [InlineData("Critics' score", "101")]
    [InlineData("Players' score", "good")]
    public void A_detail_that_makes_no_sense_is_reported_and_nothing_is_saved(string label, string text)
    {
        var page = Edit("Portal");
        Field(page, label).Text = text;
        page.SaveCommand.Execute(null);

        Assert.False(_app.WentBack);
        Assert.Contains(label.Split(' ')[^1][..5], _app.Messages.Single(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void A_store_page_that_arrives_late_leaves_typed_text_alone()
    {
        _app.Add(StoreId.Manual, TestApp.Found("Own"));
        var form = new DetailsFormViewModel(_app.Find("Own"));
        form.Fields.Single(field => field.Label == "Genres").Text = "Mine";

        form.UseOriginal(new GameDetails { Genres = ["Action"], CriticScore = 80 });

        Assert.Equal("Mine", form.Fields.Single(field => field.Label == "Genres").Text);
        Assert.Equal("80", form.Fields.Single(field => field.Label == "Critics' score").Text);
    }

    [Fact]
    public void A_missing_picture_is_reported_and_nothing_is_saved()
    {
        var page = Edit("Portal");
        page.Name = "Other";
        page.UseCover(Path.Combine(_app.Services.Folders.Data, "gone.png"));
        page.SaveCommand.Execute(null);

        Assert.False(_app.WentBack);
        Assert.Contains("picture", _app.Messages.Single());
        Assert.Equal("Portal", _app.Find("Portal").Name);
    }

    [Fact]
    public void A_typed_collection_counts_without_pressing_add()
    {
        var page = Edit("Portal");
        page.NewCollection = "Puzzles";
        page.SaveCommand.Execute(null);

        Assert.Equal(["Puzzles"], _app.Find("Portal").Collections);
        Assert.Equal(["Puzzles"], Edit("Hades").Collections.Select(choice => choice.Name));
    }

    [Fact]
    public void Adding_a_known_collection_in_other_letters_chooses_it()
    {
        PutIn("Portal", "Puzzles");
        PutIn("Hades", "puzzles");

        Assert.Equal(["Puzzles"], _app.Services.Library.Collections());
        Assert.Equal(["Puzzles"], _app.Find("Hades").Collections);
    }

    [Fact]
    public void Options_are_offered_only_for_a_program_of_the_game_itself()
    {
        var page = Edit("Portal");
        Assert.False(page.TakesOptions);

        page.UseProgram(@"C:\Mods\portal-mod.exe");

        Assert.True(page.TakesOptions);
        page.ResetProgramCommand.Execute(null);
        Assert.False(page.TakesOptions);
    }

    [Fact]
    public void The_library_can_show_one_collection()
    {
        PutIn("Portal", "Puzzles");
        var library = new LibraryViewModel(_app.Services, _app);

        library.ShowCollectionCommand.Execute("Puzzles");
        Assert.Equal("Portal", library.Shelves.Single().Games.Single().Name);

        library.ShowCollectionCommand.Execute("Puzzles");
        Assert.Equal(2, library.Shelves.Single().Games.Count);
    }

    [Fact]
    public void The_library_shows_everything_once_the_chosen_collection_is_gone()
    {
        PutIn("Portal", "Puzzles");
        var library = new LibraryViewModel(_app.Services, _app) { Collection = "Puzzles" };

        _app.Services.Library.Update(_app.Find("Portal").Id, game => game with { Collections = [] });
        library.Refresh();

        Assert.Null(library.Collection);
        Assert.Empty(library.Collections);
        Assert.Equal(2, library.Shelves.Single().Games.Count);
    }

    [Fact]
    public void The_game_page_shows_the_new_name_after_saving()
    {
        var shell = new ShellViewModel(_app.Services);
        var id = _app.Find("Portal").Id;
        shell.OpenGame(id);
        shell.EditGame(id);
        var edit = Assert.IsType<EditGameViewModel>(shell.Page);
        edit.Name = "Portal 1";
        edit.SaveCommand.Execute(null);

        Assert.Equal("Portal 1", Assert.IsType<GameViewModel>(shell.Page).Name);
    }

    private void PutIn(string game, string collection)
    {
        var page = Edit(game);
        page.NewCollection = collection;
        page.SaveCommand.Execute(null);
    }

    private EditGameViewModel Edit(string name) => new(_app.Services, _app, _app.Find(name));

    private static DetailFieldViewModel Field(EditGameViewModel page, string label) =>
        page.Details.Fields.Single(field => field.Label == label);
}
