using CommunityToolkit.Mvvm.ComponentModel;
using Shelf.Core.Games;

namespace Shelf.App.Shelves;

/// <summary>A tab above the library. The one without a store shows everything.</summary>
internal sealed partial class StoreTabViewModel(StoreId? store, string name) : ObservableObject
{
    public StoreId? Store => store;

    public string Name => name;

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}
