using System.Windows.Media;
using System.Windows.Media.Imaging;
using Sofaside.App.Pictures;

namespace Sofaside.App.Tests;

public sealed class PictureToolsTests
{
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(30, false)]
    public void A_picture_without_gaps_is_no_logo(int percentEmpty, bool isBanner)
    {
        const int side = 10;
        var pixels = new byte[side * side * 4];
        for (var index = percentEmpty; index < side * side; index++)
        {
            pixels[(index * 4) + 3] = byte.MaxValue;
        }

        var picture = BitmapSource.Create(side, side, 96, 96, PixelFormats.Bgra32, null, pixels, side * 4);

        Assert.Equal(isBanner, PictureTools.IsBanner(picture));
    }
}
