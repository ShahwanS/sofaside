namespace Sofaside.Core.Games;

/// <summary>What to open to start something: a program on disk, or a link another launcher understands.</summary>
public sealed record LaunchTarget(string Path, string? Arguments = null, string? WorkingFolder = null)
{
    /// <summary>A link with a store's game id in it, made safe for use in an address.</summary>
    public static LaunchTarget Link(string start, string storeGameId, string end = "") =>
        new(start + Uri.EscapeDataString(storeGameId) + end);

    /// <summary>The same target with the user's options after its own.</summary>
    public LaunchTarget With(string? options) =>
        string.IsNullOrWhiteSpace(options) ? this : this with { Arguments = $"{Arguments} {options}".Trim() };

    public bool IsLink => Path.Contains("://", StringComparison.Ordinal);
}
