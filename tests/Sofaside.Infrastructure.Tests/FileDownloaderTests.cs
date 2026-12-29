using System.Net;
using System.Text;
using Sofaside.Infrastructure.Downloads;

namespace Sofaside.Infrastructure.Tests;

public sealed class FileDownloaderTests : IDisposable
{
    /// <summary>The sum of "0123456789".</summary>
    private const string Md5 = "781E5E245D69B566979B86E28D23F2C7";

    private static readonly Uri Address = new("https://cdn.test/setup.exe");
    private readonly TemporaryFolder _folder = new();
    private readonly FakeServer _server = new();
    private readonly HttpClient _http;
    private readonly string _path;

    public FileDownloaderTests()
    {
        _http = new HttpClient(_server);
        _path = _folder.File("setup.exe");
    }

    public void Dispose()
    {
        _http.Dispose();
        _folder.Dispose();
    }

    [Fact]
    public async Task Goes_on_where_it_stopped()
    {
        await File.WriteAllTextAsync(_path + ".part", "0123");
        long last = 0;

        await DownloadAsync(here => last = here);

        Assert.Equal("0123456789", await File.ReadAllTextAsync(_path));
        Assert.Equal(["bytes=4-"], _server.Ranges);
        Assert.Equal(10, last);
        Assert.False(File.Exists(_path + ".part"));
    }

    [Theory]
    [InlineData("0123", false)]
    [InlineData("0123456789", true)]
    public async Task Copes_with_servers_that_have_no_rest_to_give(string here, bool knowsRanges)
    {
        _server.KnowsRanges = knowsRanges;
        await File.WriteAllTextAsync(_path + ".part", here);

        await DownloadAsync();

        Assert.Equal("0123456789", await File.ReadAllTextAsync(_path));
    }

    [Fact]
    public async Task A_damaged_file_is_never_kept()
    {
        await File.WriteAllTextAsync(_path + ".part", "XXXX");

        await Assert.ThrowsAsync<InvalidDataException>(() => DownloadAsync());
        Assert.False(File.Exists(_path));

        await DownloadAsync();
        Assert.Equal("0123456789", await File.ReadAllTextAsync(_path));
    }

    [Fact]
    public async Task What_is_here_is_not_downloaded_again()
    {
        await DownloadAsync();
        await DownloadAsync();

        Assert.Single(_server.Ranges);
    }

    private Task DownloadAsync(Action<long>? onProgress = null) =>
        new FileDownloader(_http).DownloadAsync(Address, _path, Md5, onProgress ?? (_ => { }), CancellationToken.None);

    private sealed class FakeServer : HttpMessageHandler
    {
        private static readonly byte[] Content = Encoding.ASCII.GetBytes("0123456789");

        public bool KnowsRanges { get; set; } = true;
        public List<string> Ranges { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Ranges.Add(request.Headers.Range?.ToString() ?? "");
            var start = KnowsRanges ? (int)(request.Headers.Range?.Ranges.Single().From ?? 0) : 0;
            var status = start == Content.Length ? HttpStatusCode.RequestedRangeNotSatisfiable
                : start > 0 ? HttpStatusCode.PartialContent
                : HttpStatusCode.OK;
            var rest = new ByteArrayContent(Content[start..]);
            return Task.FromResult(new HttpResponseMessage(status) { Content = rest });
        }
    }
}
