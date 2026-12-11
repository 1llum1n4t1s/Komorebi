# AI 資格情報の保存

保存方式と復旧時の不変条件は [設計](../design/credential-storage.md) を参照する。`Service.ProtectedApiKey`・`ProtectedExtraHeaders` と source-generated JSON 経由の実際の保存・復号を `Recovery.E2E` で検証する。既存鍵の読込失敗を鍵の再生成で置き換えず、暗号化・移行失敗時に平文を保存しない。
