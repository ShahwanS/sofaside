using System.Globalization;
using System.IO;
using Sofaside.App.Home;
using Sofaside.App.Shell;
using Sofaside.App.Startup;
using Sofaside.App.Welcome;
using Sofaside.Core;
using Sofaside.Core.Games;
using Sofaside.Infrastructure;
using Sofaside.Infrastructure.Processes;

namespace Sofaside.App.Tests;

public sealed class FirstStartTests : IDisposable
{
    private readonly TestApp _app = new();

    public FirstStartTests() => _app.Services.ChangeSettings(_ => Settings.ForFirstStart);

    public void Dispose() => _app.Dispose();

    [Fact]
    public void Nothing_goes_online_or_starts_with_windows_before_the_user_chose()
    {
        var folder = Directory.CreateTempSubdirectory("sofaside-new-");
        using (var services = new AppServices(new AppFolders(folder.FullName)))
        {
            Assert.True(services.Settings.NeedsWelcome);
            Assert.False(services.Settings.LookUpGamesOnline);
            Assert.False(services.Settings.CountHoursInBackground);
        }

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        folder.Delete(recursive: true);
    }

    [Fact]
    public void The_welcome_page_is_the_only_way_in_until_it_is_finished()
    {
        var shell = new ShellViewModel(_app.Services);
        Assert.False(shell.HasMenu);
        shell.ShowNeighbouringPage(1);
        Assert.IsType<WelcomeViewModel>(shell.Page);
    }

    [Fact]
    public void First_shows_the_games_it_found_and_deals_them_only_once()
    {
        var welcome = new WelcomeViewModel(_app.Services, _app);
        _app.Add(StoreId.Steam, TestApp.Found("Portal", hours: 9), TestApp.Found("Hades"));

        welcome.Refresh();
        var covers = welcome.Covers;
        welcome.Refresh();

        Assert.True(welcome.IsIntroducing);
        Assert.Equal(["Portal", "Hades"], covers.Select(cover => cover.Name));
        Assert.Equal(covers.Count, welcome.Shelf.Count);
        Assert.Same(covers, welcome.Covers);
        welcome.GetStartedCommand.Execute(null);
        Assert.True(welcome.IsSettingUp);
    }

    [Fact]
    public void Finishing_the_welcome_page_keeps_what_the_user_chose()
    {
        var welcome = new WelcomeViewModel(_app.Services, _app) { LookUpOnline = false };

        welcome.FinishCommand.Execute(null);

        Assert.True(_app.WentHome);
        Assert.True(new ShellViewModel(_app.Services) is { HasMenu: true, Page: HomeViewModel });
        Assert.False(_app.Services.Settings.LookUpGamesOnline);
        Assert.True(_app.Services.Settings.CountHoursInBackground);
        _app.Restart();
        Assert.False(_app.Services.Settings.NeedsWelcome);
    }

    [Fact]
    public void An_empty_library_says_what_to_do()
    {
        Assert.True(new HomeViewModel(_app.Services, _app) is { IsEmpty: true, HasSpotlight: false });
        _app.Add(StoreId.Steam, TestApp.Found("Portal"));
        var home = new HomeViewModel(_app.Services, _app);
        Assert.True(home is { IsEmpty: false, HasSpotlight: true, HasSeveral: false });
    }

    [Theory]
    [InlineData("de-AT", "AT")]
    [InlineData("zh-Hans-CN", "CN")]
    public void The_country_comes_from_how_the_user_writes_dates(string culture, string country) =>
        Assert.Equal(country, AppServices.CountryOf(CultureInfo.GetCultureInfo(culture)));

    [Theory]
    [InlineData("")]
    [InlineData("en")]
    [InlineData("en-001")]
    public void A_language_without_a_country_still_gives_one(string culture) =>
        Assert.Equal(2, AppServices.CountryOf(CultureInfo.GetCultureInfo(culture)).Length);

    [Fact]
    public void The_start_menu_shortcut_can_point_to_a_folder_with_any_letters()
    {
        var folder = Directory.CreateTempSubdirectory("sofaside-menü-ألعاب-");
        var program = Path.Combine(folder.FullName, "Sofaside.exe");
        File.WriteAllText(program, "");
        var shortcut = new StartMenuShortcut(folder.FullName, program);

        shortcut.Create();

        var content = System.Text.Encoding.Unicode.GetString(File.ReadAllBytes(shortcut.FilePath));
        var oddly = System.Text.Encoding.Unicode.GetString(File.ReadAllBytes(shortcut.FilePath)[1..]);
        Assert.Contains("ألعاب", content + oddly, StringComparison.Ordinal);
        folder.Delete(recursive: true);
    }
}
