using System.IO;
using System.Net.Http;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Sofaside.App.Pictures;
using Sofaside.Infrastructure;
using Sofaside.Infrastructure.Pictures;

namespace Sofaside.App.Tests;

public sealed class PictureLoaderTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("sofaside-pictures").FullName;
    private readonly HttpClient _http = new();
    private readonly LogFile _log;
    private readonly PictureFiles _files;

    public PictureLoaderTests()
    {
        _log = new LogFile(Path.Combine(_folder, "test.log"));
        _files = new PictureFiles(Path.Combine(_folder, "art"), _http, _log);
    }

    private string Copies => Path.Combine(_folder, "small");

    public void Dispose()
    {
        _files.Dispose();
        _http.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task A_large_picture_is_kept_small_and_read_from_there_the_next_time()
    {
        var original = Save("cover.png", 600, 900);

        using (var loader = Open())
        {
            var shown = await loader.LoadAsync([original], 160);
            Assert.Equal((160, 240), (shown!.PixelWidth, shown.PixelHeight));
            Assert.True(shown.IsFrozen);
        }

        var copy = Assert.Single(Directory.GetFiles(Copies));
        using var next = Open();
        Assert.Equal(160, (await next.LoadAsync([original], 160))!.PixelWidth);
        Assert.Equal(copy, Assert.Single(Directory.GetFiles(Copies)));
    }

    [Fact]
    public async Task A_picture_that_changed_is_read_again()
    {
        var original = Save("cover.png", 600, 900);
        using (var loader = Open())
        {
            await loader.LoadAsync([original], 160);
        }

        Save("cover.png", 600, 300);
        File.SetLastWriteTimeUtc(original, DateTime.UtcNow.AddMinutes(1));

        using var next = Open();
        Assert.Equal(80, (await next.LoadAsync([original], 160))!.PixelHeight);
    }

    [Fact]
    public async Task A_damaged_copy_does_not_hide_the_picture()
    {
        var original = Save("cover.png", 600, 900);
        using (var loader = Open())
        {
            await loader.LoadAsync([original], 160);
        }

        File.WriteAllText(Assert.Single(Directory.GetFiles(Copies)), "damaged");

        using var next = Open();
        Assert.NotNull(await next.LoadAsync([original], 160));
    }

    [Fact]
    public async Task A_picture_that_nobody_wants_any_more_is_not_given_up_for_good()
    {
        var original = Save("cover.png", 600, 900);
        using var loader = Open();

        Assert.Null(await loader.LoadAsync([original], 160, cancellation: new CancellationToken(canceled: true)));

        Assert.NotNull(await loader.LoadAsync([original], 160));
    }

    [Fact]
    public void Memory_keeps_what_was_shown_last_and_stays_within_its_limit()
    {
        const int side = 10;
        const int bytes = side * side * 4;
        var memory = new PictureMemory(bytes * 4);
        var pictures = Enumerable.Range(0, 6).Select(_ => Draw(side, side)).ToList();
        foreach (var (index, picture) in pictures.Index())
        {
            memory.Keep(new PictureKey($"{index}", side, false), picture);
            Assert.NotNull(memory.Find(new PictureKey("0", side, false)));
        }

        Assert.Equal(bytes * 4, memory.Size);
        memory.Clear();
        Assert.Equal(0, memory.Size);
        GC.KeepAlive(pictures);
    }

    [Fact]
    public void The_oldest_copies_go_when_there_are_too_many()
    {
        Directory.CreateDirectory(Copies);
        foreach (var age in Enumerable.Range(0, 4))
        {
            var file = Path.Combine(Copies, $"{age}");
            File.WriteAllBytes(file, new byte[100]);
            File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddDays(-age));
        }

        new SmallPictures(Copies, _log).TidyUp(largestFolder: 250);

        Assert.Equal(["0", "1"], Directory.GetFiles(Copies).Select(Path.GetFileName).Order());
    }

    private static BitmapSource Draw(int width, int height)
    {
        var picture = BitmapSource.Create(
            width, height, 96, 96, PixelFormats.Bgr32, null, new byte[width * height * 4], width * 4);
        picture.Freeze();
        return picture;
    }

    private PictureLoader Open() => new(_files, new SmallPictures(Copies, _log), () => false, _log);

    private string Save(string name, int width, int height)
    {
        var path = Path.Combine(_folder, name);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(Draw(width, height)));
        using var file = File.Create(path);
        encoder.Save(file);
        return path;
    }
}
