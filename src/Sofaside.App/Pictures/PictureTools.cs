using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Sofaside.App.Pictures;

internal static class PictureTools
{
    private const int BytesPerPixel = 4;

    /// <param name="path">The file.</param>
    /// <param name="width">Makes it this wide at once, which is quicker and takes less memory.</param>
    public static BitmapImage Decode(string path, int? width = null)
    {
        using var stream = File.OpenRead(path);
        var picture = new BitmapImage();
        picture.BeginInit();
        picture.CacheOption = BitmapCacheOption.OnLoad;
        picture.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
        picture.StreamSource = stream;
        if (width is { } wanted)
        {
            picture.DecodePixelWidth = wanted;
        }

        picture.EndInit();
        picture.Freeze();
        return picture;
    }

    /// <summary>The strongest colour in a picture, dark enough for white text to stay readable on it.</summary>
    public static Color FindTint(BitmapSource picture)
    {
        const double sampleSize = 24;
        const double brightestChannel = 95;
        var small = new TransformedBitmap(
            picture,
            new ScaleTransform(sampleSize / picture.PixelWidth, sampleSize / picture.PixelHeight));
        var pixels = ReadPixels(small, out _, out _);

        double red = 0, green = 0, blue = 0, total = 0;
        for (var i = 0; i < pixels.Length; i += BytesPerPixel)
        {
            double strongest = Math.Max(pixels[i], Math.Max(pixels[i + 1], pixels[i + 2]));
            double weakest = Math.Min(pixels[i], Math.Min(pixels[i + 1], pixels[i + 2]));
            var weight = (Math.Pow(strongest - weakest, 2) / byte.MaxValue) + 1;
            blue += pixels[i] * weight;
            green += pixels[i + 1] * weight;
            red += pixels[i + 2] * weight;
            total += weight;
        }

        var scale = brightestChannel / Math.Max(1, Math.Max(red, Math.Max(green, blue)) / total) / total;
        return Color.FromRgb((byte)(red * scale), (byte)(green * scale), (byte)(blue * scale));
    }

    public static Color Mix(Color from, Color to, double amount) => Color.FromRgb(
        (byte)(from.R + ((to.R - from.R) * amount)),
        (byte)(from.G + ((to.G - from.G) * amount)),
        (byte)(from.B + ((to.B - from.B) * amount)));

    /// <summary>The logo without its empty border, or null when the picture isn't one.</summary>
    public static BitmapSource? TakeLogo(BitmapSource picture)
    {
        var trimmed = TrimEmptyBorder(picture);
        return IsBanner(trimmed) ? null : trimmed;
    }

    /// <summary>Some stores have a banner where the logo should be. A real logo has gaps between its letters.</summary>
    public static bool IsBanner(BitmapSource trimmedLogo)
    {
        const byte solid = 250;
        const double fewestGaps = 0.04;
        var pixels = ReadPixels(trimmedLogo, out var width, out var height);
        var gaps = Enumerable.Range(0, width * height).Count(index => pixels[(index * BytesPerPixel) + 3] < solid);
        return gaps < fewestGaps * width * height;
    }

    /// <summary>Cuts the empty border off a logo, so it lines up with the text below it.</summary>
    private static BitmapSource TrimEmptyBorder(BitmapSource logo)
    {
        const byte visible = 40;
        const int smallestLogo = 20;
        var pixels = ReadPixels(logo, out var width, out var height);
        int left = width, top = height, right = -1, bottom = -1;
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                if (pixels[(((y * width) + x) * BytesPerPixel) + 3] > visible)
                {
                    left = Math.Min(left, x);
                    right = Math.Max(right, x);
                    top = Math.Min(top, y);
                    bottom = Math.Max(bottom, y);
                }
            }
        }

        if (right - left < smallestLogo)
        {
            return logo;
        }

        var trimmed = new CroppedBitmap(logo, new Int32Rect(left, top, right - left + 1, bottom - top + 1));
        trimmed.Freeze();
        return trimmed;
    }

    private static byte[] ReadPixels(BitmapSource picture, out int width, out int height)
    {
        var readable = new FormatConvertedBitmap(picture, PixelFormats.Bgra32, null, 0);
        width = readable.PixelWidth;
        height = readable.PixelHeight;
        var pixels = new byte[width * height * BytesPerPixel];
        readable.CopyPixels(pixels, width * BytesPerPixel, 0);
        return pixels;
    }
}
