using Sofaside.Infrastructure.Pictures;

namespace Sofaside.Infrastructure.Tests;

public sealed class PictureFilesTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly HttpClient _http = new();

    public void Dispose()
    {
        _http.Dispose();
        _folder.Dispose();
    }

    [Fact]
    public async Task A_kept_picture_is_found_after_the_folder_moved()
    {
        var original = _folder.File("cover.png");
        await File.WriteAllTextAsync(original, "picture");
        using var before = Open("before");
        var kept = before.Keep(original);

        Directory.Move(_folder.File("before"), _folder.File("after"));
        using var after = Open("after");

        Assert.Equal(
            Path.Combine(_folder.File("after"), Path.GetFileName(kept)),
            await after.GetAsync(kept, mayDownload: false));
    }

    [Fact]
    public async Task A_picture_that_is_gone_is_not_found()
    {
        using var pictures = Open("art");
        Assert.Null(await pictures.GetAsync(_folder.File("gone.png"), mayDownload: false));
    }

    private PictureFiles Open(string name) =>
        new(_folder.File(name), _http, new LogFile(_folder.File("test.log")));
}
