// nullable 移行未実施。1 ファイルずつ null 注釈を入れてこの 2 行を削除していく。
#nullable disable warnings
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Komorebi.ViewModels;

/// <summary>
/// 複数のブランチを一括削除するためのダイアログViewModel。
/// ローカルブランチとリモートブランチの両方に対応する。
/// </summary>
public class DeleteMultipleBranches : Popup
{
    /// <summary>
    /// 削除対象のブランチリスト。
    /// </summary>
    public bool Force { get; set; }
    public bool IsLocal => _isLocal;

    public List<Models.Branch> Targets
    {
        get;
    }

    /// <summary>
    /// コンストラクタ。対象リポジトリ、ブランチリスト、ローカルかどうかを指定する。
    /// </summary>
    public DeleteMultipleBranches(Repository repo, List<Models.Branch> branches, bool isLocal)
    {
        _repo = repo;
        _isLocal = isLocal;
        Targets = branches;
    }

    /// <summary>
    /// 複数ブランチの一括削除を実行する確認アクション。
    /// </summary>
    public override async Task<bool> Sure()
    {
        ProgressDescription = App.Text("Progress.DeletingMultipleBranches");

        var log = _repo.CreateLog("Delete Multiple Branches");
        Use(log);

        // Watcher ロックは git コマンド実行範囲に限定し、MarkBranchesDirtyManually は
        // ロック解除後に呼ぶ。ロック中に呼ぶと、ロック解除後に届く FS イベントが Refresh をキャンセルする。
        using (_repo.LockWatcher())
        {
            // ローカルブランチの削除（独立した操作なので並列実行）
            if (_isLocal)
            {
                List<Task> tasks = [];
                foreach (var target in Targets)
                    tasks.Add(new Commands.Branch(_repo.FullPath, target.Name)
                        .Use(log)
                        .DeleteLocalAsync(Force));
                await Task.WhenAll(tasks);
            }
            else
            {
                // リモート側の削除（ls-remote による存在確認と push --delete）は 1 件ずつ順に行う。
                // 並列にすると、認証が必要なリモートで資格情報・SSH パスフレーズの入力プロンプトが同時に
                // 複数表示され、さらにコマンドログに複数の push 出力が混在して読めなくなるため。
                // 存在確認だけはリモートごとに 1 回の ls-remote --heads にまとめ（初回の対象で取得）、
                // refs/heads/<name> の完全一致で判定する。取得に失敗したときは従来どおり「存在しない」扱い。
                Dictionary<string, HashSet<string>> remoteHeads = new(StringComparer.Ordinal);
                foreach (var target in Targets)
                {
                    if (!remoteHeads.TryGetValue(target.Remote, out var heads))
                    {
                        heads = await new Commands.Remote(_repo.FullPath).GetRemoteHeadsAsync(target.Remote);
                        remoteHeads[target.Remote] = heads;
                    }

                    var exists = heads.Contains(Commands.Remote.ToHeadRef(target.Name));
                    if (exists)
                        await new Commands.Push(_repo.FullPath, target.Remote, $"refs/heads/{target.Name}", true)
                            .Use(log)
                            .RunAsync();
                    else
                        await new Commands.Branch(_repo.FullPath, target.Name)
                            .Use(log)
                            .DeleteRemoteAsync(target.Remote);
                }
            }
        }

        log.Complete();
        _repo.MarkBranchesDirtyManually();
        return true;
    }

    private Repository _repo = null;
    private bool _isLocal = false;
}
