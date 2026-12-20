# 上流同期記録（2026-12-11）

対象は `sourcegit-scm/sourcegit` の `2735a8ad`（前回 v2026.24）から `430299ee`（master / v2026.25）まで。merge を除く33コミットを照合した。すべてローカル未コミットで、Komorebi 側のコミット・`upstream/<date>` タグは未作成。

取り込みコミット: `e1d846c9`（初出 v1.1.10）。上の「ローカル未コミット」は作業時点の記録。

## 判定

| 区分 | 件数 |
| --- | ---: |
| 移植（applied、部分適用を含む） | 16 |
| 既存実装で同等（superseded） | 1 |
| Komorebi に該当機能・構造がない（not applicable） | 4 |
| 不採用（declined） | 12 |
| 保留（deferred） | 0 |

`applied` は Komorebi の構造に合わせた手動移植で、SHA 単位の cherry-pick ではない。

## SHA 別の採否

| 上流 SHA | サマリ | ステータス・内容 |
| --- | --- | --- |
| 83b71288 | rebase 中の Amend | superseded — Komorebi の `QueryBranches` は `(no branch, rebasing …)` 行を捨てないため `CurrentBranch` が null にならない（前回保留の 71a0b04f は引き続き保留） |
| 07b0e121 | es 翻訳更新 | not applicable — 既存キーの値変更はなく、追加キーは Komorebi が自前の訳を持つか該当機能がない |
| 63b432cb | 翻訳状況ドキュメント更新 | declined — 生成物。Komorebi は自前の `docs/TRANSLATION.md` を CI で生成する |
| b6850426 | Welcome のリポジトリ状態確認をスキップする設定 | applied — `Preferences.CheckRepositoryStatusOnWelcome`（既定 true）、設定画面のチェックボックス、Welcome ツールバーの目玉トグル、右クリックの「状態を更新」。無効化中は進行中の確認を取り消し、`UpdateStatusAsync` は try/finally で実行中フラグを戻す |
| b753f081 | 翻訳状況ドキュメント更新 | declined — 生成物 |
| 9bdbc660 | 更新結果の UI 反映を `Post` に変更 | applied — `Launcher.DispatchNotification` と `Repository` の各 Refresh*（結果を使う `currentSnapshot` の Invoke は据え置き）。`WorkingCopy`・`CommandLog` は上流も未変更のため据え置き |
| 59d6604c | Welcome のローカル変更数を汚れマークに | applied — `-uall` を `-unormal` にし、`RepositoryStatus.LocalChanges`（int）を `HasLocalChanges`（bool）へ。バッジを灰色の丸に差し替え、`QueryRepositoryStatusTests` を更新 |
| ab0fb455 | 状態確認文言の複数形 | applied — 新キーの文言に反映 |
| 814cd731 | ru 翻訳更新 | applied（部分）— Komorebi にある新キー（状態確認の2キー）の訳を採用 |
| 93d34c73 | 翻訳状況ドキュメント更新 | declined — 生成物 |
| 0bf494f9 | ローカルブランチのピン留め | applied — `RepositoryUIStates.PinnedBranches`・`IsPinnedBranchesExpandedInSideBar`、サイドバー最上段の「PINNED BRANCHES」、ブランチ右クリックのピン留め/解除、リネーム時の追従。Komorebi の UI 状態は終了時にだけ保存するため `Save()` 呼び出しは持たず、ブランチ一覧が空の間は古いピンを消さない |
| 948980a9 | 翻訳状況ドキュメント更新 | declined — 生成物 |
| 6c085cfc | コミットグラフのメニューにピン留め/解除 | applied — `Histories` の現在ブランチ・他ブランチ両メニュー |
| 794e604b | リポジトリ移管（sourcegit-org） | declined — 上流の URL・サブモジュール・About 等の参照変更。Komorebi は独自のリポジトリ・配信先を使う |
| fe4b1b85 | サイドバー切替の位置固定 | not applicable — Komorebi にサイドバー切替ボタンがない |
| bfb8ba44 | `CommitRefsPresenter` などの範囲外アクセス防止 | applied — `CommitGraph.Pens`（共有リスト）を廃止し、配列の差し替え方式の `SetPens` と範囲外を吸収する `GetPen` に変更。`PenCount` を追加。描画側（`CommitGraph`・`CommitRefsPresenter`）は `GetPen` を使う。既存テストは `PenCount` に更新し、ペン未設定時の `GetPen` を確認するアサーションを追加 |
| 8e20b646 | Ctrl+G の行ジャンプ | applied — `GotoLineBar`・`LineFlashRenderer` を新規追加し、`TextDiffView`/`DiffView`（ツールバーの「Ln」ボタン）、`Blame`、`MergeConflictEditor`、`RevisionFileContentViewer` に配置。入力欄に `AutomationProperties.Name` を付与。名前空間・コメント・`PlaceholderText` は Komorebi の流儀に合わせた |
| a6c3c5fd | 翻訳状況ドキュメント更新 | declined — 生成物 |
| 2728e2a1 | zh_TW 翻訳更新 | applied（部分）— 新キーの訳を採用。その他は Komorebi にないキー |
| c2d7ca3d | 翻訳状況ドキュメント更新 | declined — 生成物 |
| 33c62767 | コミットメッセージのツールバーに課題リンク | applied — `OnOpenIssueLinks`。メッセージ中の課題トラッカー一致を重複除去してメニュー化し、各項目に「ブラウザーで開く」「リンクをコピー」を出す。`App.Text`・`App.CreateMenuIcon`・`App.CopyTextAsync` を使用 |
| 989f020d | 翻訳状況ドキュメント更新 | declined — 生成物 |
| 1c26a216 | `translate_helper.py` 更新 | not applicable — Komorebi に該当スクリプトがない |
| 93b5ac25 | ステージ失敗時に選択が次へ進む問題 | applied — 成功時だけ次のファイルを選択（`StageChangesAsync`・`UnstageChangesAsync`） |
| b3d10a37 | MERGE_HEAD が注釈付きタグを指すと起動時にクラッシュ | applied — `QuerySingleCommit` に `^{commit}` を付与し、数値解析失敗は null を返す |
| 16c43a95 | `break` で止まった rebase のコミットとクラッシュ | applied（部分）— `rebase-merge` の `orig-head` 参照をやめて `HEAD` を使う。`StoppedAt` の null 防御は Komorebi に既存 |
| 2a18827a | bash スクリプトの整理 | declined — 見た目の整理のみ。Komorebi のスクリプトはパス・名前が異なり、動作変更もない |
| 12cc5ea1 | set オプションの修正と curl の強化 | applied（部分）— `set -euo pipefail` は適用済み。`package.linux.sh` の appimagetool 取得に `curl --fail` を追加 |
| ec5fceb6 | コミット検索パネルの戻るボタン | not applicable — Komorebi の検索は `Repository.axaml` 内のインラインで、専用パネルがない |
| ff181699 | 翻訳状況ドキュメント更新 | declined — 生成物 |
| 1d37dab7 | ja 翻訳更新 | applied（部分）— 新キー（ピン留め・Ln 移動・課題リンク等）の訳を採用 |
| 556c4cac | 翻訳状況ドキュメント更新 | declined — 生成物 |
| 430299ee | version: Release 2026.25 | declined — Komorebi は独自の版管理（`Directory.Build.props`） |

## 追加したローカライズ

次の10キーを全18言語へ追加した（en_US 基準）。zh_CN・zh_TW・ja_JP は上流の訳、ru_RU は上流の状況確認2キーを採用し、それ以外は新規に訳した。

- `Text.Preferences.General.CheckRepositoryStatusOnWelcome`、`Text.Welcome.RefreshStatus`、`Text.Welcome.ToggleStatusCheck`（Komorebi 固有。設定と同じ文言）
- `Text.BranchCM.Pin`、`Text.BranchCM.Unpin`、`Text.Repository.PinnedBranches`
- `Text.WorkingCopy.IssueLinks`、`Text.WorkingCopy.NoIssueLinksFound`
- `Text.GotoLine`、`Text.GotoLine.Range`

上流の翻訳コミット（es・ru・zh_TW・ja）は、既存キーの値を変えるものがなかった（追加のみ）。

## 検証

| コマンド | 結果 |
| --- | --- |
| `dotnet build -c Release -p:RestoreLockedMode=true` | 失敗（NU1004）。`Microsoft.DotNet.ILCompiler` の暗黙バージョンが `[11.0.0, )` から `[11.0.1, )` に変わり、AOT 用 Release ロックファイルと食い違う。csproj・ロックは今回未変更で、導入済み SDK 由来。今回は更新していない |
| `dotnet build -c Release -p:DisableAOT=true -p:RestoreLockedMode=true` | 成功（警告 0・エラー 0） |
| `dotnet test --project tests/Komorebi.Tests/Komorebi.Tests.csproj -c Release --no-build` | 成功（1033 件中 成功 1030・失敗 0・スキップ 3。スキップは Unix 専用とシンボリックリンク権限） |
| `dotnet format --verify-no-changes src/Komorebi.csproj` | 成功 |
| `bun build/scripts/localization-check.js` | 成功（全18言語） |
| `dotnet run --project tests/UIWorkflow.E2E/UIWorkflow.E2E.csproj -- 'C:\Program Files\Git\cmd\git.exe'` | 成功（全シナリオ PASS） |

## 追加・更新したテスト

- `QueryRepositoryStatusTests`: `HasLocalChanges`（bool）に合わせて更新。
- `CommitGraphTests`・`CommitGraph.adversarial_v2_test`: `Pens` 廃止に合わせて `PenCount` へ更新し、ペン未設定時でも `GetPen` が例外にならないことを確認。

## 未確認

- 実デスクトップでの GUI 確認（Ctrl+G バー、ピン留めサイドバー、課題リンクメニュー、Welcome の状態トグル）は未実施。
- AOT の Release ロックの食い違いは、基点の worktree では再現確認していない（今回の変更ファイルにロック・csproj を含まないため）。
- 新規に訳した14言語（特に sa・ta_IN・la・fil_PH）は機械的な訳で、母語話者の確認を経ていない。
