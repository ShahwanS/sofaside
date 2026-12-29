namespace Sofaside.Core;

public interface ISettingsStorage
{
    Settings Load();
    void Save(Settings settings);
}
