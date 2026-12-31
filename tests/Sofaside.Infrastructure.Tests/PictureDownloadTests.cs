using System.Net;
using Sofaside.Infrastructure.Pictures;

namespace Sofaside.Infrastructure.Tests;

public sealed class PictureDownloadTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly SlowServer _server = new();
    private readonly HttpClient _http;
    private readonly PictureFiles _pictures;

    public PictureDownloadTests()
    {
        _http = new HttpClient(_server);
        _pictures = new PictureFiles(_folder.File("art"), _http, new LogFile(_folder.File("test.log")));
    }

    public void Dispose()
    {
        _pictures.Dispose();
        _http.Dispose();
        _server.Dispose();
        _folder.Dispose();
    }

    [Fact]
    public async Task Pictures_that_were_scrolled_past_are_never_downloaded()
    {
        using var scrolledPast = new CancellationTokenSource();
        var first = Enumerable.Range(0, 6).Select(index => Get($"first-{index}")).ToList();
        var skipped = Enumerable.Range(0, 20).Select(index => Get($"skipped-{index}", scrolledPast.Token)).ToList();
        var wanted = Get("wanted");

        await scrolledPast.CancelAsync();
        _server.Answer.SetResult();

        Assert.All(await Task.WhenAll(first), Assert.NotNull);
        Assert.NotNull(await wanted);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Task.WhenAll(skipped));
        Assert.DoesNotContain(_server.Asked, address => address.Contains("skipped"));
    }

    [Fact]
    public async Task Someone_leaving_does_not_stop_the_download_for_the_others()
    {
        using var leaving = new CancellationTokenSource();
        var left = Get("cover", leaving.Token);
        var stayed = Get("cover");

        await leaving.CancelAsync();
        _server.Answer.SetResult();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => left);
        Assert.NotNull(await stayed);
        Assert.Single(_server.Asked);
    }

    private Task<string?> Get(string name, CancellationToken cancellation = default) =>
        _pictures.GetAsync($"https://pictures.test/{name}", mayDownload: true, cancellation);

    /// <summary>Holds every answer back until the test says so.</summary>
    private sealed class SlowServer : HttpMessageHandler
    {
        public TaskCompletionSource Answer { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public List<string> Asked { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            lock (Asked)
            {
                Asked.Add(request.RequestUri!.AbsoluteUri);
            }

            await Answer.Task.WaitAsync(cancellationToken);
            var picture = new ByteArrayContent([1, 2, 3]);
            picture.Headers.ContentType = new("image/png");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = picture };
        }
    }
}
