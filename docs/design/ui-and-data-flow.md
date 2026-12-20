# UI の構成とデータフロー

## UI の構成

`ViewModels` は CommunityToolkit.Mvvm の `ObservableObject`、入力検証を持つ Popup は `ObservableValidator` を基底とする。View は型を指定した compiled binding を使い、Models と Converters を介して状態を表示する。

Launcher は `LauncherPage` のタブと `ActivePage` を管理する。Repository は `Open()` 時に Histories・WorkingCopy・StashesPage の VM を作り、`SelectedViewIndex` に応じて `SelectedView` を切り替える。Preferences は全体設定、InitSetup は初回の言語とデフォルトクローン先を担当する。

タイトルバーはタブとページ切替に限定する。WelcomeToolbar は Clone/Open/Terminal・ワークスペース・全体操作を表示する。Repository 左側のブランチバーにブランチ選択と Fetch/Pull/Push、右側のコンテンツツールバーにビュー切替・検索・ビュー固有操作・設定・ワークスペース・全体操作を置く。全体のキーボードショートカットは `Launcher.axaml.cs` が扱う。Fetch/Pull/Push の `ModifierButton` はクリック、Enter・Space、UIA を共通の Click に接続し、Ctrl 操作も保持する。

## データフローと寿命

1. View の操作を ViewModel が受け取り、Git コマンドを構築して実行する。Popup は入力検証と進捗ログを担当し、中断可能な処理では操作スコープのトークンをコマンドに渡す。
2. Git の出力を Models に変換し、Repository が履歴・ブランチ・作業コピー等を更新する。ファイル監視も更新を起動する。非同期更新ではキャンセルを確認し、UI スレッドに結果を反映することで古い取得結果や Close 後の反映を防ぐ。
3. Repository は Histories・WorkingCopy・StashesPage の VM を保持する。Launcher と Repository の `ContentControl + DataTemplate` が選択中の VM を表示する。詳細・比較の独立ウィンドウは対応する VM を表示する。
4. 全体設定は `Preferences` が DataDir の `preference.json` に保存する。API キーの保存契約は [credential-storage.md](credential-storage.md) に記載する。Git 固有の設定は Git config とコマンド層を通じて扱い、UI 状態とは分離する。リポジトリ単位の設定は Git 共通ディレクトリの `komorebi.settings` に置き、worktree とメインリポジトリの各タブが同じ `RepositorySettings` インスタンスを共有する。`Get` と `Evict` は参照を数える対で、最後のタブが閉じるまでキャッシュを残す。先に外すと別インスタンスが並び、古い内容で他方の変更を上書きするためである。
5. AI 生成では変更一覧と現在ブランチ等をプロンプトへ組み込み、`ChatTools` 経由で差分を取得して設定先サービスへ送る。`Agent` はプロバイダー別 Strategy に委譲し、結果をコミットメッセージ欄へ返す。

## 差分読込と画像の寿命

`DiffContext` は読み込みごとに要求番号を付け、UI スレッドで最新の要求だけを反映する。`ImageSource` は存在しない作業ツリーファイルを画像なし・サイズ 0 として返すため、削除画像も旧側を表示できる。読込失敗時は最新要求の表示をクリアし、ログと通知へエラーを渡す。反映されない古い結果や途中で失敗した結果の Bitmap は破棄し、別ファイルの古い差分表示や資源の残留を防ぐ。
