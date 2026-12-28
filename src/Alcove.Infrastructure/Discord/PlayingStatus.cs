using Alcove.Core;
using Alcove.Core.Games;

namespace Alcove.Infrastructure.Discord;

/// <summary>Keeps Discord up to date about the game being played, if the user wants that.</summary>
public sealed class PlayingStatus(ISettingsStorage settings, DiscordStatus discord)
{
    private Guid? _shown;
    private DateTimeOffset _since;

    public void Update(IReadOnlySet<Guid> playing, IReadOnlyDictionary<Guid, Game> games, DateTimeOffset now)
    {
        var id = playing.Contains(_shown ?? Guid.Empty) ? _shown : playing.Cast<Guid?>().FirstOrDefault();
        if (id != _shown)
        {
            (_shown, _since) = (id, now);
        }

        if (id is { } wanted && games.TryGetValue(wanted, out var game) && settings.Load().ShowInDiscord)
        {
            // The helper has nothing else to do meanwhile, and Discord gets three seconds at most.
            discord.ShowAsync(game, _since).GetAwaiter().GetResult();
        }
        else
        {
            discord.Clear();
        }
    }
}
