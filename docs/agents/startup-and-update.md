# 起動・IPC・自動更新

### 起動・IPC の変更

診断の出力先・ステージ・単一起動の責務は [設計](../design/startup-diagnostics.md) を参照する。

- 起動シーケンスに重い処理を挟むときは対応する `StartupDiagnostics.MarkStage()` を追加する。`TryLaunchAsNormal` の `FontWarmup.Run()` を維持する。
- 正常終了では観察期間中でも `MarkCompleted()` を呼ぶ。`Environment.Exit` は `finally` を実行しないため、正常なリベースエディタ終了・IPC 転送成功の終了では `MarkCompleted()` と `Logger.Dispose()` を明示する。
- ロック未取得を正常な二重起動と断定しない。転送成功だけを exit 0 とし、転送不能・IPC 初期化失敗の診断と exit 1 を維持する。

### Auto-Update (Velopack)
- Entry point: `Main()` (`App.axaml.cs`) では起動診断の開始・ステージ記録に続けて `VelopackApp.Build().SetAutoApplyOnStartup(false).Run()` を呼び、DataDir・Logger・Avalonia の初期化より前に更新フックを処理する。自動適用は切る: Komorebi.exe は git から askpass・コアエディター・rebase 用エディターとして起動され、残った版があるとその補助プロセスから適用が始まり、本体ウィンドウと git 操作が強制終了される恐れがあるため。キャッシュ済みの版は自動では適用しない。次の更新確認（起動時の自動確認または手動確認）でダイアログが出て、利用者が更新を選ぶと、ダウンロード済みの nupkg を再利用して適用される。
- `App.Check4Update()` uses `UpdateManager` + `SimpleWebSource` pointed at `Preferences.UpdateBaseUrl` (= `https://komorebi.kagayoi.com`, Cloudflare R2 カスタムドメイン) as the **primary** update feed
- 配信元 URL は `Preferences.CanonicalUpdateBaseUrl` 定数で 1 箇所管理する。`UpdateBaseUrl` プロパティは `[JsonIgnore]` 付きの薄いラッパーで、外部 JSON からの上書きを不可にする
- 通常リリースは **R2 単独配信**（GitHub Releases は作らない）。**どちらも版タグ `v<x.y.z>` の push で起動する `.github/workflows/release.yml` が配信し、osx-arm64 / linux-x64 / linux-arm64 + standalone パッケージは `r2-upload` ジョブ、win-x64 / win-arm64 はその後の `windows-release` ジョブ (`scripts/release-local.ps1` + Sigilune 署名)** の役割分担（詳細は [release-ci.md](release-ci.md)）
- 旧 `GithubSource` クライアント救済は GitHub Releases に「踏み台 (R2 対応版を含む最初のバージョン)」を **1 つだけ** publish する方式。2 段階更新（旧 → 踏み台版 → R2 最新）で乗り換えさせる。踏み台 publish は `/transfer-cf` 移行作業時に 1 回だけ実施し、踏み台 Release は **削除せず残す**（継続併用はしない）
- `App.Check4Update()` constructs the `UpdateManager` and delegates update checks, progress UI, download, and apply/restart to `VelopackUpdateDialog.UpdateDialogWindow.ShowAsync()`
- `Models.UpdateDialogStrings` supplies localized dialog text; ignored versions remain in `Preferences.IgnoreUpdateTag`
- Compile flag `DISABLE_UPDATE_DETECTION` skips update checks entirely
