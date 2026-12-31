namespace Sofaside.App.Playing;

internal enum PlayState
{
    NotInstalled,
    Installing,
    Ready,

    /// <summary>Play was pressed, and the game isn't running yet.</summary>
    Starting,

    /// <summary>The store is changing the game's files. The game may be waiting to start after that.</summary>
    Updating,

    /// <summary>The game's own program runs.</summary>
    Playing,
}
