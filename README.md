# Komorebi

[![license](https://img.shields.io/github/license/1llum1n4t1s/Komorebi.svg)](LICENSE)

C# / .NET 11 と Avalonia UI で構築されたクロスプラットフォームのオープンソース Git GUI クライアントです。Git CLI をラップし、日常の Git 操作をビジュアルに行えます。

> [!NOTE]
> 本プロジェクトは [SourceGit](https://github.com/sourcegit-scm/sourcegit) のフォークです。オリジナルの開発者および全コントリビューターに感謝いたします。

| ダークテーマ | ライトテーマ |
|:---:|:---:|
| ![ダークテーマ](./docs/screenshots/theme_dark.png) | ![ライトテーマ](./docs/screenshots/theme_light.png) |

## 本家 SourceGit との主な違い

* **初回セットアップと多言語** — 初回起動で言語とデフォルト Clone 先を設定。OS 言語を自動検出し、タガログ語・サンスクリット語・ラテン語を加えた 18 言語に対応
* **Git 操作** — Squash/Fixup 後の強制プッシュ（`--force-with-lease`）、ブランチ作成後の自動プッシュ、Staged を上に置く配置、リポジトリ自動スキャン、失敗時の原因と対処のヒント表示（`dubious ownership` や鍵の権限過多はワンクリック修正）
* **テーマ** — OneDark・White テーマ、オリジナルアイコン
* **SSH 鍵管理** — `~/.ssh/` を走査し、リモート個別 → グローバル → ssh-agent の順で鍵を選択。鍵の生成にも対応
* **AWS CodeCommit** — HTTPS / SSH / `codecommit://` に対応し、コンソール・PR 作成 URL を生成
* **リモート設定の統合** — Fetch / Push URL・プッシュ禁止・SSH 鍵・Prune を1つのダイアログで設定
* **自動アップデート** — Velopack による差分更新（配信元 `komorebi.kagayoi.com`）

## 動作環境

| OS | アーキテクチャ |
|----|------------|
| Windows 10 以降 | x64, arm64 |
| macOS 13.0 以降 | arm64 (Apple Silicon) |
| Linux | x64, arm64（Debian 12 の X11 / Wayland で確認） |

Git 2.25.1 以上が必要です。

## インストール

| OS | ダウンロード |
|----|--------------|
| Windows x64 | [Komorebi-win-x64-Setup.exe](https://komorebi.kagayoi.com/Komorebi-win-x64-Setup.exe) |
| Windows ARM64 | [Komorebi-win-arm64-Setup.exe](https://komorebi.kagayoi.com/Komorebi-win-arm64-Setup.exe) |
| macOS Apple Silicon | [Komorebi-osx-arm64-Setup.pkg](https://komorebi.kagayoi.com/Komorebi-osx-arm64-Setup.pkg) |
| Linux x64 | [Komorebi-linux-x64.AppImage](https://komorebi.kagayoi.com/Komorebi-linux-x64.AppImage) |
| Linux ARM64 | [Komorebi-linux-arm64.AppImage](https://komorebi.kagayoi.com/Komorebi-linux-arm64.AppImage) |

起動時に新しいバージョンがあれば通知されます。Windows ポータブル zip や deb / rpm も同じ配信元にあります。

* **Windows** — 公式の [Git for Windows](https://git-scm.com/download/win) を使ってください（MSYS Git は非対応）。クローンで `Filename too long` が出た場合は、グローバル設定 `core.longpaths` を `true` にして一度だけ復旧を試みます。失敗したら短い保存先を選んでください。
* **macOS** — `.pkg` を手動で入れた場合は `sudo xattr -cr /Applications/Komorebi.app` を実行します。[git-credential-manager](https://github.com/git-ecosystem/git-credential-manager/releases) が必要です。PATH を指定する場合は `echo $PATH > ~/Library/Application\ Support/Komorebi/PATH`。
* **Linux** — `xdg-utils` と git-credential-manager または git-credential-libsecret が必要です。HiDPI では `AVALONIA_SCREEN_SCALE_FACTORS`、アクセント付き文字を入力できない場合は `AVALONIA_IM_MODULE=none` を設定します。

### データ保存先

| OS | パス |
|----|------|
| Windows | `%APPDATA%\Komorebi` |
| macOS | `~/Library/Application Support/Komorebi` |
| Linux | `$XDG_CONFIG_HOME/Komorebi`（未設定時 `~/.config/Komorebi`）。既存の `~/.komorebi` があればそれを使用 |

実行ファイルと同じ場所に `data` フォルダを作るとポータブルモードになります（Windows / Linux AppImage）。

## 使い方

```
komorebi <DIR>                       # リポジトリを開く
komorebi --history <FILE_OR_DIR>     # 履歴を表示
komorebi --blame <FILE_PATH>         # Blame を表示（HEAD）
```

* **リポジトリの信頼確認** — Git が `dubious ownership` を検出すると確認ダイアログを表示し、承認するとそのリポジトリだけをグローバル `safe.directory` に登録して開きます。
* **Git 操作** — Clone / Fetch / Pull / Push、ブランチ、マージ、インタラクティブリベース、タグ、スタッシュ、Cherry-pick、Bisect、ワークツリー、サブモジュール、GitFlow、Git LFS。
* **差分と履歴** — テキスト・画像・バイナリ差分、コミットグラフ、フィルタ・検索、ブックマーク、署名検証、ホスティングサービスへのリンク。
* **AI コミットメッセージ** — OpenAI / Azure OpenAI / Gemini / Anthropic で生成します。API キーと追加 HTTP ヘッダーはデータフォルダの `preference.json` に暗号化して保存し、鍵は `ai-api-key.key` に置きます（Windows は現在のユーザーに紐付け）。キーが使えなくなったら鍵ファイルへのアクセスを回復して再起動するか、キーを再入力します。空欄で保存すると削除します。
* **その他** — Issue トラッカー連携、カスタムアクション、ワークスペース、貢献統計、外部エディタ・差分ツール・ターミナルの自動検出、テーマの JSON 上書き、リポジトリごとの設定。

## 開発・ライセンス

開発規約は [AGENTS.md](AGENTS.md)、設計は [DESIGN.md](DESIGN.md) を参照してください。[MIT License](LICENSE)。サードパーティライセンスは [THIRD-PARTY-LICENSES.md](docs/THIRD-PARTY-LICENSES.md) にあります。
