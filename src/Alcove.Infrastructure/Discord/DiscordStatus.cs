using System.Buffers.Binary;
using System.IO.Pipes;
using System.Text.Json;
using System.Text.Json.Nodes;
using Alcove.Core.Games;

namespace Alcove.Infrastructure.Discord;

/// <summary>
/// Tells the Discord app on this PC which game is being played. Discord listens on a named pipe, needs no password
/// for this, and forgets the game when the pipe closes.
/// </summary>
public sealed class DiscordStatus(string applicationId, LogFile log, string pipeName = "discord-ipc-") : IDisposable
{
    /// <summary>
    /// The number Discord gave Alcove, under which it shows the name "Alcove". It isn't a secret. While it's empty,
    /// this feature is off and Settings doesn't offer it.
    /// </summary>
    public static readonly string AlcoveApplicationId = "";

    private const int HighestPipe = 9;
    private const int HeaderLength = 8;
    private const int LongestAnswer = 1 << 16;
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(3);

    private NamedPipeClientStream? _pipe;
    private bool _wasRefused;

    private enum Message
    {
        Hello = 0,
        Command = 1,
        Close = 2,
    }

    public static bool IsAvailable => AlcoveApplicationId.Length > 0;

    /// <summary>Safe to repeat: that also brings the status back after Discord was restarted.</summary>
    public async Task ShowAsync(Game game, DateTimeOffset since)
    {
        if (_wasRefused)
        {
            return;
        }

        using var patience = new CancellationTokenSource(Patience);
        try
        {
            _pipe ??= await ConnectAsync(patience.Token).ConfigureAwait(false);
            if (_pipe is not null)
            {
                await SendAsync(_pipe, Message.Command, Describe(game, since), patience.Token).ConfigureAwait(false);
            }
        }
        catch (Exception problem) when (problem is IOException or OperationCanceledException or JsonException
            or UnauthorizedAccessException)
        {
            // Discord was closed or is still starting. The next call connects again.
            Clear();
        }
    }

    public void Clear()
    {
        _pipe?.Dispose();
        _pipe = null;
    }

    public void Dispose() => Clear();

    private static JsonObject Describe(Game game, DateTimeOffset since)
    {
        const int showDetailsInFriendsList = 2;
        var activity = new JsonObject
        {
            ["details"] = game.Name,
            ["status_display_type"] = showDetailsInFriendsList,
            ["timestamps"] = new JsonObject { ["start"] = since.ToUnixTimeSeconds() },
        };
        if (FindPublicCover(game) is { } cover)
        {
            activity["assets"] = new JsonObject { ["large_image"] = cover, ["large_text"] = game.Name };
        }

        return new JsonObject
        {
            ["cmd"] = "SET_ACTIVITY",
            ["nonce"] = Guid.NewGuid().ToString(),
            ["args"] = new JsonObject { ["pid"] = Environment.ProcessId, ["activity"] = activity },
        };
    }

    /// <summary>Discord fetches the picture itself, so it can't be a file on this PC.</summary>
    private static string? FindPublicCover(Game game) =>
        game.Store == StoreId.Steam ? SteamPictures.Find(game.StoreGameId, SteamPictures.Cover)
        : game.Artwork.Cover is { } cover && cover.StartsWith("https://", StringComparison.Ordinal) ? cover
        : null;

    private async Task<NamedPipeClientStream?> ConnectAsync(CancellationToken cancellation)
    {
        if (await OpenPipeAsync(cancellation).ConfigureAwait(false) is not { } pipe)
        {
            return null;
        }

        try
        {
            var hello = new JsonObject { ["v"] = 1, ["client_id"] = applicationId };
            var (kind, answer) = await SendAsync(pipe, Message.Hello, hello, cancellation).ConfigureAwait(false);
            if (kind != Message.Close)
            {
                return pipe;
            }

            _wasRefused = true;
            log.Write($"Discord refused the connection: {answer}");
        }
        catch
        {
            await pipe.DisposeAsync().ConfigureAwait(false);
            throw;
        }

        await pipe.DisposeAsync().ConfigureAwait(false);
        return null;
    }

    /// <summary>Several Discords can run side by side, each with the next number.</summary>
    private async Task<NamedPipeClientStream?> OpenPipeAsync(CancellationToken cancellation)
    {
        for (var number = 0; number <= HighestPipe; number++)
        {
            var pipe = new NamedPipeClientStream(
                ".", pipeName + number, PipeDirection.InOut, PipeOptions.Asynchronous);
            try
            {
                await pipe.ConnectAsync(0, cancellation).ConfigureAwait(false);
                return pipe;
            }
            catch (TimeoutException)
            {
                await pipe.DisposeAsync().ConfigureAwait(false);
            }
        }

        return null;
    }

    /// <summary>Each message is its kind, its length, and then JSON. Discord answers every one.</summary>
    private static async Task<(Message Kind, string Answer)> SendAsync(
        NamedPipeClientStream pipe, Message kind, JsonObject content, CancellationToken cancellation)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(content);
        var message = new byte[HeaderLength + body.Length];
        BinaryPrimitives.WriteInt32LittleEndian(message, (int)kind);
        BinaryPrimitives.WriteInt32LittleEndian(message.AsSpan(4), body.Length);
        body.CopyTo(message, HeaderLength);
        await pipe.WriteAsync(message, cancellation).ConfigureAwait(false);

        var header = new byte[HeaderLength];
        await pipe.ReadExactlyAsync(header, cancellation).ConfigureAwait(false);
        var length = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(4));
        if (length is < 0 or > LongestAnswer)
        {
            throw new IOException($"Discord announced an answer of {length} bytes.");
        }

        var answer = new byte[length];
        await pipe.ReadExactlyAsync(answer, cancellation).ConfigureAwait(false);
        return ((Message)BinaryPrimitives.ReadInt32LittleEndian(header), System.Text.Encoding.UTF8.GetString(answer));
    }
}
