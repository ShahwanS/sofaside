using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using Sofaside.App.Shell;
using Sofaside.App.Startup;
using Sofaside.App.Updates;
using Sofaside.App.WhatsNew;
using Sofaside.Infrastructure.Updates;

namespace Sofaside.App.Tests;

public sealed class UpdateTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task Gets_a_new_version_only_when_asked_and_waits_for_a_restart()
    {
        using var http = new HttpClient(new FakeGitHub(Pack()));
        var updates = Updates(http);
        var restarts = 0;
        var shown = new UpdateViewModel(updates, () => null, () => restarts++);
        var states = new List<UpdateState>();
        updates.Changed += (_, _) => states.Add(updates.State);

        // A controller would lose its place on a button that goes off.
        updates.Changed += (_, _) => Assert.True(shown.PressCommand.CanExecute(null));

        await shown.PressCommand.ExecuteAsync(null);
        Assert.Equal([UpdateState.Available], states);
        Assert.Equal("Update", shown.Action);
        await shown.PressCommand.ExecuteAsync(null);

        Assert.Equal([UpdateState.Available, UpdateState.Downloading, UpdateState.Ready], states.Distinct());
        Assert.True(shown.IsWaiting);
        Assert.Equal("Restart to update", shown.Action);
        Assert.False(updates.IsDue);
        await shown.PressCommand.ExecuteAsync(null);
        Assert.Equal(1, restarts);
    }

    [Fact]
    public async Task Gets_it_by_itself_when_the_user_switched_that_on()
    {
        using var choices = new TemporaryChoices();
        using var http = new HttpClient(new FakeGitHub(Pack()));
        var updates = Updates(http);
        var shown = new UpdateViewModel(updates, () => choices.Choices, () => { });
        await updates.LookAsync(shown.IsAutomatic, CancellationToken.None);
        Assert.Equal(UpdateState.Available, updates.State);
        var ready = new TaskCompletionSource();
        updates.Changed += (_, _) =>
        {
            if (updates.State == UpdateState.Ready)
            {
                ready.TrySetResult();
            }
        };

        shown.IsAutomatic = true;

        await ready.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.True(choices.Choices.UpdatesAutomatically);
    }

    [Fact]
    public async Task Without_internet_it_says_so_and_nothing_is_installed()
    {
        using var http = new HttpClient(new FakeGitHub(null));
        var updates = Updates(http);

        await updates.LookAsync(downloads: true, CancellationToken.None);

        Assert.Equal(UpdateState.Failed, updates.State);
        Assert.False(updates.InstallAfterClosing(_app.Services.Folders, opensAgain: true));
    }

    [Theory]
    [InlineData("--take-over|C:\\Games\\Sofaside\\|D:\\data|42|True", true)]
    [InlineData("--take-over|C:\\Games\\Sofaside\\", false)]
    [InlineData("--play|7c9e6679-7425-40de-944b-e07fc1f90ae7", false)]
    public void Knows_when_it_was_started_to_take_over(string arguments, bool expected)
    {
        var handover = UpdateHandover.From(arguments.Split('|'));

        Assert.Null(AdministratorStep.From(arguments.Split('|')));
        Assert.Equal(expected ? new UpdateHandover(@"C:\Games\Sofaside\", @"D:\data", 42, true) : null, handover);
    }

    [Fact]
    public void Tells_what_is_new_once_and_only_to_someone_who_had_an_older_version()
    {
        Assert.True(ReleaseNotes.HasNewsSince(null, new Version(0, 3, 0)));
        Assert.True(ReleaseNotes.HasNewsSince("0.2.0", new Version(0, 3, 1)));
        Assert.False(ReleaseNotes.HasNewsSince("0.3.0", new Version(0, 3, 1)));
        Assert.False(ReleaseNotes.HasNewsSince("0.2.0", new Version(0, 2, 1)));

        _app.Services.ChangeSettings(settings => settings with { SeenVersion = "0.1.0" });
        var shell = new ShellViewModel(_app.Services);
        shell.Start(new StartRequest(null, false));
        Assert.IsType<WhatsNewViewModel>(shell.Page);
        shell.GoBackCommand.Execute(null);
        shell.Start(new StartRequest(null, false));
        Assert.True(shell.IsHome);
    }

    private AppUpdates Updates(HttpClient http) => new(
        new UpdateSource(http), new UpdateFolder(_app.Services.Folders.Updates, http), _app.Services.Log);

    private static byte[] Pack()
    {
        using var memory = new MemoryStream();
        using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var program = zip.CreateEntry("Sofaside/Sofaside.exe").Open();
            program.WriteByte(1);
        }

        return memory.ToArray();
    }

    private sealed class FakeGitHub(byte[]? zip) : HttpMessageHandler
    {
        private const string Address = "https://github.com/a/b/releases/download/v99.0.0/Sofaside.zip";

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            if (zip is null)
            {
                throw new HttpRequestException("No internet");
            }

            HttpContent content = request.RequestUri!.AbsoluteUri == Address
                ? new ByteArrayContent(zip)
                : new StringContent($$"""
                    { "tag_name": "v99.0.0", "assets": [{ "name": "Sofaside.zip", "size": {{zip.Length}},
                      "browser_download_url": "{{Address}}",
                      "digest": "sha256:{{Convert.ToHexStringLower(SHA256.HashData(zip))}}" }] }
                    """);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        }
    }
}
