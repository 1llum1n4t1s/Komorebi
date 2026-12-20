# Windows リリース（CI の `windows-release` ジョブ）

- `/vava` で `Directory.Build.props` の版を確定し、その main の commit へ軽量タグ `v<版>` を付けて push する。upstream 由来のタグが手元に多数あるため `git push --tags` は使わず、タグを 1 本ずつ指定する。
- `release.yml` の `windows-release` ジョブ（`windows-2025`、Environment `release`）が `r2-upload` の後に承認待ちなしで `scripts/release-local.ps1` を実行し、win-x64 / win-arm64 の build・Sigilune 署名・R2 upload・cleanup を行う。完了を確認する。Secrets は `SIGILUNE_EMAIL` / `SIGILUNE_TOTP_URI` / `CLOUDFLARE_API_TOKEN` だけを使う。
- 未署名フィードが署名済み成果物を上書きしないよう、`velopack.yml` の matrix に win-x64 / win-arm64 を含めない。
- `vpk pack --runtime` の明示指定を維持し、生成する CPU と更新チャンネルを一致させる。前提条件と `-Runtimes` はスクリプト冒頭が正本。
- アップロード前検証（manifest・nupkg・portable の版・CPU・署名・hash）を維持し、`-SkipUpload` でも通す。
- アップロード後は固定 URL を全件パージし、R2 書込みとパージ API の受付成功を確認して旧版清掃へ進む。公開後の配信内容取得・ハッシュ照合・伝播待ちは行わない。清掃時の他チャンネル manifest 取得は保持対象の保護のため維持する。
- `package.yml` の win standalone zip（`komorebi_*.zip`）は未署名。署名するには Windows ジョブへの Sigilune 組込み（Environment `release` 化）が必要。

## ローカル実行

配信しない検証（`-SkipUpload`）専用で、CI と重ねて配信しない（同じ版の二重配信になる）。スクリプトはグローバルの `vpk` を最新安定版へ入れ替えるため、`-SkipUpload` でも手元の版が変わる。事前に Sigilune のクラウドログインを確認し、失敗時は `sigilune status` で登録を確認するよう案内し、ログインを自動再試行しない。

```powershell
$sigilune = if ($env:SIGILUNE_EXE) { $env:SIGILUNE_EXE } else { Join-Path $env:USERPROFILE '.local\Sigilune\bin\sigilune.exe' }
& $sigilune login
if ($LASTEXITCODE -eq 0) { pwsh -NoProfile -File scripts/release-local.ps1 -SkipUpload } else { throw 'Sigilune でクラウドにログインできなかったよ。sigilune status で登録を確認してね' }
```
