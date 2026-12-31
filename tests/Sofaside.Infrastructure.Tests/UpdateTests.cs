using System.IO.Compression;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Sofaside.Infrastructure.Updates;

namespace Sofaside.Infrastructure.Tests;

public sealed class UpdateTests : IDisposable
{
    private const string Zip =
        "https://github.com/ShahwanS/sofaside/releases/download/v0.3.0/Sofaside-0.3.0.zip";
    private static readonly Version Current = new(0, 2, 0);
    private static readonly Progress<double> Nobody = new();
    private readonly TemporaryFolder _folder = new();
    private readonly FakeGitHub _gitHub = new();
    private readonly HttpClient _http;

    public UpdateTests() => _http = new HttpClient(_gitHub);

    public void Dispose()
    {
        _http.Dispose();
        _folder.Dispose();
    }

    [Theory]
    [InlineData("v0.3.0", Zip, "sha256:ab", true)]
    [InlineData("v0.10.0", Zip, "sha256:ab", true)]
    [InlineData("v0.2.0", Zip, "sha256:ab", false)]
    [InlineData("v0.1.9", Zip, "sha256:ab", false)]
    [InlineData("v0.3.0", Zip, "", false)]
    [InlineData("v0.3.0", "https://example.test/Sofaside-0.3.0.zip", "sha256:ab", false)]
    public async Task Offers_only_a_newer_version_that_can_be_checked(
        string tag, string address, string sum, bool isOffered)
    {
        _gitHub.Release = $$"""
            { "tag_name": "{{tag}}", "assets": [
              { "name": "Sofaside.zip", "browser_download_url": "{{address}}", "digest": "{{sum}}" }] }
            """;

        var update = await new UpdateSource(_http).FindAsync(Current, CancellationToken.None);

        Assert.Equal(isOffered, update is not null);
    }

    [Fact]
    public async Task Nothing_released_yet_is_not_a_problem() =>
        Assert.Null(await new UpdateSource(_http).FindAsync(Current, CancellationToken.None));

    [Fact]
    public async Task Unpacks_a_new_version_once_and_removes_it_after_it_was_installed()
    {
        _gitHub.Download = Pack(("Sofaside/Sofaside.exe", "new"));
        var folder = new UpdateFolder(_folder.File("update"), _http);

        var program = await folder.PrepareAsync(Update(_gitHub.Download), Nobody, CancellationToken.None);
        await folder.PrepareAsync(Update(_gitHub.Download), Nobody, CancellationToken.None);

        Assert.Equal("new", await File.ReadAllTextAsync(program));
        Assert.Equal(1, _gitHub.Downloads);
        folder.CleanUp(Current);
        Assert.True(File.Exists(program));
        folder.CleanUp(new Version(0, 3, 0));
        Assert.False(File.Exists(program));
    }

    [Fact]
    public void Adds_new_files_to_the_list_the_installer_keeps()
    {
        var (from, to) = (_folder.File("from"), _folder.File("to"));
        Directory.CreateDirectory(from);
        Directory.CreateDirectory(to);
        var list = Path.Combine(to, FileReplacement.InstalledFiles);
        File.WriteAllText(Path.Combine(from, "new.dll"), "");
        FileReplacement.Run(from, to);
        Assert.False(File.Exists(list));

        File.WriteAllLines(list, ["old.dll", "NEW.dll"]);
        File.WriteAllText(Path.Combine(from, "newer.dll"), "");
        FileReplacement.Run(from, to);

        Assert.Equal(["old.dll", "NEW.dll", "newer.dll"], File.ReadAllLines(list));
    }

    [Fact]
    public async Task Refuses_a_download_that_is_not_what_was_released()
    {
        _gitHub.Download = Pack(("Sofaside/Sofaside.exe", "someone else's"));
        var folder = new UpdateFolder(_folder.File("update"), _http);

        await Assert.ThrowsAsync<InvalidDataException>(
            () => folder.PrepareAsync(Update(Pack(("Sofaside/Sofaside.exe", "new"))), Nobody, CancellationToken.None));

        Assert.Empty(Directory.GetDirectories(_folder.File("update")));
    }

    [Fact]
    public void Replaces_the_program_and_keeps_the_users_data()
    {
        var (from, to) = (Write("new", ("Sofaside.exe", "2"), (@"lib\extra.dll", "2")),
            Write("app", ("Sofaside.exe", "1"), (@"data\sofaside.db", "mine")));

        FileReplacement.Run(from, to);

        Assert.Equal("2", File.ReadAllText(Path.Combine(to, "Sofaside.exe")));
        Assert.Equal("2", File.ReadAllText(Path.Combine(to, @"lib\extra.dll")));
        Assert.Equal("mine", File.ReadAllText(Path.Combine(to, @"data\sofaside.db")));
        Assert.Equal(3, Directory.GetFiles(to, "*", SearchOption.AllDirectories).Length);
    }

    [Fact]
    public void An_old_file_still_in_use_is_removed_later()
    {
        var (from, to) = (Write("new", ("a.dll", "2")), Write("app", ("a.dll", "1")));

        // Windows lets a program's files be renamed while it runs, but not deleted.
        File.Copy(Path.Combine(Environment.SystemDirectory, "version.dll"), Path.Combine(to, "a.dll"), overwrite: true);
        var inUse = NativeLibrary.Load(Path.Combine(to, "a.dll"));
        FileReplacement.Run(from, to);
        Assert.Equal("2", File.ReadAllText(Path.Combine(to, "a.dll")));
        Assert.Equal(2, Directory.GetFiles(to).Length);
        NativeLibrary.Free(inUse);

        FileReplacement.CleanUp(to);
        Assert.Single(Directory.GetFiles(to));
    }

    [Fact]
    public void Puts_everything_back_when_one_file_cant_be_replaced()
    {
        var (from, to) = (Write("new", ("a.dll", "2"), ("b.dll", "2"), ("c.dll", "2")),
            Write("app", ("a.dll", "1"), ("c.dll", "1")));
        using (File.Open(Path.Combine(to, "c.dll"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.ThrowsAny<IOException>(() => FileReplacement.Run(from, to));
        }

        Assert.Equal("1", File.ReadAllText(Path.Combine(to, "a.dll")));
        Assert.Equal("1", File.ReadAllText(Path.Combine(to, "c.dll")));
        Assert.Equal(2, Directory.GetFiles(to).Length);
    }

    private static Update Update(byte[] zip) =>
        new(new Version(0, 3, 0), new Uri(Zip), Convert.ToHexString(SHA256.HashData(zip)), zip.Length);

    private static byte[] Pack(params (string Name, string Content)[] files)
    {
        using var memory = new MemoryStream();
        using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in files)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open());
                writer.Write(content);
            }
        }

        return memory.ToArray();
    }

    private string Write(string folder, params (string Name, string Content)[] files)
    {
        foreach (var (name, content) in files)
        {
            var path = Path.Combine(_folder.File(folder), name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);
        }

        return _folder.File(folder);
    }

    private sealed class FakeGitHub : HttpMessageHandler
    {
        public string? Release { get; set; }
        public byte[] Download { get; set; } = [];
        public int Downloads { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            if (request.RequestUri!.AbsoluteUri == Zip)
            {
                Downloads++;
                return Task.FromResult(new HttpResponseMessage { Content = new ByteArrayContent(Download) });
            }

            return Task.FromResult(Release is null
                ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : new HttpResponseMessage { Content = new StringContent(Release) });
        }
    }
}
