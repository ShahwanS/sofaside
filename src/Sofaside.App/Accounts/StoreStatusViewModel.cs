using CommunityToolkit.Mvvm.Input;
using Sofaside.App.Playing;

namespace Sofaside.App.Accounts;

/// <summary>One line about a store: what Sofaside found there, and whether the user is signed in.</summary>
/// <param name="Name">The store.</param>
/// <param name="Status">What there is to know about it.</param>
/// <param name="Action">What the button does, or null when there is no button.</param>
/// <param name="Command">Signs in or out.</param>
internal sealed record StoreStatusViewModel(string Name, string Status, string? Action, IRelayCommand Command)
{
    public bool HasAction => Action is not null;

    public static StoreStatusViewModel Create(StoreResult result, AccountStatus? account, IRelayCommand command)
    {
        var parts = new[] { Describe(result), account is null ? null : Describe(account) };
        return new StoreStatusViewModel(
            result.Store.DisplayName,
            string.Join("  ·  ", parts.OfType<string>()),
            account?.State switch
            {
                null => null,
                AccountState.SignedOut => "Sign in",
                AccountState.Ended => "Sign in again",
                _ => "Sign out",
            },
            command);
    }

    private static string? Describe(AccountStatus account) => account.State switch
    {
        AccountState.SignedIn => $"Signed in as {account.UserName}",
        AccountState.Ended => "Your sign-in ended",
        AccountState.Unreachable => $"Signed in as {account.UserName}, but it didn't answer",
        _ => null,
    };

    private static string Describe(StoreResult result) => result switch
    {
        { Failed: true } => "Couldn't be read. Showing the last known games.",
        { Scan: null } => "Not on this PC",
        { Scan.Games: var games } when games.Count(game => game.IsInstalled) is var installed =>
            installed switch
            {
                0 => "Nothing installed",
                1 => "1 game installed",
                _ => $"{installed} games installed",
            },
        _ => "",
    };
}
