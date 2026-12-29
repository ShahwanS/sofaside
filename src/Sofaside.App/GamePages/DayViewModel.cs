namespace Sofaside.App.GamePages;

/// <summary>One bar in the chart of the last two weeks.</summary>
internal sealed record DayViewModel(double Height, bool IsPlayed, string Description);
