using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using Alcove.Core;
using Alcove.Core.Games;
using Alcove.Core.Text;
using Alcove.Infrastructure.Discord;

namespace Alcove.Infrastructure.Tests;

/// <summary>Plays the part of the Discord app on a pipe with a name of its own.</summary>
public sealed class DiscordTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 12, 28, 20, 0, 0, TimeSpan.Zero);
    private readonly string _pipeName = "alcove-test-" + Guid.NewGuid().ToString("N") + "-";
    private readonly TemporaryFolder _folder = new();
    private readonly DiscordStatus _discord;

    public DiscordTests() =>
        _discord = new DiscordStatus("42", new LogFile(Path.Combine(_folder.Path, "test.log")), _pipeName);

    public void Dispose()
    {
        _discord.Dispose();
        _folder.Dispose();
    }

    [Fact]
    public async Task Says_hello_and_then_which_game_is_played()
    {
        await using var app = OpenDiscord();
        var show = _discord.ShowAsync(Game("Limbo"), Start);

        await app.WaitForConnectionAsync();
        var (kind, hello) = await AnswerAsync(app);
        Assert.Equal((0, "42"), (kind, hello.Text("client_id")));
        var (_, command) = await AnswerAsync(app);
        await show;

        var activity = command.GetProperty("args").GetProperty("activity");
        Assert.Equal("SET_ACTIVITY", command.Text("cmd"));
        Assert.Equal("Limbo", activity.Text("details"));
        Assert.Equal(Start.ToUnixTimeSeconds(), activity.GetProperty("timestamps").Number("start"));
        Assert.Contains("/48000/", activity.GetProperty("assets").Text("large_image"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Connects_again_after_discord_was_restarted()
    {
        await using (var app = OpenDiscord())
        {
            var first = _discord.ShowAsync(Game("Limbo"), Start);
            await app.WaitForConnectionAsync();
            await AnswerAsync(app);
            await AnswerAsync(app);
            await first;
        }

        await _discord.ShowAsync(Game("Limbo"), Start);
        await using var restarted = OpenDiscord();
        var again = _discord.ShowAsync(Game("Limbo"), Start);
        await restarted.WaitForConnectionAsync();
        await AnswerAsync(restarted);
        var (_, command) = await AnswerAsync(restarted);
        await again;

        Assert.Equal("SET_ACTIVITY", command.Text("cmd"));
    }

    [Fact]
    public async Task Gives_up_when_discord_refuses()
    {
        await using (var app = OpenDiscord())
        {
            var show = _discord.ShowAsync(Game("Limbo"), Start);
            await app.WaitForConnectionAsync();
            await AnswerAsync(app, kind: 2);
            await show;
        }

        await using var second = OpenDiscord();
        await _discord.ShowAsync(Game("Limbo"), Start);

        Assert.False(second.IsConnected);
        Assert.Contains("refused", File.ReadAllText(Path.Combine(_folder.Path, "test.log")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Without_discord_nothing_happens() => await _discord.ShowAsync(Game("Limbo"), Start);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Tells_discord_only_when_the_user_wants_it(bool isWanted)
    {
        var game = Game("Limbo");
        var status = new PlayingStatus(new FixedSettings(new Settings { ShowInDiscord = isWanted }), _discord);
        await using var app = OpenDiscord();
        var games = new Dictionary<Guid, Game> { [game.Id] = game };

        var update = Task.Run(() => status.Update(new HashSet<Guid> { game.Id }, games, Start));
        if (isWanted)
        {
            await app.WaitForConnectionAsync();
            await AnswerAsync(app);
            await AnswerAsync(app);
        }

        await update;
        Assert.Equal(isWanted, app.IsConnected);
    }

    private static Game Game(string name) =>
        new() { Id = Guid.NewGuid(), Store = StoreId.Steam, StoreGameId = "48000", Name = name };

    private static async Task<(int Kind, JsonElement Content)> AnswerAsync(NamedPipeServerStream app, int kind = 1)
    {
        var header = new byte[8];
        await app.ReadExactlyAsync(header);
        var body = new byte[BitConverter.ToInt32(header, 4)];
        await app.ReadExactlyAsync(body);

        var answer = Encoding.UTF8.GetBytes("""{ "evt": "READY" }""");
        byte[] message = [.. BitConverter.GetBytes(kind), .. BitConverter.GetBytes(answer.Length), .. answer];
        await app.WriteAsync(message);
        return (BitConverter.ToInt32(header, 0), JsonDocument.Parse(body).RootElement);
    }

    private NamedPipeServerStream OpenDiscord() =>
        new(_pipeName + "0", PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);

    private sealed class FixedSettings(Settings settings) : ISettingsStorage
    {
        public Settings Load() => settings;

        public void Save(Settings settings) => throw new NotSupportedException();
    }
}
