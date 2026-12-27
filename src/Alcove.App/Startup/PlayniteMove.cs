using System.IO;
using System.Text.Json;
using Alcove.Stores.PlayniteImport;

namespace Alcove.App.Startup;

/// <summary>Moves the user's games, hours, order and covers over from Playnite, once.</summary>
internal static class PlayniteMove
{
    public static void RunOnce(AppServices services)
    {
        var reader = new PlayniteReader(services.Folders.Data);
        if (services.Settings.PlayniteImported || !reader.Exists)
        {
            return;
        }

        try
        {
            var moved = reader.Read();
            foreach (var scan in moved.Scans)
            {
                services.Library.Apply(services.PictureFiles.KeepCopies(scan));
            }

            services.Library.SetStoreOrder(moved.StoreOrder);
            foreach (var (store, order) in moved.GameOrder)
            {
                services.Library.SetGameOrder(store, order);
            }

            services.ChangeSettings(settings => settings with { PlayniteImported = true });
        }
        catch (Exception problem) when (problem is IOException or JsonException or KeyNotFoundException
            or FormatException or UnauthorizedAccessException)
        {
            // Not marked as done, so the next start tries again. Matching by store id prevents duplicates.
            services.Log.Write("Couldn't move everything over from Playnite", problem);
        }
    }
}
