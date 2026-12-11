# リポジトリの信頼境界

起動・追加・オープン時に Git が所有権エラーを返した場合、`Launcher` / `OpenLocalRepository` は `TrustRepository` で対象と理由を表示し、利用者の確認後に `AddSafeDirectory` で Git のグローバル `safe.directory` へ登録する。登録成功後にルートを再照会してリポジトリを追加・表示し、失敗・中断時は先へ進めない。

`Models.SafeDirectories` は選択パスから最も近い `.git`（worktree のファイルを含む）または bare リポジトリの境界を求める。stderr の提案はその境界と一致する場合だけ採用し、`*` や `/*` による範囲拡大を認めない。Windows の UNC パスでは Git の `%(prefix)/` 表現を保持する。診断文字列に埋め込まれた別パスを信頼対象にしないためである。
