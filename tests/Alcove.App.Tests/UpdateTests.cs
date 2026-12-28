using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using Alcove.App.Updates;
using Alcove.Infrastructure.Updates;

namespace Alcove.App.Tests;

public sealed class UpdateTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task Gets_a_new_version_and_waits_for_a_restart()
    {
        using var http = new HttpClient(new FakeGitHub(Pack()));
        var updates = Updates(http);
        var restarts = 0;
        var shown = new UpdateViewModel(updates, () => restarts++);
        var states = new List<UpdateState>();
        updates.Changed += (_, _) => states.Add(updates.State);

        await shown.PressCommand.ExecuteAsync(null);

        Assert.Equal([UpdateState.Downloading, UpdateState.Ready], states.Distinct());
        Assert.True(shown.IsReady);
        Assert.Equal("Restart now", shown.Action);
        Assert.False(updates.IsDue);
        await shown.PressCommand.ExecuteAsync(null);
        Assert.Equal(1, restarts);
    }

    [Fact]
    public async Task Without_internet_it_says_so_and_nothing_is_installed()
    {
        using var http = new HttpClient(new FakeGitHub(null));
        var updates = Updates(http);

        await updates.LookAsync(CancellationToken.None);

        Assert.Equal(UpdateState.Failed, updates.State);
        Assert.False(updates.InstallAfterClosing(_app.Services.Folders, opensAgain: true));
    }

    [Theory]
    [InlineData("--take-over|C:\\Games\\Alcove\\|D:\\data|42|True", true)]
    [InlineData("--take-over|C:\\Games\\Alcove\\", false)]
    [InlineData("--play|7c9e6679-7425-40de-944b-e07fc1f90ae7", false)]
    public void Knows_when_it_was_started_to_take_over(string arguments, bool expected)
    {
        var handover = UpdateHandover.From(arguments.Split('|'));

        Assert.Equal(expected ? new UpdateHandover(@"C:\Games\Alcove\", @"D:\data", 42, true) : null, handover);
    }

    private AppUpdates Updates(HttpClient http) => new(
        new UpdateSource(http), new UpdateFolder(_app.Services.Folders.Updates, http), _app.Services.Log);

    private static byte[] Pack()
    {
        using var memory = new MemoryStream();
        using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var program = zip.CreateEntry("Alcove/Alcove.exe").Open();
            program.WriteByte(1);
        }

        return memory.ToArray();
    }

    private sealed class FakeGitHub(byte[]? zip) : HttpMessageHandler
    {
        private const string Address = "https://github.com/a/b/releases/download/v99.0.0/Alcove.zip";

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            if (zip is null)
            {
                throw new HttpRequestException("No internet");
            }

            HttpContent content = request.RequestUri!.AbsoluteUri == Address
                ? new ByteArrayContent(zip)
                : new StringContent($$"""
                    { "tag_name": "v99.0.0", "assets": [{ "name": "Alcove.zip", "size": {{zip.Length}},
                      "browser_download_url": "{{Address}}",
                      "digest": "sha256:{{Convert.ToHexStringLower(SHA256.HashData(zip))}}" }] }
                    """);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        }
    }
}
