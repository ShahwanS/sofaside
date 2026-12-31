namespace Sofaside.App;

/// <summary>Something to ask before doing it.</summary>
/// <param name="Title">The question itself.</param>
/// <param name="Text">What happens if the answer is yes.</param>
/// <param name="Yes">The words on the button that does it.</param>
/// <param name="No">The words on the button that leaves everything as it is.</param>
/// <param name="Act">What to do after a yes.</param>
internal sealed record Question(string Title, string Text, string Yes, string No, Action Act);
