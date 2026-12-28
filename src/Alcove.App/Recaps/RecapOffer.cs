using Alcove.App.Startup;
using Alcove.Core.Recaps;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Alcove.App.Recaps;

/// <summary>
/// What there is to look back at: the year, or everything so far for someone who wasn't here in January. The menu only
/// has it around New Year. Settings always leads there.
/// </summary>
internal sealed class RecapOffer : ObservableObject
{
    private readonly AppServices _services;
    private readonly int _year = YearRecap.YearFor(DateTimeOffset.Now);

    public RecapOffer(AppServices services)
    {
        _services = services;
        services.Updater.Changed += (_, _) => OnPropertyChanged("");
    }

    public string Title => LookBack().HasYearsHours ? $"Your {_year}" : "Your hours";

    public bool IsInMenu => YearRecap.IsSeason(DateTimeOffset.Now) && LookBack().IsWorthShowing;

    public YearRecap LookBack() => _services.YearBook.LookBack(_year, _services.Library.Entries);
}
