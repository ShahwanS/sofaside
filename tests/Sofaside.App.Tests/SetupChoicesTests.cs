namespace Sofaside.App.Tests;

public sealed class SetupChoicesTests : IDisposable
{
    private readonly TemporaryChoices _windows = new();

    public void Dispose() => _windows.Dispose();

    [Fact]
    public void Nothing_happens_by_itself_until_the_user_wants_it() =>
        Assert.True(_windows.Choices is { StartsWithWindows: false, UpdatesAutomatically: false });

    [Fact]
    public void Starting_with_windows_can_be_switched_on_and_off()
    {
        _windows.Choices.StartsWithWindows = true;
        Assert.True(_windows.Choices.StartsWithWindows);
        Assert.False(_windows.OfAnotherCopy().StartsWithWindows);

        _windows.Choices.StartsWithWindows = false;
        Assert.False(_windows.Choices.StartsWithWindows);
    }

    [Fact]
    public void Notices_when_task_manager_switched_it_off_and_can_switch_it_on_again()
    {
        _windows.Choices.StartsWithWindows = true;
        _windows.SwitchOffInTaskManager();
        Assert.False(_windows.Choices.StartsWithWindows);

        _windows.Choices.StartsWithWindows = true;
        Assert.True(_windows.Choices.StartsWithWindows);
    }
}
