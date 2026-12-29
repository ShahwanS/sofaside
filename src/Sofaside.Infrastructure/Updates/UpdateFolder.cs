using System.IO.Compression;
using Sofaside.Infrastructure.Downloads;

namespace Sofaside.Infrastructure.Updates;

/// <summary>Where a new version waits, unpacked, until Sofaside closes.</summary>
public sealed class UpdateFolder(string path, HttpClient http)
{
    private const string Program = "Sofaside.exe";

    /// <summary>Downloads and unpacks a version. One that is already there isn't downloaded again.</summary>
    /// <param name="update">What to get.</param>
    /// <param name="onProgress">Told how much is here, from 0 to 1.</param>
    /// <param name="cancellation">Stops, and goes on from there the next time.</param>
    /// <returns>The new Sofaside, which can put itself in place of the old one.</returns>
    /// <exception cref="InvalidDataException">The zip is damaged or has no Sofaside in it.</exception>
    public async Task<string> PrepareAsync(
        Update update, IProgress<double> onProgress, CancellationToken cancellation)
    {
        var folder = Path.Combine(path, update.Version.ToString());
        if (Directory.Exists(folder))
        {
            return FindProgram(folder);
        }

        var zip = folder + ".zip";
        void Report(long here) => onProgress.Report(update.Size > 0 ? Math.Min(1, (double)here / update.Size) : 0);
        await new FileDownloader(http).DownloadAsync(update.Address, zip, update.Sha256, Report, cancellation)
            .ConfigureAwait(false);

        // Unpacked under another name first, so a folder with its real name is always complete.
        var unfinished = folder + ".new";
        if (Directory.Exists(unfinished))
        {
            Directory.Delete(unfinished, recursive: true);
        }

        await Task.Run(() => ZipFile.ExtractToDirectory(zip, unfinished), cancellation).ConfigureAwait(false);
        FindProgram(unfinished);
        Directory.Move(unfinished, folder);
        File.Delete(zip);
        return FindProgram(folder);
    }

    /// <summary>Removes versions that were installed. One that is still in use goes the next time.</summary>
    public void CleanUp(Version current)
    {
        var old = Directory.Exists(path)
            ? Directory.GetDirectories(path)
                .Where(folder => Version.TryParse(Path.GetFileName(folder), out var version) && version <= current)
            : [];
        foreach (var folder in old)
        {
            try
            {
                Directory.Delete(folder, recursive: true);
            }
            catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
            {
                // The new version may still be finishing its work there.
            }
        }
    }

    private static string FindProgram(string folder) =>
        Directory.EnumerateFiles(folder, Program, SearchOption.AllDirectories).FirstOrDefault()
            ?? throw new InvalidDataException($"The new version has no {Program}.");
}
