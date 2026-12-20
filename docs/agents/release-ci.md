# CI/CD とリリース

CI の構成は [.github/workflows](../../.github/workflows) を参照する。`ci.yml` の NuGet キャッシュキーは csproj・`Directory.Build.*`・`packages*.lock.json`・`global.json` のハッシュで作るため、復元に影響する入力を増やしたらキーにも含める。

版タグ `v<x.y.z>` の push で `release.yml` が `guard`（軽量タグ・main の祖先・`Directory.Build.props` の版との一致を、Environment も Secrets も使わず確認）の後に `build.yml` → `package.yml` → `velopack.yml` → `r2-upload` → `windows-release` を進める。GitHub Releases は作らず R2 単独配信で、手元から重ねて配信しない。

ジョブ間の成果物は R2 経由で受け渡す。`build.yml` は publish 出力の PDB をアップロード前に削除する（配布物に含めず、Native AOT では 1 ランタイムあたり数百 MB になるため）。後続ジョブを PDB に依存させない。

- Windows の署名・配信とローカル検証: [windows-release.md](windows-release.md)
- ランナー・クロスビルド・パッケージ作成の制約: [ci-runners.md](ci-runners.md)
- 配信ドメイン・R2 転送・配布物検証・旧版清掃: [r2-distribution.md](r2-distribution.md)
