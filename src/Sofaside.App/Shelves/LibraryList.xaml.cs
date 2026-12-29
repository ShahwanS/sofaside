using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Sofaside.App.Controls;

namespace Sofaside.App.Shelves;

public partial class LibraryList : UserControl
{
    private LibraryViewModel? _library;

    public LibraryList()
    {
        InitializeComponent();
        Loaded += (_, _) => Follow(DataContext as LibraryViewModel);
        Unloaded += (_, _) => Follow(null);
        DataContextChanged += (_, _) => Follow(IsLoaded ? DataContext as LibraryViewModel : null);
    }

    /// <summary>A game can also be chosen on the other side, for example among the similar ones.</summary>
    private void Follow(LibraryViewModel? library)
    {
        _library?.PropertyChanged -= OnLibraryChanged;
        _library = library;
        _library?.PropertyChanged += OnLibraryChanged;
        ShowChosenRow();
    }

    private void OnLibraryChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LibraryViewModel.Chosen))
        {
            ShowChosenRow();
        }
    }

    private void ShowChosenRow() => Dispatcher.BeginInvoke(
        DispatcherPriority.Loaded, () => FindChosenRow(Rows)?.BringIntoView());

    private static FrameworkElement? FindChosenRow(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            var row = child is ChoiceButton { IsSelected: true } chosen ? chosen : FindChosenRow(child);
            if (row is not null)
            {
                return row;
            }
        }

        return null;
    }
}
