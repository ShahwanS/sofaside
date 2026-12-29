namespace Sofaside.App.Startup;

/// <summary>Something other copies of Sofaside can see for as long as it's held, even after a crash.</summary>
internal static class Sign
{
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(100);

    public static IDisposable PutUp(string name) => new Mutex(false, name);

    public static bool IsUp(string name)
    {
        var isUp = Mutex.TryOpenExisting(name, out var sign);
        sign?.Dispose();
        return isUp;
    }

    /// <returns>False when it was still up after all that time.</returns>
    public static bool WaitUntilGone(string name, TimeSpan patience) =>
        SpinWait.SpinUntil(
            () =>
            {
                var isGone = !IsUp(name);
                if (!isGone)
                {
                    Thread.Sleep(Pause);
                }

                return isGone;
            },
            patience);
}
