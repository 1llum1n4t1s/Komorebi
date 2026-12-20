# ビルドとロックファイル


```bash
# Restore (depends/AvaloniaEdit is vendored, no submodule init needed)
dotnet restore

# Build
dotnet build

# Run
dotnet run --project src/Komorebi.csproj

# Format check (CI enforced)
dotnet format --verify-no-changes src/Komorebi.csproj

# Release publish (platform-specific, AOT by default)
dotnet publish src/Komorebi.csproj -c Release -o publish -r win-x64 -p:RestoreLockedMode=true

# Build without AOT (faster for local testing)
dotnet publish src/Komorebi.csproj -c Release -o publish -r win-x64 -p:DisableAOT=true -p:RestoreLockedMode=true

# Build without update detection
dotnet build -p:DisableUpdateDetection=true
```

`Directory.Build.props` は厳格な build 時検査を強制する:
- `EnforceCodeStyleInBuild=true` — IDE 診断を build error にする。未使用 `using` は抑制せず修正する。
- `GenerateDocumentationFile=true` — required for `IDE0005` to detect unused usings; produces an XML doc next to the assembly. `src/Komorebi.csproj` sets `PublishDocumentationFile=false` so this file (unused at runtime, about 1.8 MB) stays out of the publish output.
- `NoWarn=CS1591` — silences "missing XML doc comment" warnings so IDE-style analysis stays the only signal.
- `<Version>` here is the source of truth for both packaging and Velopack.
- `RestorePackagesWithLockFile=true` — app/test projects keep separate `packages.lock.json` files. After changing a `PackageReference`, run `dotnet restore --force-evaluate`, review all affected lockfiles, then verify with `dotnet restore --locked-mode`. E2E projects outside the solution require the same restore checks with their explicit project paths.
- `Directory.Build.targets` separates restore graphs: `packages.lock.json` is the non-RID Debug baseline; Release uses `packages.Release.lock.json`, and the app with `DisableAOT=true` uses `packages.Release.NoAOT.lock.json`. An explicit RID adds a suffix (for example `packages.Release.win-x64.lock.json`). Regenerate and locked-restore each affected configuration with `-p:Configuration=Release` / `-p:DisableAOT=true` / `-r <rid>` as appropriate. SDK changes can update the implicit AOT tool packages. Publishing must not overwrite or regenerate the Debug baseline.
- Locked restore also requires the selected lockfile to exist before NuGet runs. Keep the Release locks for all five publish RIDs (`win-x64`, `win-arm64`, `osx-arm64`, `linux-x64`, `linux-arm64`) tracked, and publish with `-p:RestoreLockedMode=true`. Generate cross-compilation locks with `NETCoreSdkRuntimeIdentifier` matching the build host (`win-x64` for Windows, `linux-x64` for x64 Linux, `linux-arm64` for the native ARM64 Linux runner, `osx-arm64` for macOS); missing files must fail rather than silently generate an unlocked baseline.

## 依存関係

依存の正本は `src/Komorebi.csproj` と `Directory.Build.props`。Avalonia 本体と DataGrid は指定バージョンが異なるため、更新時は各パッケージの提供版と互換性を確認する。Velopack の更新ではフィード互換性を検証する。LiveChartsCore は Avalonia 12 対応版を選び、更新時に `LibraryCompatibilityTests` でチャート生成を検証する。CJK フォントは同梱せず `InstalledFont.GetLocaleDefaults()` のシステムフォールバックを使い、Inter は NuGet から提供する。
