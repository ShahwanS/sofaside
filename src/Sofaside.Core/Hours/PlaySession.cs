namespace Sofaside.Core.Hours;

/// <summary>One sitting with one game, as counted by the hours helper.</summary>
public sealed record PlaySession(
    Guid Id,
    Guid GameId,
    DateTimeOffset StartedAt,
    DateTimeOffset EndedAt,
    TimeSpan Played);
