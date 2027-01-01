using System.Globalization;

namespace Sofaside.Stores.Reading;

/// <summary>
/// When a game on this PC last changed. Stands in for a version where a store doesn't say which one is the newest, so
/// that it can be compared with the day of an update.
/// </summary>
public static class LastChange
{
    public static DateTimeOffset Parse(string change) => DateTimeOffset.Parse(change, CultureInfo.InvariantCulture);

    public static string? OfFile(string path) =>
        new FileInfo(path) is { Exists: true } file ? Write(file.LastWriteTimeUtc) : null;

    /// <summary>
    /// The newest of everything directly in the folder. Files can keep the day they were made, but an update also
    /// leaves its own day on the folder or on a new file.
    /// </summary>
    public static string? OfFolder(string? path) =>
        new DirectoryInfo(path ?? "") is { Exists: true } folder
            ? Write(folder.EnumerateFileSystemInfos().Append(folder)
                .Max(item => item.CreationTimeUtc > item.LastWriteTimeUtc
                    ? item.CreationTimeUtc
                    : item.LastWriteTimeUtc))
            : null;

    private static string Write(DateTime time) => time.ToString("O", CultureInfo.InvariantCulture);
}
