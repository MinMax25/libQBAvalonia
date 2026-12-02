# libQBAvalonia 共通UI拡張

更新者：ClaudeC
最終更新日時：2026-12-02 16:42

Avalonia 12.2.1のFluentThemeで使う例です。必要なStyleIncludeだけをアプリの `Application.Styles` に追加してください。

```xml
<Application.Styles>
    <FluentTheme />
    <StyleInclude Source="avares://libQBAvalonia/Themes/ClearableComboBox.axaml" />
    <StyleInclude Source="avares://libQBAvalonia/Themes/ClearableTextBox.axaml" />
    <StyleInclude Source="avares://Avalonia.Controls.DataGrid/Themes/Fluent.xaml" />
    <StyleInclude Source="avares://Avalonia.Controls.ColorPicker/Themes/Fluent/Fluent.xaml" />
</Application.Styles>
```

## ComboBoxHelper

Styleを一度読み込むと、`IsClearEnabled=True` の非編集ComboBoxに専用テーマが適用されます。標準のドロップダウン矢印の左にクリアボタンを表示します。通常のComboBoxと明示的に `Theme` を指定したコントロールは、それぞれのテーマを使用します。同じFluentテーマを個別に割り当てる場合のリソースキーは `QbClearableComboBoxTheme` です。初版のクリア付きテンプレートはFluentの非編集ComboBox用です。

```xml
<ComboBox xmlns:qb="using:libQBAvalonia.Controls"
          xmlns:loc="using:libQBAvalonia.Localization"
          ItemsSource="{Binding Pitches}"
          SelectedValue="{Binding SelectedPitch, Mode=TwoWay}"
          SelectedValueBinding="{Binding Key}"
          qb:ComboBoxHelper.IsClearEnabled="True"
          qb:ComboBoxHelper.ClearTarget="SelectedValue"
          qb:ComboBoxHelper.ClearValue="{Binding DefaultPitch}"
          qb:ComboBoxHelper.ClearButtonText="{loc:Loc Key=MyApp.Resources.ClearSelection}" />
```

- `ClearTarget` の既定は `SelectedItem`。既定値の `ClearValue=null` は選択を解除します。空文字、数値、enum、既定項目は、項目または `SelectedValueBinding` が返すキーと同じ型で指定します。該当項目のない値を指定した場合は現在の選択を保持します。
- 未選択またはクリア値と同じ場合はボタンを非表示にします。`CanClear` にboolを与えると、その値で表示を制御できます。たとえば保存済み機器が現在の機器一覧にない場合に使えます。
- `ClearCommand` が設定されていれば `CanExecute(null)` に従い、`Execute(null)` だけを行います。アプリ固有の初期化をCommandへ委ねられます。`ClearButtonText` はツールチップとアクセシビリティ名として使います。
- キーボードではTabでクリアボタンへ移動し、EnterまたはSpaceで実行できます。実行時にボタンがフォーカスを持っていればComboBoxへ戻します。

## クリアボタン付きTextBox

`ClearableTextBox.axaml` を読み込み、対象のTextBoxに `qb-clear-text` クラスを指定します。単一行の編集可能なTextBoxで、文字列が入っている間はフォーカスにかかわらず内側にクリアボタンが表示されます。空白文字もクリアできます。標準の `TextBox.Clear()` がBindingを保持したまま文字列を空にします。ボタンはTabでフォーカスでき、Enter／Spaceで操作できます。

```xml
<TextBox Classes="qb-clear-text"
         Text="{Binding Filter, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged}" />
```

クリアボタンのツールチップとアクセシビリティ名は `DialogTextProvider.ClearButtonTooltip` の値です。既定は英語の `Clear text` です。アプリは起動時に表示言語の文言を返す関数を設定します。表示中のボタンは `LocalizationManager.SetCulture` の通知で読み直すため、関数は呼ばれた時点の表示言語の文言を返してください。

```csharp
DialogTextProvider.ClearButtonTooltip = () => LocalizationManager.Instance.Require<Resources>("ClearText");
```

このクラスは公開の `InnerRightContent` を使います。クリアボタン用に右側を空けておき、同じTextBoxでは標準の `clearButton` クラスと併用しないでください。

## DataGridExtendBehavior

```xml
<DataGrid xmlns:qb="using:libQBAvalonia.Behaviors"
          xmlns:i="using:Avalonia.Xaml.Interactivity"
          ItemsSource="{Binding Rows}">
    <i:Interaction.Behaviors>
        <qb:DataGridExtendBehavior SelectedRows="{Binding SelectedRows}"
                                   SelectedRow="{Binding SelectedRow}"
                                   IsEditing="{Binding IsEditing}"
                                   IsSorted="{Binding IsSorted}"
                                   DeleteCommand="{Binding DeleteRowsCommand}"
                                   SelectionChangedCommand="{Binding SelectionCountChangedCommand}" />
    </i:Interaction.Behaviors>
</DataGrid>
```

`SelectedRows` には変更可能な `IList` を渡します。`SelectedRow` には単一選択時に行、複数または未選択時にnullを通知します。 `SelectionChangedCommand` の引数は選択件数、`DeleteCommand` の引数は編集中でないときの選択項目です。Enterでセルと行を確定します。ヘッダーのソートは昇順、降順、そのビューの元のソートへ戻る順です。型はアプリ固有の拡張向けに継承できます。

ライブラリのNuGet依存には Avalonia.Controls.DataGrid 12.1.2 が含まれます。グリッドを使用するアプリでテーマを選んで読み込みます。

## DataGridStatusBar

`DataGridExtendBehavior` は件数を取得して読み取り専用プロパティの変更を通知します。`DataGridStatusBar` はDataGridを参照し、そこに接続されたBehaviorの件数を表示します。

| プロパティ | 意味 |
| --- | --- |
| `TotalCount` | フィルター適用前の元データ行の数 |
| `VisibleCount` | フィルター適用後の全データ行の数。標準DataGridCollectionViewではページング前の件数 |
| `SelectedCount` | DataGridが保持している選択項目の数 |
| `IsFiltered` | CollectionViewにフィルターが設定されているか。全件が一致してもtrue |

### 通常のDataGrid

```xml
<Grid xmlns:b="using:libQBAvalonia.Behaviors"
      xmlns:qb="using:libQBAvalonia.Controls"
      xmlns:i="using:Avalonia.Xaml.Interactivity"
      xmlns:loc="using:libQBAvalonia.Localization"
      RowDefinitions="*,Auto">
    <DataGrid x:Name="rows" ItemsSource="{Binding Rows}">
        <i:Interaction.Behaviors>
            <b:DataGridExtendBehavior CountsOnly="True" />
        </i:Interaction.Behaviors>
    </DataGrid>
    <qb:DataGridStatusBar Grid.Row="1" Grid="{Binding #rows}"
                          RowsLabel="{loc:Loc Key=MyApp.Resources.Rows}"
                          SelectedLabel="{loc:Loc Key=MyApp.Resources.Selected}" />
</Grid>
```

既存のDataGridExtendBehaviorや派生Behaviorはそのまま利用できます。新規に件数だけを追加する場合は `CountsOnly="True"` を指定し、選択連携、編集、キー操作、ソート解除の補助を無効にします。`RowsLabel` と `SelectedLabel` の省略時はそれぞれ `Rows`、`Selected`。必要なら既存LocにBindingできます。ViewからBehaviorを直接供給する場合は、`Grid` の代わりに `Counts` を設定します。

### フィルター付きDataGrid

`ItemsSource` にDataGridCollectionViewを渡し、有効なフィルターを `Filter` に設定します。解除は `Filter = null`、同じ述語が参照する条件だけを変えた場合は `Refresh()` を呼びます。件数は通常時 `Rows: 128`、絞り込み中 `Rows: 5 / 128` のように表示されます。全件一致でも両方の件数を表示します。元データが空の場合は `Rows: 0` です。

サービス側で絞り込んだ行だけを読み込む場合など、元データと適用状態がビューから分からない場合は、同じBehaviorに `TotalCountOverride="{Binding UnfilteredCount}"` と `IsFilteredOverride="{Binding HasActiveFilter}"` を設定します。それぞれnullで自動取得に戻ります。通常はItemsSourceの変更通知に追従します。変更を通知しない元データを更新した場合は、ItemsSourceの差し替え、ビューのRefresh、または該当する上書きプロパティの変更通知が必要です。

### グループ化されたDataGrid

通常例と同じBehaviorとStatusBarを使い、グループ化したビューを `ItemsSource` に渡します。例として `view.GroupDescriptions.Add(new DataGridPathGroupDescription("Category"))` によってカテゴリ別にグループ化できます。元コレクションとビューのデータ行を読み、グループ見出しとUI上の入力用プレースホルダーは数えません。スクロールと個別／一括の展開・折り畳みで行数とフィルター状態は変わりません。グループ開閉時の行選択・解除の挙動はAvalonia標準に従い、`libQBAvalonia` ではグループ開閉時の選択維持を保証しません。`SelectedCount` はデータ行の選択変更に追従します。

## FlyoutColorPicker

```xml
<qb:FlyoutColorPicker xmlns:qb="using:libQBAvalonia.Controls"
                      AutomationProperties.Name="Part color"
                      Color="{Binding SelectedColor}"
                      IsAlphaEnabled="True"
                      IsAlphaVisible="True"
                      FlyoutOpened="OnColorFlyoutOpened"
                      FlyoutClosed="OnColorFlyoutClosed" />
```

`Color` は Avalonia.Media.Color のTwoWay既定StyledPropertyです。`IsAlphaEnabled` と `IsAlphaVisible` は既定でtrueです。編集操作は色を即時反映します。`FlyoutOpened` と `FlyoutClosed` は実際の開閉を通知し、コードビハインドやイベントを扱うBehaviorで利用できます。DataContext切替とVisualTree離脱でもFlyoutを閉じるため、履歴等の処理はOpened時点の対象を記録しClosedで終了します。アクセシビリティ名の既定は英語の `Color` です。上の例のように `AutomationProperties.Name` を指定すると置き換わります。表示言語に追従させる場合は `{loc:Loc ...}` でBindingします。ライブラリのNuGet依存には Avalonia.Controls.ColorPicker 12.2.1 が含まれます。

## ライセンス

この追加実装はlibQBAvaloniaと同じ [MITライセンス](../LICENSE.txt) です。ComboBoxテーマはAvaloniaの公開テンプレート契約とFluentのリソースを使用します。Avaloniaパッケージのライセンスは [Avalonia LICENSE](https://github.com/AvaloniaUI/Avalonia/blob/main/licence.md) を参照してください。
