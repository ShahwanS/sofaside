using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Sofaside.Infrastructure;

namespace Sofaside.App.Pictures;

/// <summary>
/// Copies of pictures at the size they are shown, because reading a large one just to show it small is slow. They
/// can be made again at any time, so the oldest are deleted when there are too many.
/// </summary>
internal sealed class SmallPictures(string folder, LogFile log)
{
    private const long LargestFolder = 300L * 1024 * 1024;
    private const int Quality = 92;

    /// <summary>Where the copy of a file is or would be. A file that was changed gets a new copy.</summary>
    public string PathFor(string original, int width)
    {
        var version = File.GetLastWriteTimeUtc(original).Ticks.ToString(CultureInfo.InvariantCulture);
        var name = SHA256.HashData(Encoding.UTF8.GetBytes($"{original}|{version}|{width}"));
        return Path.Combine(folder, Convert.ToHexString(name)[..40]);
    }

    /// <summary>The copy, or null when there is none yet or it was damaged.</summary>
    public BitmapImage? Read(string path)
    {
        try
        {
            return File.Exists(path) ? PictureTools.Decode(path) : null;
        }
        catch (Exception problem) when (problem is IOException or NotSupportedException or ArgumentException
            or UnauthorizedAccessException or OverflowException or COMException)
        {
            log.Write("Couldn't read a small copy of a picture", problem);
            TryDelete(path);
            return null;
        }
    }

    /// <summary>Failing to keep a copy is no problem: the picture itself is there.</summary>
    public void Keep(BitmapSource picture, string path)
    {
        var unfinished = $"{path}.{Guid.NewGuid():N}";
        try
        {
            Directory.CreateDirectory(folder);
            BitmapEncoder encoder = HasGaps(picture)
                ? new PngBitmapEncoder()
                : new JpegBitmapEncoder { QualityLevel = Quality };
            encoder.Frames.Add(BitmapFrame.Create(picture));
            using (var file = File.Create(unfinished))
            {
                encoder.Save(file);
            }

            File.Move(unfinished, path, overwrite: false);
        }
        catch (IOException) when (File.Exists(path))
        {
            // The same picture was on the page twice, and the other one was quicker.
            File.Delete(unfinished);
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            log.Write("Couldn't keep a small copy of a picture", problem);
        }
    }

    /// <summary>Deletes the oldest copies until the rest fits.</summary>
    public void TidyUp(long largestFolder = LargestFolder)
    {
        if (!Directory.Exists(folder))
        {
            return;
        }

        try
        {
            long size = 0;
            foreach (var file in new DirectoryInfo(folder).GetFiles().OrderByDescending(file => file.LastWriteTimeUtc))
            {
                size += file.Length;
                if (size > largestFolder)
                {
                    file.Delete();
                }
            }
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            log.Write("Couldn't tidy up the small pictures", problem);
        }
    }

    /// <summary>A damaged copy has to go, or a new one could never take its place.</summary>
    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            // Then the picture itself is read each time, which is only slower.
        }
    }

    private static bool HasGaps(BitmapSource picture) =>
        picture.Format != PixelFormats.Bgr32 && picture.Format != PixelFormats.Bgr24
        && picture.Format != PixelFormats.Gray8;
}
