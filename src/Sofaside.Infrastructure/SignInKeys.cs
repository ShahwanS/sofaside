using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;

namespace Sofaside.Infrastructure;

/// <summary>
/// Keeps the user's sessions at stores. Windows encrypts them for this user on this PC: a copy of the file is useless
/// anywhere else. They are not in the database, so they never end up in a backup.
/// </summary>
public sealed class SignInKeys(string folder, LogFile log)
{
    /// <summary>Ties the files to this purpose. Not a secret. Any other text would sign everyone out.</summary>
    private static readonly byte[] Purpose = Encoding.UTF8.GetBytes("Alcove store session");

    /// <summary>Null when the user never signed in, or when the file belongs to another user or PC.</summary>
    public StoreSession? Load(StoreId store)
    {
        try
        {
            var path = PathFor(store);
            return File.Exists(path)
                ? Json.Read<StoreSession>(Encoding.UTF8.GetString(
                    ProtectedData.Unprotect(File.ReadAllBytes(path), Purpose, DataProtectionScope.CurrentUser)))
                : null;
        }
        catch (Exception problem) when (problem is CryptographicException or IOException or JsonException
            or UnauthorizedAccessException)
        {
            log.Write($"Couldn't read the sign-in for {store}", problem);
            return null;
        }
    }

    public void Save(StoreId store, StoreSession session)
    {
        Directory.CreateDirectory(folder);
        var content = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(session, Json.Options));
        var unfinished = PathFor(store) + ".new";
        File.WriteAllBytes(unfinished, ProtectedData.Protect(content, Purpose, DataProtectionScope.CurrentUser));
        File.Move(unfinished, PathFor(store), overwrite: true);
    }

    public void Delete(StoreId store)
    {
        if (Directory.Exists(folder))
        {
            File.Delete(PathFor(store));
        }
    }

    private string PathFor(StoreId store) => Path.Combine(folder, store.Value + ".key");
}
