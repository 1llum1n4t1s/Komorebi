# Komorebi の設計

Komorebi は SourceGit を基にした、Windows・macOS・Linux 向けの Git GUI クライアントである。Git CLI を通じてローカルリポジトリとリモートを操作し、履歴・差分・作業ツリーを可視化する。利用方法は [README.md](README.md)、開発規約は [AGENTS.md](AGENTS.md)、実装上の注意は [docs/PITFALLS.md](docs/PITFALLS.md) を参照する。

## コンポーネントと境界

| コンポーネント | 責務・境界 | 主な実装 |
|---|---|---|
| アプリ起動 | 更新フック、データ保存先・ログ初期化、GUI とリベースエディタ起動の分岐 | `src/App.axaml.cs`、`src/App.Commands.cs` |
| UI | View とバインディング、入力・描画・ウィンドウ操作 | `src/Views/`、`src/Converters/` |
| テキストエディタ | 描画・編集と TextMate の色付け。差分の解釈はアプリ側 | `depends/AvaloniaEdit/src/`、`src/Models/TextMateHelper.cs` |
| アプリ状態 | Launcher のタブ、Repository の各ページ、Popup の検証と進捗 | `src/ViewModels/` |
| Git 実行 | 引数・SSH 環境の構築、プロセス実行、出力解析・中断 | `src/Commands/Command.cs` と派生 |
| データモデル | コミット・参照・差分・グラフ、ファイル監視 | `src/Models/` |
| OS 連携 | データ保存先、外部ツール等の OS 差異 | `src/Native/OS.cs` の `IBackend` |
| AI 生成 | 差分取得ツールを使ったコミットメッセージ生成 | `src/AI/` |
| 配信 | CI のパッケージ作成、Windows 署名（Sigilune）、R2 配信 | `.github/workflows/release.yml`、`scripts/release-local.ps1` |

## 詳細

- [UI の構成とデータフロー](docs/design/ui-and-data-flow.md): VM の寿命、View の再利用、差分読込の最新要求のみ反映。
- [不変条件と採用済み設計判断](docs/design/design-decisions.md): Git CLI を正本とする理由、SSH 鍵解決、配信の責務分離などの判断と代償。
- [クローンの復旧と認証境界](docs/design/clone-recovery.md): 長いパスの一度限りの復旧とサブモジュール認証の隔離。
- [リポジトリの信頼境界](docs/design/repository-trust.md): `safe.directory` 登録の対象をリポジトリ境界に限定する。
- [設定と資格情報](docs/design/credential-storage.md): API キー・追加ヘッダーの暗号化と鍵読込失敗時の保持。
- [起動診断と単一起動](docs/design/startup-diagnostics.md): ロガー非依存の起動診断と IPC による単一起動。

上流との機能差と同期時の採否は [docs/UPSTREAM-SYNC.md](docs/UPSTREAM-SYNC.md) に記録する。
