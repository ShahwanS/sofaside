namespace Sofaside.Core.Games;

/// <summary>What one critic, or a site that averages critics, gave a game.</summary>
/// <param name="Critic">Who gave it.</param>
/// <param name="Score">As they write it, such as 8.5/10.</param>
/// <param name="IsAverage">True for a site that averages many critics.</param>
public sealed record Review(string Critic, string Score, bool IsAverage);
