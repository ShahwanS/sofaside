using Sofaside.App.Startup;

namespace Sofaside.App.Tests;

public sealed class SignTests
{
    private readonly string _name = $"Sofaside.Tests.{Guid.NewGuid()}";

    [Fact]
    public async Task Waits_until_the_sign_is_gone()
    {
        var sign = Sign.PutUp(_name);
        var waiting = Task.Run(() => Sign.WaitUntilGone(_name, TimeSpan.FromSeconds(20)));
        await Task.Delay(TimeSpan.FromMilliseconds(200));
        Assert.False(waiting.IsCompleted);

        sign.Dispose();

        Assert.True(await waiting);
    }

    [Fact]
    public void Gives_up_when_it_stays()
    {
        using var sign = Sign.PutUp(_name);

        Assert.False(Sign.WaitUntilGone(_name, TimeSpan.FromMilliseconds(50)));
    }
}
