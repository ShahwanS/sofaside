using Alcove.App.Playing;
using Alcove.App.Startup;
using Alcove.Core.Games;
using Alcove.Core.Stores;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Alcove.App.Accounts;

/// <summary>What was found in each store, with the sign-ins. Stores without anything to say share one line.</summary>
internal sealed partial class StoreListViewModel : ObservableObject
{
    public const string WhySignIn = "Without it, Alcove only sees the games on this PC. Sign in, and every game you "
        + "own in that store shows up, with the hours you played. You sign in on the store's own page, and Alcove "
        + "doesn't keep your password.";

    private readonly AppServices _services;
    private readonly INavigator _navigator;

    public StoreListViewModel(AppServices services, INavigator navigator)
    {
        _services = services;
        _navigator = navigator;
        Refresh();
    }

    [ObservableProperty]
    public partial IReadOnlyList<StoreStatusViewModel> Stores { get; private set; } = [];

    /// <summary>The other stores Alcove knows, so people see that theirs would work too.</summary>
    [ObservableProperty]
    public partial string? AlsoKnown { get; private set; }

    /// <summary>Gone once the user is signed in everywhere.</summary>
    [ObservableProperty]
    public partial bool ExplainsSignIn { get; private set; }

    public void Refresh()
    {
        var results = _services.Updater.Results.Where(result => result.Store.Id != StoreId.Manual).ToList();
        var shown = results.Where(result => HasSomethingToSay(result)).ToList();
        var others = results.Except(shown).Select(result => result.Store.DisplayName).ToList();
        Stores = shown.Select(Describe).ToList();
        ExplainsSignIn = _services.Accounts.SignedOut.Count > 0;
        AlsoKnown = others.Count > 0 ? $"Nothing found from {string.Join(", ", others)}." : null;
    }

    private bool HasSomethingToSay(StoreResult result) =>
        result.Failed
        || result.Scan?.Games.Any(game => game.IsInstalled) == true
        || _services.Accounts.Find(result.Store.Id) is not null;

    private StoreStatusViewModel Describe(StoreResult result)
    {
        var store = result.Store.Id;
        var account = _services.Accounts.Find(store);
        var status = account is null ? null : _services.Accounts.StatusOf(store);
        IRelayCommand command = status?.State is AccountState.SignedIn or AccountState.Unreachable
            ? new RelayCommand(() => SignOut(account!))
            : new AsyncRelayCommand(() => SignInAsync(account!));
        return StoreStatusViewModel.Create(result, status, command);
    }

    private async Task SignInAsync(IStoreAccount account)
    {
        if (SignInWindow.Ask(account, _services.Folders.SignInBrowser) is not { } code)
        {
            return;
        }

        if (!await _services.Accounts.SignInAsync(account, code))
        {
            _navigator.Say($"{account.DisplayName} didn't accept the sign-in. Try again in a moment.");
            return;
        }

        _navigator.Say($"Signed in to {account.DisplayName}. Getting your games…");
        await _navigator.RefreshLibraryAsync();
        var count = _services.Library.Entries.Count(entry => entry.Game.Store == account.Store);
        _navigator.Say(_services.Accounts.StatusOf(account.Store).State == AccountState.SignedIn
            ? $"{account.DisplayName} is up to date: {count} games."
            : $"{account.DisplayName} didn't send your games. Alcove tries again later.");
    }

    private void SignOut(IStoreAccount account)
    {
        _services.Accounts.SignOut(account.Store);
        _navigator.Say($"Signed out of {account.DisplayName}. Your games stay in the library.");
        _ = _navigator.RefreshLibraryAsync();
    }
}
