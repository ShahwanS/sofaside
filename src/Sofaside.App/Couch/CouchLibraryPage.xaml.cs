using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Sofaside.App.Shelves;

namespace Sofaside.App.Couch;

/// <summary>Who has a keyboard on the sofa can simply start typing.</summary>
public partial class CouchLibraryPage : UserControl
{
    public CouchLibraryPage() => InitializeComponent();

    private LibraryViewModel? Library => DataContext as LibraryViewModel;

    protected override void OnTextInput(TextCompositionEventArgs e)
    {
        base.OnTextInput(e);
        if (!e.Handled && e.Text.Length > 0 && !char.IsControl(e.Text[0]))
        {
            Library?.Type(e.Text);
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Key.Back && Library is { IsSearching: true } library)
        {
            library.PressKey("Delete");
            e.Handled = true;
        }
    }

    private void OnLettersShown(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (Letters.IsVisible)
        {
            var toFirst = new TraversalRequest(FocusNavigationDirection.First);
            Dispatcher.BeginInvoke(() => Letters.MoveFocus(toFirst), DispatcherPriority.Input);
        }
    }
}
