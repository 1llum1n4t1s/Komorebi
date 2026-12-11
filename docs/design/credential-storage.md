# 設定と資格情報

`Preferences` の JSON 保存は UI 状態と AI サービス設定を扱う。`AI.Service` の公開 API キーと JSON に書く `ProtectedApiKey` は分離され、`ApiKeyProtector` が AES-GCM で暗号化する。追加 HTTP ヘッダーも `ExtraHeaders` と `ProtectedExtraHeaders` を分離し、Authorization 等を含む設定全体へ同じ保護・暗号文保持・旧平文移行を適用する。鍵は DataDir の `ai-api-key.key` に置き、Windows は DPAPI CurrentUser、Unix はファイル権限で保護する。

既存鍵の I/O・形式・DPAPI 読込失敗では鍵を再生成せず、復号できない暗号文も保持する。これにより一時障害中に設定を保存しても、元の鍵が再び読めるようになった後に復旧できる。鍵は同じディレクトリの一時ファイルへ書き込み・権限制限・flush を済ませてから確定し、旧鍵の移行では置換、新規生成では上書き禁止とする。同時生成時は先に確定した鍵を読むことで、唯一の鍵の破損や別プロセスによる上書きを防ぐ。旧平文の暗号化移行や新しい暗号化に失敗しても平文は書き戻さない。利用者が API キーまたは追加ヘッダーを明示的に空へ変更した場合は、その保持した暗号文も削除する。
