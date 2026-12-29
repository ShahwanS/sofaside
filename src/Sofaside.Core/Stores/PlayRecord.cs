namespace Sofaside.Core.Stores;

/// <summary>How much a store says a game was played.</summary>
public sealed record PlayRecord(TimeSpan Played, DateTimeOffset? LastPlayed);
