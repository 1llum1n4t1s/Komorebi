# DIVERGE.md — Komorebi と Upstream SourceGit との意図的乖離

このドキュメントは、Komorebi が Upstream `sourcegit-scm/sourcegit` と意図的に乖離している箇所を一覧化する。
cherry-pick による上流追従戦略（上流の定期 cherry-pick を維持し、Komorebi 固有設計は保持する。[AGENTS.md](AGENTS.md) の「常に守る規約」参照）を維持する上で、
3-way merge 衝突発生時にどちらを優先するかの判断材料として使う。

毎回のレビューや cherry-pick バッチで参照すること。新しい意図的乖離が発生したらこのファイルを更新する。

---

## 1. 通知・例外ハンドリング

| 領域 | Upstream | Komorebi | 理由 |
|---|---|---|---|
| 例外通知 API | `Models.Notification.Send` | `App.RaiseException` | 単一エントリポイント化＋ AOT 最適化。コンテキスト引数を Repository パスに統一 |
| ロガー | NLog ベース | **SuperLightLogger** | NLog 互換 API + AOT セーフ + パッケージ軽量化 |

## 2. ウィンドウ・UI 構造

| 領域 | Upstream | Komorebi | 理由 |
|---|---|---|---|
| Toolbar | `RepositoryToolbar` 個別 | **WelcomeToolbar 統合**（Repository 直下に展開） | Welcome / Repository ビュー間のチップ重複排除 |
| Avatar 描画 | キャッシュなし毎フレーム new | **フォールバック描画キャッシュ**（`_cachedFallbackText` / `_cachedFallbackBrush`） | スクロール時のアロケーション圧軽減 |
| ChromelessWindow | 共通機能集約 | 共通機能集約 + `Screens.Changed` 監視で再最大化 | リモートデスクトップ解像度変化への追従 |

## 3. SSH キー管理

| 領域 | Upstream | Komorebi | 理由 |
|---|---|---|---|
| UI | リモート設定ダイアログにフィールド追加 | **SSHKeyPicker 専用 UserControl** | 「None / Key / CustomKey / Browse」を一貫した UX で扱う |
| Sentinel | なし | **`__NONE__` 凍結レガシー定数** (`LegacySSHKeyOptOutSentinel`) | 旧バージョンが書き込んだ値を尊重する後方互換 |
| 値検証 | エスケープのみ | **`IsSafeSshKeyPath` で実在 + 危険文字チェック** | `.git/config` 経由のシェルインジェクション多層防御 |
| GIT_SSH_COMMAND | 親環境を尊重 | **per-remote/global 設定が明示的なら親環境より優先** | UI 設定がサイレント無視される問題の修正 |

## 4. AWS CodeCommit 対応

| 領域 | Upstream | Komorebi | 理由 |
|---|---|---|---|
| URL 形式 | なし | **HTTPS / SSH / GRC の 3 形式パース** (`Remote.cs`) | 国内 AWS ユーザー向け |
| Console URL 変換 | なし | `TryGetVisitURL` / `TryGetCreatePullRequestURL` で 3 形式を AWS Console URL に変換 | AWS マネジメントコンソールへの遷移 |

## 5. AI 統合

| 領域 | Upstream | Komorebi | 理由 |
|---|---|---|---|
| Provider | OpenAI / AzureOpenAI / Gemini | **+ Anthropic** (`AnthropicHttpStrategy`) | Claude モデル対応 |
| API Key 保護 | 平文保存 | **AES-GCM 暗号化 + Windows DPAPI** | 同一マシン他ユーザーからの鍵窃取防御 |
| Anthropic ループ | なし | **`MaxToolCallIterations = 20`** | プロンプトインジェクションでの無限ループ防止 |

## 6. ローカリゼーション

| 領域 | Upstream | Komorebi | 理由 |
|---|---|---|---|
| 進捗ロケール | Linux のみ `LANG=C` | **全 OS で `LANG=C / LC_ALL=C`** | macOS 日本語ロケールでの偽エラー報告防止 |
| Locales | en, zh_CN, zh_TW, etc. | + ja_JP, fil_PH 等の追加 | 多言語サポート強化 |

## 7. コードスタイル・全般

| 領域 | Upstream | Komorebi | 理由 |
|---|---|---|---|
| ファイルスコープ namespace | block-scope | **file-scoped namespace** | 1 段インデント削減 |
| XML doc コメント | 英語 | **日本語 + WHY 中心** | 日本語チームの可読性 |
| Collection expression | `new List<T>()` | **`[]` 構文** (C# 12+) | 短縮記法 |
| ロック解除 → Mark*DirtyManually | 同期実装 | **ブロックスコープ + ロック解除後に Mark** | FSW バッファイベント競合の根絶（[docs/PITFALLS.md](docs/PITFALLS.md) 参照） |
| `Command.ReadToEnd` / `OS.UpdateGitVersion` の stdout/stderr 読取 | `Task.Run` で stderr を別スレッド読取 | **.NET 11 `Process.ReadAllText()`** | 追加スレッド不要で同時読取を保証（大量 stderr での検証あり） |
| `AvatarManager` の取得ループ | 100ms ポーリング | **`SemaphoreSlim` シグナル待ち + 開始済みダウンロードの完了待ち後に終了** | アイドル時の起床をなくし、Stop 時の破棄済みセマフォ Release 例外を防ぐ |
| `RepositoryNode.UpdateStatusAsync` / `Welcome.UpdateStatusAsync` | 子ノードを直列 await | **リポジトリ単位に平坦化し最大 4 並列** | Welcome 画面の状態確認時間を件数比例から短縮 |
| 起動引数パスの正規化 / IPC 受信側の bare 判定 | 通常起動は相対パスのまま、IPC 受信は bare 判定なし | **`Models.StartupPath.Normalize` を通常起動と IPC 転送で共通化し、IPC 受信にも bare 判定** | 相対 Id のノード保存と、bare リポジトリが二重起動経由で開けない問題の解消 |
| `HTTPSValidator` の判定 | 同一 `TcpClient` で 443→80、タイムアウトなし | **別 `TcpClient` + `CancellationToken` タイムアウト（`ProbeAsync`）** | 未完了接続での誤判定とハンドシェイクのハング防止。旧コードは 443 の接続拒否・DNS 失敗で false（http）になっていたが、コメントと上流の意図どおり「両方不通なら対応（true）」に揃えた（`Remote.cs` の SSH リモートの「ブラウザで開く」URL が https 側になる） |
| `RepositorySettings.Get` の元ハッシュ | `Task.Run` で後から計算 | **読込時に同期確定 + 破損 JSON の警告ログ** | 読込直後の変更が保存されなくなる競合の解消 |
| `BinaryFileViewer` の一時ファイル削除 | `finally` で無保護に削除してから `IsLoading=false` | **`IsLoading=false` を先に確定し、削除失敗は握ってログ** | 削除例外で読込中表示が残る不具合の解消 |
| アイコンだけのボタン | `ToolTip.Tip` のみ | **`AutomationProperties.Name` を同じ文言で付与** | Avalonia は ToolTip からアクセシブル名を導出しないため |
| `WorkingCopy.UpdateInProgressState`（進行中操作の判定） | UI スレッド上で判定とメッセージ読み込みを 1 メソッドで実行 | **`DetectInProgressContext` を背景スレッドで実行し、`ApplyInProgressState` が UI スレッドで反映・メッセージ自動入力** | `InProgress` コンストラクタが同期で git を 1〜3 回起動し、UI スレッドを塞いでいたため。上流の `UpdateInProgressState` に追従するときは両メソッドへ振り分ける |
| `IssueTracker` の URL テンプレート展開 | `$1`, `$2`… を順に `Replace`（展開済みの値も再走査） | **`ExpandTemplate` が 1 パスで展開し、展開済みの値は再走査しない** | グループ値に `$2` などを含むと後続の置換で再展開される不具合の解消。`$10` は短い番号から試す・不成立や範囲外は残す互換は維持 |
| `RepositorySettings` のキャッシュと保存 | 単純な `Dictionary`、`Save()` は例外を握りつぶす | **フルパス単位の参照カウント（最後のタブを閉じたときだけ破棄）、`SaveAsync` は例外を呼び出し元へ伝える** | worktree とメインが同じ設定ファイルを共有するため、片方を閉じると他方の設定が失われる問題と、保存失敗が利用者に伝わらない問題の解消（`RepositoryConfigure` の既存 catch が通知） |

## 8. CI / サプライチェーン保護

| 領域 | Upstream | Komorebi | 理由 |
|---|---|---|---|
| Actions 参照 | `actions/*@vN` 浮動タグ | **SHA ピン止め + Dependabot** | タグ付け替え攻撃対策 |
| RestoreLockedMode | `$(ContinuousIntegrationBuild)` で実質無効 | **CI・リリースが `-p:RestoreLockedMode=true` を明示して lockfile を厳密に検証**（`ci.yml`・`dependency-validation.yml`・`build.yml`・`scripts/release-local.ps1`） | AOT + multi-RID 展開で transitive deps (`Microsoft.DotNet.ILCompiler` / `Microsoft.NET.ILLink.Tasks`) が単一 lockfile と整合せず NU1004 になっていたため、`Directory.Build.targets` が構成・AOT・RID ごとに lockfile を分ける（`packages.lock.json` は Debug の正本、`packages.Release.lock.json`、`packages.Release.<rid>.lock.json` など）。運用は [docs/agents/build-and-lockfiles.md](docs/agents/build-and-lockfiles.md) を参照。`Directory.Build.props` の `ContinuousIntegrationBuild` 条件行は、その環境で同じ固定復元を既定にする補助 |
| homebrew-notify | `release: published` で tap へ通知 | **workflow ごと削除** | Release/タグを作らない R2 単独配信のため一度も起動しない死んだ workflow だった |

---

## 運用ルール

1. **新規 cherry-pick で衝突発生時**: このドキュメントの該当行を確認し、Komorebi 側の理由が今でも有効か判断する
2. **意図的乖離を解消する場合**: 該当行を削除し、対応する Komorebi 側コードも upstream に合わせて簡略化する
3. **新しい意図的乖離が発生したら**: 該当行を追加（領域 / Upstream / Komorebi / 理由 の 4 列）
4. **Upstream への提案候補**: ここに列挙した乖離のうち上流に PR で還元できそうなものは、別途 issue で議論する

最終更新: 2026-11-21 (文書参照の修正: CLAUDE.md を AGENTS.md / docs/PITFALLS.md へ)
