using System.Net;
using Sofaside.Infrastructure.Metadata;

namespace Sofaside.Infrastructure.Tests;

public sealed class SteamPatchNotesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("PATCH NOTES: Y11S3 MID-SEASON UPDATE", 40, true)]
    [InlineData("Title Update 1.8.0", 40, true)]
    [InlineData("BATTLEFIELD 6 GAME UPDATE 2.1.3.0", 40, true)]
    [InlineData("EA SPORTS FC 26 version 1.6.5", 40, true)]
    [InlineData("PATCH NOTES: out next week", 1, false)]
    [InlineData("Connect installer update", 40, false)]
    public async Task Takes_only_notes_of_updates_that_are_out(string title, int daysAgo, bool counts)
    {
        var written = Now.AddDays(-daysAgo);
        using var steam = new FakeSteam($$"""
            { "appnews": { "newsitems": [
              { "title": "{{title}}", "date": {{written.ToUnixTimeSeconds()}}, "tags": ["patchnotes"] }] } }
            """);
        using var http = new HttpClient(steam);

        Assert.Equal(
            counts ? written : null,
            await SteamPatchNotes.FindNewestAsync(http, 359550, Now.AddDays(-3), CancellationToken.None));
    }

    private sealed class FakeSteam(string answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(answer) });
    }
}
