# 起動診断と単一起動

`Models.Logger` (SuperLightLogger) は「初期化後」かつ「非同期バッファ経由」でしか書けないため、起動時クラッシュを 2 種類取りこぼす。`src/Models/StartupDiagnostics.cs` がその穴を埋める。`Bind()` 前の同期ログは `%TEMP%/Komorebi`、その後の同期ログとマーカーは通常ログと同じディレクトリに出力する。Windows の通常モードでは `%LOCALAPPDATA%/Komorebi/logs`、それ以外は `<DataDir>/logs` を使う。Windows の旧ログフォルダーに残った起動マーカーも収集し、稼働中のプロセスのものは次回に残す。

1. **ロガー初期化前の失敗** (Velopack フック / `SetupDataDir` / `Logger.Initialize` 自体) → `StartupDiagnostics.WriteFatal()` が Logger 非依存の同期書き込みで `Komorebi_startup_crash.log` に残す (DataDir 確定前は `%TEMP%/Komorebi`)。
2. **プロセス内で何も書けない死に方** (Native AOT のアクセス違反、ランタイム abort、強制終了、電源断) → 起動中は `logs/startup-<pid>.marker` を置き、`MarkStage()` で到達ステージを同期更新する。UI スレッドが最初のアイドル (`DispatcherPriority.ApplicationIdle`) に到達したら `Stabilizing` へ遷移し、**60 秒の安定化観察期間**を経てから `MarkCompleted()` でマーカーを削除する（起動数秒後のサイレントクラッシュも検出するため）。正規終了経路 (`App.Quit` / `desktop.Exit` / IPC 転送成功後の終了 / リベースエディタ終了) では観察期間中でも即座に `MarkCompleted()` して誤検出を防ぐ。次回起動時に残留マーカーを見つけたら「前回の起動が完了しませんでした（到達ステージ付き）」を通常ログ (Warning) とブートストラップログの両方へ記録する。PID 再利用の誤検出は `startedTicks` (プロセス開始時刻) の一致判定で防ぐ。

ステージは `StartupStage` enum (ProcessStart → VelopackHook → DataDir → LoggerInit → LaunchModeCheck → AvaloniaStart → AppInitialize → FrameworkInitialized → WaitingFirstIdle → Stabilizing → Completed)。`Logger.LogCrash` のレポートにも現在ステージが入る。

`Environment.Exit` は `finally` を走らせないため、正常なリベースエディタ終了では診断の完了と Logger の破棄を明示している。

通常 GUI 起動では `TryLaunchAsNormal` 冒頭で `Models.FontWarmup.Run()` がフォールバックフォントの GlyphTypeface を一括生成する（SkiaSharp 3.x の DirectWrite 読み取り × GC ファイナライザ競合クラッシュの軽減。詳細は [PITFALLS.md](../PITFALLS.md)）。

## 単一起動

`IpcChannel` はユーザーと DataDir からパイプ名を作り、`process.lock` の排他ロックと現在ユーザー専用の名前付きパイプで単一起動を管理する。状態は `FirstInstance`・`LockUnavailable`・`Failed` を区別する。通常 GUI の `App` はロック競合時に最大 3 回転送を試み、失敗ごとにロックを再取得する。相手が終了した場合は自分が最初のインスタンスとして起動できる。パイプ初期化失敗時は取得済みロックを解放する。

IPC 転送成功だけを正常な二重起動の終了（exit 0）と扱う。転送不能または初期化失敗では `IpcChannel.Startup` の fatal 診断と exit 1 を残し、起動完了マーカーを正常終了として消さない。
