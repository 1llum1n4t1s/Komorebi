# CI ランナーとビルド環境

- 公開リポジトリなので全ジョブを GitHub 提供ランナーで動かし、self-hosted へ戻さない。macOS は Apple Silicon の `macos-latest`（`build.yml`・`velopack.yml` は matrix の `os`、`package.yml` は固定ラベル）。
- `build.yml` の Windows（Native AOT）は VS 2026（MSVC 14.5x）を持つ `windows-2025`。`windows-2022` の MSVC 14.44 は win-arm64 で LNK1322 になるため戻さない。
- .NET インストールスクリプトは `builds.dotnet.microsoft.com` から再試行付きで取得し、不安定だった `dot.net` へ戻さない。
- Linux は Docker なしでランナー上で直接ビルドする。linux-x64 は `ubuntu-24.04`、linux-arm64 は `ubuntu-24.04-arm` でネイティブ。`package.yml`・`velopack.yml` の Linux ジョブと検証系は x64 の `ubuntu-latest` で処理する。
- arm64 クロスコンパイル設定（`Configure arm64 cross-compilation`）は `runner.arch != 'ARM64'` の場合だけ実行し、既存ソースは amd64 に制限する。
- appimagetool はホスト CPU 用（`uname -m`）を取得し、AppImage の CPU は `ARCH` で指定する。`vpk` は実行ファイルから RID を判定する。RPM はクロス CPU で `--define "__strip /bin/true"` により strip を省く。
- `vpk` は .NET 10 向けのため `velopack.yml` で `DOTNET_ROLL_FORWARD=Major` を設定する。.NET 11 の publish 出力はサテライトリソースのフォルダーを含むため、deb・rpm のコピーは `cp -rf` を維持する。
