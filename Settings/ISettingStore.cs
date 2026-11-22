namespace libQBAvalonia.Settings;

public interface ISettingStore<T>
    where T : class, new()
{
    SettingLoadResult<T> Load();

    void Save(T settings);
}
