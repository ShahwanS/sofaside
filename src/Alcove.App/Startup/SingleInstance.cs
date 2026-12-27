namespace Alcove.App.Startup;

/// <summary>Keeps one Alcove open per data folder. Starting it again brings the open one to the front.</summary>
internal sealed class SingleInstance : IDisposable
{
    private readonly EventWaitHandle _showSignal;
    private RegisteredWaitHandle? _waiting;

    public SingleInstance(string name) =>
        _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, name, out IsFirst);

    public readonly bool IsFirst;

    public void AskOtherToShow() => _showSignal.Set();

    public void WhenAskedToShow(Action show) => _waiting = ThreadPool.RegisterWaitForSingleObject(
        _showSignal,
        (_, _) => show(),
        null,
        Timeout.Infinite,
        executeOnlyOnce: false);

    public void Dispose()
    {
        _waiting?.Unregister(null);
        _showSignal.Dispose();
    }
}
