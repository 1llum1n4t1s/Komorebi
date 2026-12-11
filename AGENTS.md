# AGENTS.md

**Komorebi** は [SourceGit](https://github.com/sourcegit-scm/sourcegit) のフォークで、C#/.NET 11 と Avalonia UI 12 の Git GUI クライアント（`https://github.com/1llum1n4t1s/Komorebi`）。構造と設計判断は [DESIGN.md](DESIGN.md)、落とし穴は [docs/PITFALLS.md](docs/PITFALLS.md) を参照する。

## 構成

`Komorebi.slnx`: `src/Komorebi.csproj`（本体）、`tests/Komorebi.Tests/`（xUnit v3）。`depends/AvaloniaEdit/` は直接追跡する同梱エディタ（submodule ではない）。`build/` はパッケージ用、`.github/workflows/` は CI。

## 必須コマンド

```bash
dotnet build
dotnet format --verify-no-changes src/Komorebi.csproj
dotnet test --project tests/Komorebi.Tests/Komorebi.Tests.csproj
bun build/scripts/localization-check.js
```

`Directory.Build.props` は IDE 診断を build error にする（未使用 `using` は抑制せず直す）。版の正本も同ファイル。

## 詳細の参照先

- ビルド設定・依存・ロックファイルを変える前に [docs/agents/build-and-lockfiles.md](docs/agents/build-and-lockfiles.md) を読む。
- テストの書き方・slnx 外の E2E・同梱エディタの検証は [docs/agents/testing.md](docs/agents/testing.md) を読む。
- Git コマンド・SSH 鍵・CodeCommit・リモート設定を変える前に [docs/agents/git-command-layer.md](docs/agents/git-command-layer.md) を読む。
- View・Popup・ローカライズ・テーマ・ウィンドウ状態を変える前に [docs/agents/ui-implementation.md](docs/agents/ui-implementation.md) を読む。
- 起動・IPC・Velopack 自動更新を変える前に [docs/agents/startup-and-update.md](docs/agents/startup-and-update.md) を読む。
- AI の API キー保存を変える前に [docs/agents/ai-credentials.md](docs/agents/ai-credentials.md) を読む。
- CI・リリース・R2 配信を変える前に [docs/agents/release-ci.md](docs/agents/release-ci.md) を読む。
- CI のランナー・ビルド環境を変える前に [docs/agents/ci-runners.md](docs/agents/ci-runners.md) を読む。
- slnx 外の E2E 対象の実装を変えたら [docs/agents/e2e-verification.md](docs/agents/e2e-verification.md) を読む。
- R2 配信・旧版清掃を変える前に [docs/agents/r2-distribution.md](docs/agents/r2-distribution.md) を読む。
- Windows リリース・署名を変える前に [docs/agents/windows-release.md](docs/agents/windows-release.md) を読む。

## 常に守る規約

- 書式は `.editorconfig` と `dotnet format` が正本。Allman、`var`・collection expression 優先、`_camelCase`／`s_camelCase`／定数 `PascalCase`。
- 色は `Themes.axaml` の `Brush.*` を `DynamicResource` で参照し、直書きしない。文言は `en_US.axaml` 基準で全言語のキーを揃える。
- 所有権エラーでは `Models.SafeDirectories` と `TrustRepository` を使い、stderr の提案だけで別パスやワイルドカードを信頼しない。
- 通常の公開は版タグ `v<x.y.z>` の push で `release.yml` に任せ、手元から重ねて配信しない。
- 上流の定期 cherry-pick を維持し、Komorebi 固有設計は保持する。採否は SHA 単位で記録する（[docs/UPSTREAM-SYNC.md](docs/UPSTREAM-SYNC.md)、[DIVERGE.md](DIVERGE.md)）。
