using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace Alcove.App.Controls;

/// <summary>A number that counts up to where it belongs.</summary>
internal sealed class CountingText : TextBlock
{
    public static readonly DependencyProperty NumberProperty = DependencyProperty.Register(
        nameof(Number),
        typeof(double),
        typeof(CountingText),
        new PropertyMetadata(0d, (text, e) => ((CountingText)text).Show((double)e.NewValue)));

    private static readonly DependencyProperty ShownProperty = DependencyProperty.Register(
        "Shown",
        typeof(double),
        typeof(CountingText),
        new PropertyMetadata(0d, (text, e) => ((CountingText)text).Show((double)e.NewValue)));

    private static readonly TimeSpan Duration = TimeSpan.FromSeconds(1.6);

    public double Number
    {
        get => (double)GetValue(NumberProperty);
        set => SetValue(NumberProperty, value);
    }

    public void CountUp()
    {
        if (Motion.IsOn)
        {
            var ease = new QuarticEase { EasingMode = EasingMode.EaseOut };
            BeginAnimation(ShownProperty, new DoubleAnimation(0, Number, Duration) { EasingFunction = ease });
        }
    }

    private void Show(double number) =>
        Text = Math.Round(number).ToString("N0", CultureInfo.InvariantCulture);
}
