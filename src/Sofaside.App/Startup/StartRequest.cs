namespace Sofaside.App.Startup;

/// <summary>What Sofaside was started for. The taskbar's menu starts it with these options.</summary>
/// <param name="Game">A game to play at once.</param>
/// <param name="CouchMode">Whether to fill the screen for use with a controller.</param>
internal sealed record StartRequest(Guid? Game, bool CouchMode)
{
    private const string PlayOption = "--play";
    public const string CouchOption = "--couch";

    public static string OptionToPlay(Guid game) => $"{PlayOption} {game}";

    public static StartRequest From(IReadOnlyList<string> arguments)
    {
        var wanted = arguments.SkipWhile(argument => argument != PlayOption).ElementAtOrDefault(1);
        return new StartRequest(
            Guid.TryParse(wanted, out var game) ? game : null,
            arguments.Contains(CouchOption));
    }
}
