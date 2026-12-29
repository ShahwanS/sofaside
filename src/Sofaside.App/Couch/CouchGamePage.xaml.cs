using System.Windows.Controls;

namespace Sofaside.App.Couch;

public partial class CouchGamePage : UserControl
{
    private const double DarkestAfter = 420;
    private const double Darkest = 0.86;

    public CouchGamePage() => InitializeComponent();

    /// <summary>The picture steps back when the page moves on to rows and facts.</summary>
    private void OnScrolled(object sender, ScrollChangedEventArgs e)
    {
        if (e.OriginalSource == sender)
        {
            Dark.Opacity = Math.Clamp(e.VerticalOffset / DarkestAfter, 0, 1) * Darkest;
        }
    }
}
