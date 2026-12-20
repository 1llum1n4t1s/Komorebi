using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Komorebi.Commands;

/// <summary>
/// リモートリポジトリの管理操作を提供するgitコマンド。
/// git remote のサブコマンドでリモートの追加・削除・名前変更・URL設定を行う。
/// </summary>
public class Remote : Command
{
    /// <summary>
    /// Remoteコマンドを初期化する。
    /// </summary>
    /// <param name="repo">リポジトリの作業ディレクトリパス。</param>
    public Remote(string repo)
    {
        WorkingDirectory = repo;
        Context = repo;
    }

    /// <summary>
    /// 新しいリモートを追加する。
    /// git remote add を実行する。
    /// </summary>
    /// <param name="name">リモート名。</param>
    /// <param name="url">リモートURL。</param>
    /// <returns>コマンドが成功した場合はtrue。</returns>
    public async Task<bool> AddAsync(string name, string url)
    {
        // git remote add: 新しいリモートを追加する
        Args = $"remote add {name.Quoted()} {url.Quoted()}";
        return await ExecAsync();
    }

    /// <summary>
    /// リモートを削除する。
    /// git remote remove を実行する。
    /// </summary>
    /// <param name="name">削除するリモート名。</param>
    /// <returns>コマンドが成功した場合はtrue。</returns>
    public async Task<bool> DeleteAsync(string name)
    {
        // git remote remove: 指定リモートを削除する
        Args = $"remote remove {name}";
        return await ExecAsync();
    }

    /// <summary>
    /// リモートの名前を変更する。
    /// git remote rename を実行する。
    /// </summary>
    /// <param name="name">現在のリモート名。</param>
    /// <param name="to">新しいリモート名。</param>
    /// <returns>コマンドが成功した場合はtrue。</returns>
    public async Task<bool> RenameAsync(string name, string to)
    {
        // git remote rename: リモート名を変更する
        Args = $"remote rename {name.Quoted()} {to.Quoted()}";
        return await ExecAsync();
    }

    /// <summary>
    /// リモートの古い追跡ブランチを削除する。
    /// git remote prune を実行する。
    /// </summary>
    /// <param name="name">プルーニング対象のリモート名。</param>
    /// <returns>コマンドが成功した場合はtrue。</returns>
    public async Task<bool> PruneAsync(string name)
    {
        // git remote prune: リモートに存在しなくなった追跡ブランチを削除する
        Args = $"remote prune {name.Quoted()}";
        return await ExecWithSSHKeyAsync(name);
    }

    /// <summary>
    /// リモートのURLを取得する。
    /// git remote get-url を実行する。
    /// </summary>
    /// <param name="name">リモート名。</param>
    /// <param name="isPush">プッシュ用URLを取得するかどうか。</param>
    /// <returns>リモートのURL文字列。取得失敗時は空文字列。</returns>
    public async Task<string> GetURLAsync(string name, bool isPush)
    {
        // git remote get-url [--push]: リモートのフェッチ/プッシュURLを取得する
        Args = "remote get-url" + (isPush ? " --push " : " ") + name.Quoted();

        var rs = await ReadToEndAsync();
        return rs.IsSuccess ? rs.StdOut.Trim() : string.Empty;
    }

    /// <summary>
    /// リモートのURLを設定する。
    /// git remote set-url を実行する。
    /// </summary>
    /// <param name="name">リモート名。</param>
    /// <param name="url">設定するURL。</param>
    /// <param name="isPush">プッシュ用URLを設定するかどうか。</param>
    /// <returns>コマンドが成功した場合はtrue。</returns>
    public async Task<bool> SetURLAsync(string name, string url, bool isPush)
    {
        // git remote set-url [--push]: リモートのフェッチ/プッシュURLを設定する
        Args = "remote set-url" + (isPush ? " --push " : " ") + $"{name.Quoted()} {url.Quoted()}";
        return await ExecAsync();
    }

    /// <summary>
    /// リモートのプッシュ専用URLを削除してフェッチURLに戻す。
    /// git remote set-url --push --delete を実行する。
    /// </summary>
    /// <param name="name">リモート名。</param>
    /// <param name="pushUrl">削除するプッシュURL。</param>
    /// <returns>コマンドが成功した場合はtrue。</returns>
    public async Task<bool> DeletePushURLAsync(string name, string pushUrl)
    {
        // git remote set-url --push --delete: プッシュ専用URLを削除する
        // Komorebi: git は URL 引数を正規表現として扱うため、URL 内の [] 等を文字通りに照合する。
        Args = $"remote set-url --push --delete {name.Quoted()} {("^" + Regex.Escape(pushUrl) + "$").Quoted()}";
        return await ExecAsync();
    }

    /// <summary>
    /// リモートの到達可能性を確認する。
    /// git ls-remote --quiet を実行し、接続が成功すれば到達可能と判定する。
    /// 参照ゼロ件（空リポジトリ、タグのみのリポジトリ）も「接続できた」として到達可能扱いする。
    /// </summary>
    /// <param name="remote">確認するリモート名。</param>
    /// <param name="cancelToken">タイムアウト用のキャンセルトークン。</param>
    /// <returns>到達可能ならtrue、失敗・タイムアウト・認証エラーならfalse。</returns>
    public async Task<bool> CheckReachabilityAsync(string remote, CancellationToken cancelToken)
    {
        // リモート個別のSSHキー設定を反映する（git config を 1 回起動するコスト）
        await ResolveSSHKeyAsync(remote);
        return await RunLsRemoteAsync(remote, cancelToken);
    }

    /// <summary>
    /// 事前に解決済みの SSH キーを使ってリモートの到達可能性を確認する。
    /// 呼び出し側が <see cref="Config.ReadAllAsync"/> で全 remote.*.sshkey を一括取得済みの場合に使う。
    /// これにより、リモート 1 件ごとに git config プロセスを起動せずに済み、プロセス起動コストを削減する。
    /// </summary>
    /// <param name="remote">確認するリモート名。</param>
    /// <param name="preResolvedSSHKey">
    /// <see cref="Command.ResolveSSHKeyValue"/> で解決済みの SSH キーパス。空文字列はシステムデフォルト。
    /// </param>
    /// <param name="cancelToken">タイムアウト用のキャンセルトークン。</param>
    /// <returns>到達可能ならtrue、失敗・タイムアウト・認証エラーならfalse。</returns>
    public async Task<bool> CheckReachabilityAsync(string remote, string preResolvedSSHKey, CancellationToken cancelToken)
    {
        SSHKey = preResolvedSSHKey ?? string.Empty;
        return await RunLsRemoteAsync(remote, cancelToken);
    }

    /// <summary>
    /// <see cref="CheckReachabilityAsync(string, CancellationToken)"/> と
    /// <see cref="CheckReachabilityAsync(string, string, CancellationToken)"/> の共通実装部分。
    /// SSH キー解決後の ls-remote 実行と結果判定を行う。
    /// </summary>
    private async Task<bool> RunLsRemoteAsync(string remote, CancellationToken cancelToken)
    {
        // --quiet: 進捗表示を抑制。--exit-code と --heads は故意に付けない。
        //   --exit-code + --heads だと「ブランチゼロ件のリモート」が exit 2 になり、接続できているのに
        //   到達不可と誤判定されるため（新規作成直後の空リポ、タグ専用リポ等）。
        Args = $"ls-remote --quiet {remote.Quoted()}";

        // バックグラウンド確認のためエラートーストを抑制する
        RaiseError = false;
        CancellationToken = cancelToken;

        var rs = await ReadToEndAsync();
        return rs.IsSuccess;
    }

    /// <summary>
    /// リモートに指定ブランチが存在するかを確認する。
    /// git ls-remote --heads を実行し、出力の ref が refs/heads/&lt;branch&gt; と完全一致するかで判定する。
    /// </summary>
    /// <param name="remote">確認するリモート名。</param>
    /// <param name="branch">確認するブランチ名。</param>
    /// <returns>リモートにブランチが存在すればtrue。ls-remote が失敗した場合はfalse。</returns>
    public async Task<bool> HasBranchAsync(string remote, string branch)
    {
        // リモートに紐づくSSH秘密鍵パスをgit configから取得し、なければグローバル設定にフォールバック
        await ResolveSSHKeyAsync(remote);

        // git ls-remote --heads: ブランチだけを対象にする。パターンは ref 末尾へパス要素単位で一致するため、
        // タグ foo や x/foo が混ざり得る。最終判定は出力の完全一致で行う（ParseRemoteHeads）。
        var fullRef = HeadRefPrefix + branch;
        Args = $"ls-remote --heads {remote.Quoted()} {fullRef.Quoted()}";

        var rs = await ReadToEndAsync();
        return rs.IsSuccess && ParseRemoteHeads(rs.StdOut).Contains(fullRef);
    }

    /// <summary>
    /// リモートの全ブランチ（refs/heads/*）の完全な ref 名を取得する。
    /// 複数ブランチの存在確認を、リモートごとに 1 回の ls-remote へまとめるために使う。
    /// </summary>
    /// <param name="remote">確認するリモート名。</param>
    /// <returns>refs/heads/&lt;name&gt; の集合。ls-remote が失敗した場合は空集合（<see cref="HasBranchAsync"/> と同じく「存在しない」扱い）。</returns>
    public async Task<HashSet<string>> GetRemoteHeadsAsync(string remote)
    {
        await ResolveSSHKeyAsync(remote);

        Args = $"ls-remote --heads {remote.Quoted()}";

        var rs = await ReadToEndAsync();
        return rs.IsSuccess ? ParseRemoteHeads(rs.StdOut) : new HashSet<string>(StringComparer.Ordinal);
    }

    /// <summary>
    /// ブランチ名から refs/heads/ 付きの完全な ref 名を作る。
    /// </summary>
    internal static string ToHeadRef(string branch) => HeadRefPrefix + branch;

    /// <summary>
    /// git ls-remote の出力（<c>&lt;sha&gt;\t&lt;ref&gt;</c> の行）から refs/heads/ で始まる ref 名の集合を取り出す。
    /// 比較は完全一致（Ordinal）。タグ（refs/tags/）や他の ref は含めない。
    /// </summary>
    /// <param name="output">ls-remote の標準出力。</param>
    /// <returns>refs/heads/&lt;name&gt; の集合。</returns>
    internal static HashSet<string> ParseRemoteHeads(string output)
    {
        var heads = new HashSet<string>(StringComparer.Ordinal);
        if (string.IsNullOrEmpty(output))
            return heads;

        foreach (var line in output.Split('\n'))
        {
            // 第 2 列（ref 名）。ref 名に空白は含まれないので、最初の空白類より後ろを使う。
            var trimmed = line.Trim();
            var sep = trimmed.IndexOfAny(['\t', ' ']);
            if (sep < 0)
                continue;

            var refName = trimmed[(sep + 1)..].Trim();
            if (refName.StartsWith(HeadRefPrefix, StringComparison.Ordinal))
                heads.Add(refName);
        }

        return heads;
    }

    private const string HeadRefPrefix = "refs/heads/";
}
