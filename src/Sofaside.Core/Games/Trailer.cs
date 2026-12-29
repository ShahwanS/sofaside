namespace Sofaside.Core.Games;

/// <summary>A video on a game's store page.</summary>
/// <param name="Name">What the store calls it.</param>
/// <param name="Picture">Address of a still from it.</param>
/// <param name="Stream">Address of the video itself, as an HLS stream.</param>
public sealed record Trailer(string Name, string Picture, string Stream);
