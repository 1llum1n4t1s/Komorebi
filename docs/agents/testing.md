# テストと E2E 検証

```bash
dotnet test --project tests/Komorebi.Tests/Komorebi.Tests.csproj
bun build/scripts/localization-check.js   # CI で強制
```

`global.json` は Microsoft.Testing.Platform を選択しているため `--project` 形式を使う。CI と同じ検証は `dotnet build -c Release -p:RestoreLockedMode=true` の後に `dotnet test --project tests/Komorebi.Tests/Komorebi.Tests.csproj -c Release --no-build`。

ローカライズ用依存は `build/scripts` で `bun install --frozen-lockfile --ignore-scripts` を実行する（`packageManager` の Bun を使い、Node.js・pnpm は不要）。ローカライズ CLI は全 XML の読込・解析・生成が成功するまで書き込まないが、書込中の障害までは復旧しない。`localization-check.yml` は `contents: read` で検証し、main への push 時の自動コミットは `contents: write` の `localization-update.yml` が担う。

Bun・NuGet 等の更新は Dependabot（Bun の minor/patch は集約、major は個別。日程は [dependabot.yml](../../.github/dependabot.yml)）で行い、検証は `dependency-validation.yml` が担う。検証済みの PR は `dependabot-auto-merge.yml` が自動マージする。依存の固定・差し替え・信頼範囲を変える差分（`package.json` の `overrides`・`resolutions`・`patchedDependencies`・`trustedDependencies`・`workspaces`、`patches/`）は CI の成功だけでは安全と判断できないため、人手で確認してマージする。

slnx 外の E2E プロジェクトは変更対象ごとに実行する。対応表と成果物の扱いは [e2e-verification.md](e2e-verification.md) を参照する。

## 同梱エディタの検証

同梱エディタを変えたら slnx 外の demo と NUnit テスト（net11.0）も検証する。

```bash
dotnet build depends/AvaloniaEdit/AvaloniaEdit.sln -c Release
dotnet test --project depends/AvaloniaEdit/test/AvaloniaEdit.Tests/AvaloniaEdit.Tests.csproj -c Release --no-build
```

日本語 IME、描画余白、矩形選択の文字列 DataFormat、Avalonia 12 対応を維持する。統合元は [README](../../depends/AvaloniaEdit/README.md)、責務境界と寿命は [DESIGN.md](../../DESIGN.md)。
