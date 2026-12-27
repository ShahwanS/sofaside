using System.Text.Json;
using Shelf.Core;

namespace Shelf.Infrastructure.Database;

public sealed class SettingsStorage(ShelfDatabase database) : ISettingsStorage
{
    public Settings Load()
    {
        using var connection = database.Open();
        return connection.Value("SELECT content FROM settings") is string json
            ? Json.Read<Settings>(json)
            : new Settings();
    }

    public void Save(Settings settings)
    {
        using var connection = database.Open();
        connection.Run(
            "INSERT INTO settings (id, content) VALUES (1, $content) ON CONFLICT (id) DO UPDATE SET content = $content",
            ("$content", JsonSerializer.Serialize(settings, Json.Options)));
    }
}
