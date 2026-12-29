using System.Globalization;

namespace Sofaside.Infrastructure;

/// <summary>A small text log on this PC. Nothing is ever sent anywhere.</summary>
public sealed class LogFile(string path)
{
    private const int LargestSize = 500_000;
    private readonly Lock _gate = new();

    public void Write(string message, Exception? problem = null)
    {
        var time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        try
        {
            lock (_gate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                if (new FileInfo(path) is { Exists: true, Length: > LargestSize })
                {
                    File.Move(path, path + ".old", overwrite: true);
                }

                var details = problem is null ? "" : Environment.NewLine + problem;
                File.AppendAllText(path, $"{time} {message}{details}{Environment.NewLine}");
            }
        }
        catch (IOException)
        {
            // Logging must never be the reason something else fails.
        }
    }
}
