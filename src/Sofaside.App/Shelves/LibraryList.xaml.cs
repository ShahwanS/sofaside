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

    private void ShowChosenRow() => Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
    {
        // The row itself may not exist yet, so its list is asked to go there.
        foreach (var list in FindLists(Rows).Where(list => list.IsVisible))
        {
            var rows = ItemsControl.GetItemsOwner(list).Items.OfType<GameCardViewModel>().ToList();
            if (rows.FindIndex(row => row.IsChosen) is >= 0 and var index)
            {
                list.BringIndexIntoViewPublic(index);
            }
        }
    });

    private static IEnumerable<StretchingWrapPanel> FindLists(DependencyObject parent) =>
        Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(parent))
            .Select(index => VisualTreeHelper.GetChild(parent, index))
            .SelectMany(child => child is StretchingWrapPanel list ? [list] : FindLists(child));
}
