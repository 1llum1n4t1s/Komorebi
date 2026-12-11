# クローンの復旧と認証境界

`ViewModels.Clone.Sure()` は宛先を確定し、単一の中断可能な操作内で `Commands.Clone.CloneAsync()` にクローン・再帰的サブモジュール初期化・長いパス復旧を委譲する。失敗または中断時にはリポジトリの登録・表示へ進まない。

Windows の `Filename too long` に限り、実行前に宛先が未使用で、取得済みの `.git` があり、中断されていなければ、一度だけ復旧する。Git for Windows が起動初期に longpaths をキャッシュするため、`core.longpaths=true` をグローバル設定へ保存した上で、コマンドにも `-c core.longpaths=true` を渡す。親 checkout の失敗は `reset --hard HEAD`、サブモジュールの失敗は `submodule update --init --recursive --checkout --force` で取得済みの内容を再展開する。再 clone と既存の非空宛先への破壊的な復旧は行わない。通常成功・無関係なエラー・中断では設定を変更しない。

独立したサブモジュール更新では、親リモート専用の `SSHKey` と CodeCommit の credential helper 抑止を一時的に解除する。別ホストに親の認証設定を持ち出さず、親プロセスの環境とホスト別設定を利用する。コマンドの引数・作業ディレクトリ・認証指定は処理後に復元する。
