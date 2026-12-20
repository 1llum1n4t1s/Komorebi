# 実行経路の E2E 検証

次のプロジェクトは `Komorebi.slnx` の対象外なので、対応する実装を変えたら個別に実行する（Localization.E2E はローカライズ系 workflow と dependency-validation でも実行される）。Git を引数に取る検証ではインストール済み実行ファイルの絶対パスを指定する。

| 変更対象 | 必須コマンド（Windows の例） | 詳細 |
|---|---|---|
| クローン、長いパス復旧、サブモジュール認証 | `dotnet run --project tests/CloneLongPaths.E2E/CloneLongPaths.E2E.csproj -- 'C:\Program Files\Git\cmd\git.exe'` | [README](../../tests/CloneLongPaths.E2E/README.md) |
| API キー保存、IPC のロック・転送・復旧 | `dotnet run --project tests/Recovery.E2E/Recovery.E2E.csproj -c Release -p:DisableAOT=true` | [README](../../tests/Recovery.E2E/README.md) |
| 画像差分、View 再利用、Fetch/Pull/Push の入力、About | `dotnet run --project tests/UIWorkflow.E2E/UIWorkflow.E2E.csproj -- 'C:\Program Files\Git\cmd\git.exe'` | [README](../../tests/UIWorkflow.E2E/README.md) |
| ローカライズ検証 CLI の失敗時終了 | `bun tests/Localization.E2E/Run.mjs` | 読込失敗時の exit 1 と書込抑止を本番と同じ Bun CLI で検証。`--bun <実行ファイル>`・`--artifacts <絶対パス>` で指定可 |
| R2 転送プロトコル（`scripts/R2Transfer.Core.cs`・`scripts/R2*.ps1`・`tests/R2Transfer`） | `pwsh tests/R2Transfer/Run.ps1 -WorkRoot <未使用の絶対パス>` | オフラインで動く。`WorkRoot` は存在しない絶対パスで、リンクを含む親は不可。`ci.yml`・`dependency-validation.yml` でも実行される。配信仕様は [r2-distribution.md](r2-distribution.md) |

ローカライズ E2E ハーネスを変えたら `bun test tests/Localization.E2E/Run.test.mjs` も実行する（`localization-update.yml` やそのスクリプトを変えたら `bash tests/Localization.E2E/Workflow.test.sh <一時ディレクトリ>` も）。成果物の親ディレクトリは `KOMOREBI_LOCALIZATION_ARTIFACTS` で指定でき、既定は `tests/CloneLongPaths.E2E/bin/localization-artifacts/<実行ID>/`。

各実行の `result.json`・ログ・fixture・画像を保持し、結果と再現手順を報告する。設定と資格情報は隔離される。GUI 起動・OS 支援技術・外部 SSH 接続は検証範囲外で、必要なら実デスクトップで別途確認する。
