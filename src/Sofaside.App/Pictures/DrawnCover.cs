using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Sofaside.App.Pictures;

/// <summary>
/// Draws a cover for a game that nobody has one for: its icon and its name, on the icon's own colour.
/// </summary>
internal static partial class DrawnCover
{
    private const int Width = 600;
    private const int Height = 900;
    private const int IconSize = 256;
    private const double Border = 48;

    /// <returns>The picture as a file's content.</returns>
    /// <param name="name">The game's name.</param>
    /// <param name="program">Where its icon is, or null when it isn't installed.</param>
    public static byte[] Draw(string name, string? program)
    {
        var icon = program is null ? null : ReadIcon(program);
        var tint = icon is null ? TintFor(name) : PictureTools.FindTint(icon);
        var visual = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
        using (var context = visual.RenderOpen())
        {
            var floor = PictureTools.Mix(tint, Colors.Black, 0.72);
            context.DrawRectangle(new LinearGradientBrush(tint, floor, 90), null, new Rect(0, 0, Width, Height));
            var title = Write(name);
            if (icon is null)
            {
                context.DrawText(title, new Point(Border, (Height - title.Height) / 2));
            }
            else
            {
                context.DrawImage(icon, new Rect((Width - IconSize) / 2, 210, IconSize, IconSize));
                context.DrawText(title, new Point(Border, 560));
            }
        }

        var picture = new RenderTargetBitmap(Width, Height, 96, 96, PixelFormats.Pbgra32);
        picture.Render(visual);
        using var file = new MemoryStream();
        new PngBitmapEncoder { Frames = { BitmapFrame.Create(picture) } }.Save(file);
        return file.ToArray();
    }

    private static FormattedText Write(string name)
    {
        var face = new Typeface(
            new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        var size = name.Length > 28 ? 46 : 58;
        return new FormattedText(
            name, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, face, size, Brushes.White, pixelsPerDip: 1)
        {
            MaxTextWidth = Width - (2 * Border),
            MaxLineCount = 4,
            TextAlignment = TextAlignment.Center,
            Trimming = TextTrimming.WordEllipsis,
        };
    }

    /// <summary>Always the same for a name, and different for most others.</summary>
    private static Color TintFor(string name)
    {
        Color[] tints =
        [
            Color.FromRgb(38, 70, 95), Color.FromRgb(88, 44, 60), Color.FromRgb(40, 84, 70),
            Color.FromRgb(92, 62, 34), Color.FromRgb(66, 52, 95), Color.FromRgb(58, 66, 78),
        ];
        return tints[name.Sum(letter => letter) % tints.Length];
    }

    private static BitmapSource? ReadIcon(string program)
    {
        if (PrivateExtractIcons(program, 0, IconSize, IconSize, out var icon, out _, 1, 0) is not 1 || icon == 0)
        {
            return null;
        }

        try
        {
            return Imaging.CreateBitmapSourceFromHIcon(icon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
        }
        finally
        {
            DestroyIcon(icon);
        }
    }

    [LibraryImport("user32", EntryPoint = "PrivateExtractIconsW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint PrivateExtractIcons(
        string file, int first, int width, int height, out nint icon, out uint id, uint count, uint flags);

    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyIcon(nint icon);
}
