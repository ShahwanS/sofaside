using Alcove.App.Startup;
using Alcove.Core.Recaps;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Alcove.App.Recaps;

/// <summary>
/// Whether there is a year to look back at, and which. The menu only has it around New Year. Settings always leads
/// there.
/// </summary>
internal sealed class RecapOffer : ObservableObject
{
    private readonly AppServices _services;
    private readonly int _year = YearRecap.YearFor(DateTimeOffset.Now);

    public RecapOffer(AppServices services)
    {
        _services = services;
        services.Updater.Changed += (_, _) => OnPropertyChanged(nameof(IsInMenu));
    }

    public string Title => $"Your {_year}";

    public bool IsInMenu => YearRecap.IsSeason(DateTimeOffset.Now) && LookBack().IsWorthShowing;

    public YearRecap LookBack() => _services.YearBook.LookBack(_year, _services.Library.Entries);
}
