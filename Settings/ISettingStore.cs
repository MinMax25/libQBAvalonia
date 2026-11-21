namespace libQBAvalonia.Settings;

public interface ISettingStore<T>
    where T : class, new()
{
    // 設定を読み込む。ファイルなし・内容不正は結果の分類で返し、
    // 読み取り不能やバックアップ失敗はSettingStoreExceptionの派生例外を投げる
    SettingLoadResult<T> Load();

    // 設定を保存する。失敗時はSettingSaveExceptionを投げ、既存の設定ファイルは保存前の内容のまま残る
    void Save(T settings);
}
