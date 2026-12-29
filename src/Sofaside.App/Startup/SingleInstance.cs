using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text.Json;

namespace Sofaside.App.Startup;

/// <summary>
/// Keeps one Sofaside open. Starting it again hands the options to the open one, which then comes to the front.
/// </summary>
internal sealed class SingleInstance : IDisposable
{
    public const string AppName = "Sofaside.App";

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    /// <summary>Never disposed: listening may ask for its token after Sofaside began to close.</summary>
    private readonly CancellationTokenSource _closing = new();
    private readonly Mutex _sign;
    private readonly string _pipeName;

    public SingleInstance(string name)
    {
        // Pipes are shared by everyone on this PC, so each Windows session needs its own.
        using var self = Process.GetCurrentProcess();
        _pipeName = $"{name}.{self.SessionId}";
        _sign = new Mutex(false, name, out IsFirst);
    }

    public readonly bool IsFirst;

    /// <returns>False when the open Sofaside doesn't answer, for example because it is just closing.</returns>
    public bool TryHandOver(string[] arguments)
    {
        try
        {
            using var pipe = new NamedPipeClientStream(
                ".", _pipeName, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            pipe.Connect(Patience);
            JsonSerializer.Serialize(pipe, arguments);
            return true;
        }
        catch (Exception problem) when (problem is IOException or TimeoutException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Calls back on the thread that started listening, each time Sofaside is started again.</summary>
    public async Task ListenAsync(Action<string[]> onStartedAgain)
    {
        while (!_closing.IsCancellationRequested)
        {
            try
            {
                await using var pipe = new NamedPipeServerStream(
                    _pipeName,
                    PipeDirection.In,
                    maxNumberOfServerInstances: 1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync(_closing.Token);
                onStartedAgain(await JsonSerializer.DeserializeAsync<string[]>(pipe, default(JsonSerializerOptions),
                    _closing.Token) ?? []);
            }
            catch (Exception problem) when (problem is IOException or JsonException)
            {
                // The other side went away halfway. Wait for the next one.
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    public void Dispose()
    {
        _closing.Cancel();
        _sign.Dispose();
    }
}
