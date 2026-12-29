using Sofaside.Core.Games;

namespace Sofaside.Core.Stores;

/// <summary>One file of a game's installer, ready to be downloaded.</summary>
/// <param name="Name">What to call it. Files of one installer have to keep their names to find each other.</param>
/// <param name="Address">Works for a few hours, without a sign-in.</param>
/// <param name="Size">In bytes, and not always exact.</param>
/// <param name="Md5">Tells whether it arrived undamaged, or null when the store doesn't say.</param>
public sealed record InstallerFile(string Name, Uri Address, long Size, string? Md5);

/// <summary>A store that hands out installers which work without its own launcher.</summary>
public interface IOffersInstallers
{
    StoreId Store { get; }

    /// <summary>A program to run and the files it needs. Empty when there is none for Windows.</summary>
    Task<IReadOnlyList<InstallerFile>> FindInstallerAsync(
        string storeGameId, StoreSession session, CancellationToken cancellation);

    /// <summary>The options that make the installer work by itself and put the game in this folder.</summary>
    string OptionsFor(string folder);
}
