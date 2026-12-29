using System.Windows.Controls;
using System.Windows.Threading;

namespace Sofaside.App.Couch;

/// <summary>The top of the screen in couch mode: where to go, and the time, because the taskbar is covered.</summary>
public partial class CouchBar : UserControl
{
    private readonly DispatcherTimer _clock = new(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(5) };

    public CouchBar()
    {
        InitializeComponent();
        _clock.Tick += (_, _) => ShowTime();
        IsVisibleChanged += (_, _) =>
        {
            ShowTime();
            _clock.IsEnabled = IsVisible;
        };
    }

    private void ShowTime() => Time.Text = DateTime.Now.ToShortTimeString();
}
