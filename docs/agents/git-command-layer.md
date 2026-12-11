# Git コマンド層・SSH・リモート

### Git Command Layer

Git CLI の共通処理は [Command.cs](../../src/Commands/Command.cs) を変更時に読む。コマンドは操作ごとに生成し、実行状態を持つ同じインスタンスを並行実行しない。`ErrorMessage` は直近の `ExecAsync()` の秘密値除去済みエラーで、再実行ごとにリセットされる。SSH 実行・git 相対パス・`--name-status` には既存の `ExecWithSSHKeyAsync`・`ResolveGitRelativePath`・`ParseNameStatusLine` を使う。
### SSH Key Management
SSH 鍵の選択・走査を変更するときは [SSHKeyInfo.cs](../../src/Models/SSHKeyInfo.cs) と [SSHKeyPicker.axaml](../../src/Views/SSHKeyPicker.axaml) を読む。None（global）・Key・CustomKey・Browse を維持する。

**3-tier fallback strategy** (in `Command.ResolveSSHKeyValue` — pure function):
1. Per-remote setting (`git config remote.<name>.sshkey`)
2. Global SSH key (`Preferences.Instance.GlobalSSHKey`)
3. ssh-agent / `~/.ssh/config` (when both are empty)

**Legacy `__NONE__` sentinel**: 旧バージョンで書き込まれた `__NONE__` は「グローバルフォールバックを明示的にスキップ」として読み取り時に尊重する。新 UI からは書き込まず、読み取り専用の凍結レガシーとして `LegacySSHKeyOptOutSentinel` 定数で管理する。

`GIT_SSH_COMMAND` は `Command.CreateGitStartInfo` の OS 別 quoting を維持する。有効な明示鍵を使う場合、Unix は POSIX single quote と `-F /dev/null`、Windows は double quote と `-F NUL` を使う。鍵が未指定または無効なら親の `GIT_SSH_COMMAND` を尊重し、なければ SSH の既定設定を使う。git CLI path 用 `.Quoted()` を SSH に流用しない。

### AWS CodeCommit Support

CodeCommit の HTTPS・SSH・GRC URL を維持する。変更時は [Remote.cs](../../src/Models/Remote.cs) の各解析関数と AWS Console URL への変換を確認する。CodeCommit では `RemoteProtocolSwitcher` を表示しない。
### Remote Configuration
`RepositoryConfigure` (VM + View) provides a unified dialog for managing remotes, including fetch/push URL editing, per-remote SSH key selection, and per-remote push prohibition. Push prohibition uses `git remote set-url --push <name> no_push` to set an invalid push URL. `SelectedRemotePushDisabled` detects only `no_push`; a custom push URL different from the fetch URL is valid and must survive unrelated edits.

### Adding a New Git Command
1. Create `src/Commands/MyCommand.cs` inheriting `Command`
2. Set `WorkingDirectory`, `Context`, and `Args` in the constructor
3. For short commands: call `ReadToEnd()` or `ReadToEndAsync()` and parse stdout
4. For long-running commands (fetch/push/pull): call `ExecAsync()` which streams output
5. For SSH-authenticated remotes: use `ExecWithSSHKeyAsync(remote)` instead of direct `ExecAsync()`
6. For `--name-status` output: use `ParseNameStatusLine(line)` instead of writing custom regex

中断可能な Popup の処理では `BeginCancellableOperation()` を `using` で保持し、その `Token` をコマンドの `CancellationToken` へ渡す。中断後は成功時の後続処理へ進めず、プロセス終了は共通の `Native.CommandCancellation` 経路に委ねる。変更時は `CommandCancellationTests` と `ReadToEndCancellationTests` を検証する。
