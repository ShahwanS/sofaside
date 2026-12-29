using Sofaside.Core.Games;
using Sofaside.Core.Hours;

namespace Sofaside.Core.Tests;

public class SessionTrackerTests
{
    private const string Program = @"e:\steam\steamapps\common\HADES\x64\Hades.exe";

    private static readonly Game Hades = new()
    {
        Id = Guid.NewGuid(),
        Store = StoreId.Steam,
        StoreGameId = "1145360",
        Name = "Hades",
        IsInstalled = true,
        InstallFolder = @"E:\Steam\steamapps\common\Hades",
    };

    private readonly SessionTracker _tracker = new(new GameFolders([Hades]));
    private DateTimeOffset _now = new(2026, 12, 27, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Counts_time_while_a_program_from_the_game_folder_runs()
    {
        Assert.True(Check(Program).StartedOrStopped);

        var update = RunFor(TimeSpan.FromMinutes(10), Program);

        Assert.Contains(Hades.Id, update.Playing);
        Assert.Equal(TimeSpan.FromMinutes(10), Assert.Single(update.Sessions).Played);
    }

    [Fact]
    public void Does_not_count_the_time_the_pc_was_asleep()
    {
        Check(Program);
        RunFor(TimeSpan.FromMinutes(10), Program);

        _now += TimeSpan.FromHours(8);
        var update = Check(Program);

        Assert.Equal(TimeSpan.FromMinutes(10), Assert.Single(update.Sessions).Played);
    }

    [Fact]
    public void Survives_a_launcher_handing_over_to_the_game()
    {
        Check(Program);
        var before = Assert.Single(RunFor(TimeSpan.FromMinutes(2), Program).Sessions).Id;

        RunFor(TimeSpan.FromSeconds(10));
        var after = Assert.Single(Check(Program).Sessions).Id;

        Assert.Equal(before, after);
    }

    [Fact]
    public void Ends_the_session_and_reports_it_once_more_when_the_game_closes()
    {
        Check(Program);
        RunFor(TimeSpan.FromMinutes(5), Program);

        RunFor(TimeSpan.FromSeconds(15));
        var ending = RunFor(TimeSpan.FromSeconds(5));

        Assert.True(ending.StartedOrStopped);
        Assert.Empty(ending.Playing);
        Assert.Equal(TimeSpan.FromMinutes(5), Assert.Single(ending.Sessions).Played);
        Assert.Empty(RunFor(TimeSpan.FromSeconds(5)).Sessions);
    }

    [Fact]
    public void Ignores_a_start_that_fails_within_a_minute()
    {
        Check(Program);

        Assert.Empty(RunFor(TimeSpan.FromSeconds(40), Program).Sessions);
        Assert.Empty(RunFor(TimeSpan.FromSeconds(30)).Sessions);
    }

    [Theory]
    [InlineData(@"C:\Windows\explorer.exe")]
    [InlineData(@"E:\Steam\steamapps\common\Hades II\Hades2.exe")]
    [InlineData(@"E:\Steam\steamapps\common\Hades\UnityCrashHandler64.exe")]
    public void Ignores_other_programs(string program) => Assert.Empty(Check(program).Playing);

    [Theory]
    [InlineData(@"E:\Games")]
    [InlineData(@"E:\")]
    [InlineData(@"C:\Program Files (x86)")]
    [InlineData(@"C:\Users\sam\Desktop")]
    [InlineData(@"C:\Users\sam\OneDrive\Desktop")]
    [InlineData(@"C:\Users\sam\OneDrive - School\Documents\")]
    public void Never_treats_a_shared_folder_as_one_games_folder(string folder) =>
        Assert.Null(GameFolders.FolderOf(Hades with { InstallFolder = folder }));

    [Fact]
    public void Counts_only_the_program_itself_for_a_game_on_the_desktop()
    {
        const string desktop = @"C:\Users\sam\OneDrive\Desktop";
        var folders = new GameFolders(
            [Hades with { InstallFolder = desktop, Launch = new LaunchTarget(desktop + @"\rampa.exe") }]);

        Assert.Equal(Hades.Id, folders.FindGame(desktop + @"\Rampa.exe"));
        Assert.Null(folders.FindGame(desktop + @"\minecraft\other.exe"));
    }

    [Fact]
    public void Finds_a_hand_added_game_by_the_folder_of_its_program()
    {
        var game = Hades with { InstallFolder = null, Launch = new LaunchTarget(@"E:\Games\Own\own.exe") };

        Assert.Equal(@"E:\Games\Own\", GameFolders.FolderOf(game));
    }

    [Fact]
    public void Never_counts_software_as_play_time()
    {
        var wallpaper = Hades with { Name = "Wallpaper Engine" };

        Assert.Null(new GameFolders([wallpaper]).FindGame(Program));
    }

    private TrackerUpdate Check(params string[] programs) => _tracker.Check(_now, programs);

    private TrackerUpdate RunFor(TimeSpan duration, params string[] programs)
    {
        var step = TimeSpan.FromSeconds(5);
        TrackerUpdate? update = null;
        for (var passed = TimeSpan.Zero; passed < duration; passed += step)
        {
            _now += step;
            update = Check(programs);
        }

        return update!;
    }
}
