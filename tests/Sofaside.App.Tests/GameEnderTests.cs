using System.Diagnostics;
using System.IO;
using Sofaside.App.Playing;
using Sofaside.Core.Games;
using Sofaside.Infrastructure.Processes;

namespace Sofaside.App.Tests;

public sealed class GameEnderTests : IDisposable
{
    private readonly TestApp _app = new();
    private readonly List<string> _done = [];

    public GameEnderTests()
    {
        _app.Add(StoreId.Steam, TestApp.Found("Hades") with { InstallFolder = @"C:\Steam\Hades" });
        _app.Running.Add(new RunningProgram(1, @"C:\Steam\Hades\hades.exe"));
        _app.Running.Add(new RunningProgram(2, @"C:\Steam\steam.exe"));
        _app.Running.Add(new RunningProgram(3, @"C:\Steam\Hades\steam.exe"));
    }

    private Game Game => _app.Find("Hades");

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task A_game_that_closes_when_asked_is_never_forced()
    {
        Assert.True(await Ender(closesWhenAsked: true, mayForce: true).EndAsync(Game));
        Assert.Equal(["ask 1"], _done);
    }

    [Fact]
    public async Task A_game_that_does_not_listen_is_forced_and_its_store_left_alone()
    {
        Assert.True(await Ender(closesWhenAsked: false, mayForce: true).EndAsync(Game));
        Assert.Equal(["ask 1", "force 1"], _done);
        Assert.Equal([2, 3], _app.Running.Select(program => program.Id));
    }

    [Fact]
    public async Task A_protected_game_is_reported()
    {
        var ender = Ender(closesWhenAsked: false, mayForce: false);

        Assert.False(await ender.EndAsync(Game));
        Assert.False(ender.IsEnding(Game.Id));
    }

    /// <summary>With real programs from Windows: one with a window, and one that has none to ask.</summary>
    [Theory]
    [InlineData("charmap.exe", "", true)]
    [InlineData("PING.EXE", "-n 60 127.0.0.1", false)]
    public void Windows_closes_a_program(string name, string arguments, bool hasWindow)
    {
        var path = Path.Combine(Environment.SystemDirectory, name);
        using var program = Process.Start(new ProcessStartInfo(path, arguments) { CreateNoWindow = true })!;
        var limit = TimeSpan.FromSeconds(5);
        if (hasWindow)
        {
            Assert.True(SpinWait.SpinUntil(() => ProgramCloser.Ask(program.Id), limit));
        }
        else
        {
            Assert.False(ProgramCloser.Ask(program.Id));
            Assert.Contains(new RunningPrograms().List(), found =>
                found.Id == program.Id && (DateTimeOffset.Now - found.StartedAt).Duration() < TimeSpan.FromMinutes(1));
            Assert.True(ProgramCloser.Force(program.Id));
        }

        Assert.True(program.WaitForExit(limit));
        Assert.True(ProgramCloser.Force(program.Id));
    }

    private GameEnder Ender(bool closesWhenAsked, bool mayForce)
    {
        return new GameEnder(new PlayingGames(_app.Services.Library, () => _app.Running), _app.Services.Log)
        {
            Ask = id => Do("ask", id, closesWhenAsked, true),
            Force = id => Do("force", id, mayForce, mayForce),
            Patience = TimeSpan.Zero,
            PatienceAfterForce = TimeSpan.Zero,
        };

        bool Do(string what, int id, bool closes, bool answer)
        {
            _done.Add($"{what} {id}");
            _app.Running.RemoveAll(program => closes && program.Id == id);
            return answer;
        }
    }
}
