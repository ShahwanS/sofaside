using Microsoft.Win32;
using Sofaside.Infrastructure.Processes;

namespace Sofaside.App.Tests;

/// <summary>Choices in a place of their own in the registry, gone after the test.</summary>
internal sealed class TemporaryChoices : IDisposable
{
    private readonly string _path = $@"Software\Sofaside tests\{Guid.NewGuid():N}";

    public TemporaryChoices() => Choices = new SetupChoices(@"C:\Games\Sofaside\Sofaside.exe", _path);

    public SetupChoices Choices { get; }

    public void SwitchOffInTaskManager()
    {
        using var key = Registry.CurrentUser.CreateSubKey(
            $@"{_path}\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run");
        key.SetValue("Sofaside", new byte[] { 3, 0, 0, 0 });
    }

    public SetupChoices OfAnotherCopy() => new(@"D:\Sofaside\Sofaside.exe", _path);

    public void Dispose() => Registry.CurrentUser.DeleteSubKeyTree(_path, throwOnMissingSubKey: false);
}
