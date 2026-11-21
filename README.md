# libQBAvalonia

QBシリーズ向けのC# / Avalonia共通ライブラリです。対象フレームワークは .NET 10 です。QBTemplateとは独立したリポジトリで管理します。

```sh
dotnet restore libQBAvalonia.sln
dotnet build libQBAvalonia.sln -c Debug
dotnet build libQBAvalonia.sln -c Release
dotnet pack libQBAvalonia.csproj -c Release -o ./artifacts
```

現時点のパッケージIDとアセンブリ名はプロジェクト名から既定で `libQBAvalonia`、バージョンは `1.0.0` です。上記のpackはローカル生成のみで、パッケージ公開や認証設定は行いません。配布方法が確定するまでQBTemplateはProjectReferenceを使います。Overlay / Modal Progressの使用方法は [ProgressServices/README.md](ProgressServices/README.md) を参照してください。

ビルド出力、ローカル設定、認証情報や生成パッケージはコミットしないでください。
