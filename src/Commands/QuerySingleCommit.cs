// nullable 移行未実施。1 ファイルずつ null 注釈を入れてこの 2 行を削除していく。
#nullable disable warnings
using System;
using System.Threading.Tasks;

namespace Komorebi.Commands;

/// <summary>
/// 指定SHAの単一コミットの詳細情報を取得するクラス。
/// git show を使用して、SHA、親、デコレーション、著者、コミッター、件名を取得する。
/// </summary>
public class QuerySingleCommit : Command
{
    /// <summary>
    /// コンストラクタ。指定SHAのコミット詳細を取得するコマンドを設定する。
    /// </summary>
    /// <param name="repo">リポジトリのパス</param>
    /// <param name="sha">対象コミットのSHA</param>
    public QuerySingleCommit(string repo, string sha)
    {
        WorkingDirectory = repo;
        Context = repo;
        // 改行区切りでSHA、親、デコレーション、著者名±メール、タイムスタンプ等を取得。
        // 上流 b3d10a37: ^{commit} で注釈付きタグ（MERGE_HEAD 等）をコミットへ解決する。
        Args = $"show --no-show-signature --decorate=full --format=%H%n%P%n%D%n%aN±%aE%n%at%n%cN±%cE%n%ct%n%s -s {sha}^{{commit}}";
    }

    /// <summary>
    /// コマンドを同期的に実行し、コミットモデルを返す。
    /// </summary>
    /// <returns>コミットモデル。失敗時はnull</returns>
    public Models.Commit GetResult()
    {
        var rs = ReadToEnd();
        return Parse(rs);
    }

    /// <summary>
    /// コマンドを非同期で実行し、コミットモデルを返す。
    /// </summary>
    /// <returns>コミットモデル。失敗時はnull</returns>
    public async Task<Models.Commit> GetResultAsync()
    {
        var rs = await ReadToEndAsync().ConfigureAwait(false);
        return Parse(rs);
    }

    /// <summary>
    /// コマンド結果を解析してCommitモデルを生成する。
    /// </summary>
    /// <param name="rs">コマンド実行結果</param>
    /// <returns>コミットモデル。失敗時はnull</returns>
    private static Models.Commit Parse(Result rs)
    {
        if (!rs.IsSuccess || string.IsNullOrEmpty(rs.StdOut))
            return null;

        var commit = new Models.Commit();
        var lines = rs.StdOut.Split('\n');
        if (lines.Length < 8)
            return null;

        commit.SHA = lines[0];
        if (!string.IsNullOrEmpty(lines[1]))
            commit.Parents.AddRange(lines[1].Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (!string.IsNullOrEmpty(lines[2]))
            commit.ParseDecorators(lines[2]);
        // 上流 b3d10a37: 時刻が数値でない出力は失敗として扱う（例外にしない）。
        if (!ulong.TryParse(lines[4], out var authorTime) || !ulong.TryParse(lines[6], out var committerTime))
            return null;

        commit.Author = Models.User.FindOrAdd(lines[3]);
        commit.AuthorTime = authorTime;
        commit.Committer = Models.User.FindOrAdd(lines[5]);
        commit.CommitterTime = committerTime;
        commit.Subject = lines[7];

        return commit;
    }
}
