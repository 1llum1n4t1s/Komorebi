# R2 配信と旧版清掃

- 配信先は `komorebi.kagayoi.com`（R2 `komorebi-updates`）。旧ドメイン `nephilim.jp` は削除済みで、旧ホストへ更新確認する出荷済みバイナリは更新できない。
- 配布は PowerShell 7.2 以降と `scripts/R2Distribution.Common.ps1` を使い、Node.js・pnpm・Wrangler は不要。署名・転送・検証の正本は `scripts/R2Transfer.Core.cs` で、PS helper は互換入口。更新時は中核と入口を同じディレクトリへ同梱する。
- 固定名は `no-cache, must-revalidate`、版付き成果物は 1 年キャッシュ。payload を先、assets・RELEASES・releases を最後に送る。
- アップロード前に `python3 build/scripts/verify-release-artifacts.py --packages packages --version <version> --source-sha <40桁SHA>` で検証する（`rpm`・`rpm2cpio`・`squashfs-tools`・`libarchive-tools` が必要）。不一致なら配信しない。
- 旧版清掃は所有する経路に限る。CI の `r2-upload` は Windows の全世代の nupkg・standalone zip・固定名 installer を保護し、Windows は署名リリースだけが清掃する。ローカル側は未ビルドのチャンネルの manifest 参照も保持し、取得・形式検証に失敗したら清掃を中止する。理由は [設計](../design/design-decisions.md)。
- 製品ページは兄弟リポジトリの `../vps-web/deploy/deploy-lp.ps1` で配信し、公開ホスト・更新ファイルの既存経路を維持する。
