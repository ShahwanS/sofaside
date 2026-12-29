using System.Windows;
using System.Windows.Controls;

namespace Sofaside.App.Controls;

/// <summary>One screenshot by its address. <see cref="Picture"/> itself wants a list to choose from.</summary>
internal sealed class ScreenshotPicture : Decorator
{
    public static readonly DependencyProperty AddressProperty = DependencyProperty.Register(
        nameof(Address), typeof(string), typeof(ScreenshotPicture), new PropertyMetadata(null, OnAddressChanged));

    public static readonly DependencyProperty ShowWholeProperty = DependencyProperty.Register(
        nameof(ShowWhole), typeof(bool), typeof(ScreenshotPicture), new PropertyMetadata(false, OnShowWholeChanged));

    public ScreenshotPicture() => Child = new Picture { Corner = 8 };

    public string? Address
    {
        get => (string?)GetValue(AddressProperty);
        set => SetValue(AddressProperty, value);
    }

    /// <summary>Fits the whole picture in the space instead of filling it.</summary>
    public bool ShowWhole
    {
        get => (bool)GetValue(ShowWholeProperty);
        set => SetValue(ShowWholeProperty, value);
    }

    private static void OnShowWholeChanged(DependencyObject element, DependencyPropertyChangedEventArgs e) =>
        ((Picture)((ScreenshotPicture)element).Child).Fit = (bool)e.NewValue ? PictureFit.Whole : PictureFit.Fill;

    private static void OnAddressChanged(DependencyObject element, DependencyPropertyChangedEventArgs e) =>
        ((Picture)((ScreenshotPicture)element).Child).Sources = [(string?)e.NewValue];
}
