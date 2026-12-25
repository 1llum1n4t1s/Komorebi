# UI 実装の規約

### View の再利用と入力

- `ContentControl + DataTemplate` の切替と Repository の VM 保持を維持する（[設計](../design/ui-and-data-flow.md)）。View の `DataContext` 変更時は旧 VM のイベント購読を解除し、新 VM に付け直す。VM に属する状態を code-behind に保持しない。
- Fetch/Pull/Push は `ModifierButton` の `Click` 経由で処理する。ポインターの `Tapped` だけに依存せず、Enter・Space・UIA でも同じ操作へ一度だけ到達させる。修飾キーは `ClickModifiers` から取得する。

### 入力欄の前後空白

[TextBoxTrim](../../src/Views/TextBoxTrim.cs) が、利用者の編集した単一行の欄を確定時（フォーカス移動・Enter・ウィンドウを閉じる操作）に trim する。入力中の書き換えと、編集していない既存値の変更はしない（前後に空白を持つ実在の名前が別物になるため）。欄やダイアログを足すときは次に合わせる。

- 空白に意味がある欄と、入力に追従する検索・絞り込み欄は `v:TextBoxTrim.IsEnabled="False"` にし、絞り込みは比較に使う語だけを trim する。パスワード・複数行の欄は既定で対象外なので、trim したい場合だけ `True` にする。
- 自由入力欄を持つ `Popup` は `TrimInputs()` を override する。検証と実行が同じ値を見るようにするため。
- 選択ダイアログやドロップで得たパスは `KeepPath`（Popup 以外は `Models.PickedPaths`）で覚え、手入力の値だけを `TrimPath` で整える。

### Localization

`src/Resources/Locales/en_US.axaml` を基準に全言語のキーを揃え、`build/scripts/localization-check.js` で検証する。キーは `Text.Category.Name` 形式。言語追加時は `Models/Locales.cs` の `Locale.Supported` と `App.axaml` の `ResourceInclude` を更新する。`App.SetLocale()` で辞書を切り替え、初回は `Preferences.DetectedLocale` を初期値として `InitSetup` で利用者が確認・変更する。
### Theme System

色追加時は [Themes.axaml](../../src/Resources/Themes.axaml) に `Color.*` と `Brush.*` を定義し、AXAML から `{DynamicResource Brush.MyName}` で参照する。色を直書きせず、`Models/ThemeOverrides.cs` による利用者の上書きを維持する。
### Alert Dialog for Modal-Context Errors

既に開いているモーダル内のエラーは親画面のバナーに隠れるため `App.RaiseException` でなく `await new Alert().ShowAsync(this, message, isError: true)` を使う。実装・タイトルのローカライズ・長文表示は [Alert.axaml](../../src/Views/Alert.axaml) と code-behind を参照する。
### 独立ダイアログの枠

確認・通知・短い入力の独立ダイアログは、`ChromelessWindow` の直下に [DialogChrome](../../src/Views/DialogChrome.axaml) を置き、ボタンは `DialogChrome.Actions` に入れる。タイトルバーと OS 別の枠を共通化し、アクリルが描画されない環境（リモートデスクトップ・透過効果オフ）で不透明にする処理を各ダイアログに重複させないため。
### Window State Persistence Pattern

`FileHistories`・`Blame` は `ViewModels.LayoutInfo` に幅・高さ・位置・状態を保存する。constructor では寸法だけ復元し、`App.ShowWindow` の中央配置を初回・画面切断時の fallback にする。`OnOpened` で `TryRestoreWindowPosition` が接続中画面内と判定した位置と最大化状態を復元してから `PositionChanged` を購読する。サイズ・位置は Normal 時のみ、状態は Minimized 以外を保存する。中央表示から復元位置への一瞬の移動は許容する。

`Launcher` は例外で constructor で寸法と有効な位置を復元（無効なら CenterScreen）し、位置変更を購読する。`OnOpened` は最大化・フルスクリーン状態だけを復元する。

### Adding a New Popup Dialog
1. Create `src/ViewModels/MyDialog.cs` inheriting `Popup`, override `Sure()` for confirm logic
2. Create `src/Views/MyDialog.axaml` + `.axaml.cs` with `x:DataType="vm:MyDialog"`
3. View is auto-resolved by naming convention (`ViewModels.MyDialog` → `Views.MyDialog`) via `PopupDataTemplates.cs`
4. Show via `_launcher.ActivePage.Popup = new ViewModels.MyDialog();`
