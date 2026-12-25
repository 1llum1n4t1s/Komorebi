// nullable 移行未実施。1 ファイルずつ null 注釈を入れてこの 2 行を削除していく。
#nullable disable warnings
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Komorebi.ViewModels;

/// <summary>
/// スタッシュ一覧ページのViewModel。
/// スタッシュの検索、選択、変更内容の表示、適用、削除、ファイルのチェックアウトなどの操作を提供する。
/// </summary>
public class StashesPage : ObservableObject, IDisposable
{
    /// <summary>
    /// 全スタッシュのリスト。
    /// </summary>
    public List<Models.Stash> Stashes
    {
        get => _stashes;
        set
        {
            if (SetProperty(ref _stashes, value))
                RefreshVisible();
        }
    }

    /// <summary>
    /// フィルタ適用後の表示対象スタッシュリスト。
    /// </summary>
    public List<Models.Stash> VisibleStashes
    {
        get => _visibleStashes;
        private set
        {
            if (SetProperty(ref _visibleStashes, value))
                SelectedStash = null;
        }
    }

    /// <summary>
    /// スタッシュメッセージの検索フィルタ。
    /// </summary>
    public string SearchFilter
    {
        get => _searchFilter;
        set
        {
            if (SetProperty(ref _searchFilter, value))
                RefreshVisible();
        }
    }

    /// <summary>
    /// 選択されたスタッシュ。選択時にバックグラウンドで変更内容を読み込む。
    /// </summary>
    public Models.Stash SelectedStash
    {
        get => _selectedStash;
        set
        {
            if (SetProperty(ref _selectedStash, value))
            {
                if (value is null)
                {
                    Changes = null;
                    _untracked.Clear();
                }
                else
                {
                    Task.Run(async () =>
                    {
                        var changes = await new Commands.CompareRevisions(_repo.FullPath, $"{value.SHA}^", value.SHA)
                            .ReadAsync()
                            .ConfigureAwait(false);

                        List<Models.Change> untracked = [];
                        if (value.Parents.Count == 3)
                        {
                            untracked = await new Commands.CompareRevisions(_repo.FullPath, Models.Commit.EmptyTreeSHA1, value.Parents[2])
                                .ReadAsync()
                                .ConfigureAwait(false);

                            var needSort = changes.Count > 0 && untracked.Count > 0;
                            changes.AddRange(untracked);
                            if (needSort)
                                changes.Sort((l, r) => Models.NumericSort.Compare(l.Path, r.Path));
                        }

                        Dispatcher.UIThread.Post(() =>
                        {
                            if (value.SHA.Equals(_selectedStash?.SHA ?? string.Empty, StringComparison.Ordinal))
                            {
                                _untracked = untracked;
                                Changes = changes;
                            }
                        });
                    });
                }
            }
        }
    }

    /// <summary>
    /// 選択されたスタッシュの変更ファイルリスト。
    /// </summary>
    public List<Models.Change> Changes
    {
        get => _changes;
        private set
        {
            if (SetProperty(ref _changes, value))
                SelectedChanges = value is { Count: > 0 } ? [value[0]] : [];
        }
    }

    /// <summary>
    /// 選択された変更ファイルリスト。1件選択時に差分コンテキストを作成する。
    /// </summary>
    public List<Models.Change> SelectedChanges
    {
        get => _selectedChanges;
        set
        {
            if (SetProperty(ref _selectedChanges, value))
            {
                if (value is not { Count: 1 } || value is ChangeSelection { IsSingleFolder: true })
                    DiffContext = null;
                else if (_untracked.Contains(value[0]))
                    DiffContext = new DiffContext(_repo.FullPath, new Models.DiffOption(Models.Commit.EmptyTreeSHA1, _selectedStash.Parents[2], value[0]), _diffContext);
                else
                    DiffContext = new DiffContext(_repo.FullPath, new Models.DiffOption(_selectedStash.Parents[0], _selectedStash.SHA, value[0]), _diffContext);
            }
        }
    }

    /// <summary>
    /// 差分表示コンテキスト。
    /// </summary>
    public DiffContext DiffContext
    {
        get => _diffContext;
        private set => SetProperty(ref _diffContext, value);
    }

    /// <summary>
    /// コンストラクタ。対象リポジトリを設定する。
    /// </summary>
    public StashesPage(Repository repo)
    {
        _repo = repo;
    }

    /// <summary>
    /// リソースを解放する。
    /// </summary>
    public void Dispose()
    {
        _stashes?.Clear();
        _changes?.Clear();
        _selectedChanges?.Clear();
        _untracked.Clear();

        // Repository は `_stashesPage = null` を行わない方針なので、
        // ここで `_repo = null` を行うと非対称になる。両方とも参照を維持し GC に任せる。
        _selectedStash = null;
        _diffContext = null;
    }

    /// <summary>
    /// 検索フィルタをクリアして全スタッシュを表示する。
    /// </summary>
    public void ClearSearchFilter()
    {
        SearchFilter = string.Empty;
    }

    /// <summary>
    /// 相対パスをリポジトリルートからの絶対パスに変換する。
    /// </summary>
    public string GetAbsPath(string path)
    {
        return Native.OS.GetAbsPath(_repo.FullPath, path);
    }

    /// <summary>
    /// スタッシュを適用するダイアログを表示する。
    /// </summary>
    public void Apply(Models.Stash stash)
    {
        if (_repo.CanCreatePopup())
            _repo.ShowPopup(new ApplyStash(_repo, stash));
    }

    /// <summary>
    /// スタッシュから新しいブランチをチェックアウトするダイアログを表示する。
    /// </summary>
    public void CheckoutBranch(Models.Stash stash)
    {
        if (_repo.CanCreatePopup())
            _repo.ShowPopup(new CheckoutBranchFromStash(_repo, stash));
    }

    /// <summary>
    /// スタッシュを削除するダイアログを表示する。
    /// </summary>
    public void Drop(Models.Stash stash)
    {
        if (_repo.CanCreatePopup())
            _repo.ShowPopup(new DropStash(_repo, stash));
    }

    /// <summary>
    /// スタッシュの変更内容をパッチファイルとして保存する。
    /// </summary>
    public async Task SaveStashAsPatchAsync(Models.Stash stash, string saveTo)
    {
        List<Models.DiffOption> opts = [];
        var changes = await new Commands.CompareRevisions(_repo.FullPath, $"{stash.SHA}^", stash.SHA)
            .ReadAsync()
            .ConfigureAwait(false);

        foreach (var c in changes)
            opts.Add(new Models.DiffOption(stash.Parents[0], stash.SHA, c));

        if (stash.Parents.Count == 3)
        {
            var untracked = await new Commands.CompareRevisions(_repo.FullPath, Models.Commit.EmptyTreeSHA1, stash.Parents[2])
                .ReadAsync()
                .ConfigureAwait(false);

            foreach (var c in untracked)
                opts.Add(new Models.DiffOption(Models.Commit.EmptyTreeSHA1, stash.Parents[2], c));

            changes.AddRange(untracked);
        }

        var succ = await Commands.SaveChangesAsPatch.ProcessStashChangesAsync(_repo.FullPath, opts, saveTo);
        if (succ)
            App.SendNotification(_repo.FullPath, App.Text("SaveAsPatchSuccess"));
    }

    /// <summary>
    /// 外部差分ツールで変更ファイルを開く。
    /// </summary>
    public void OpenChangeWithExternalDiffTool(Models.Change change)
    {
        Models.DiffOption opt;
        if (_untracked.Contains(change))
            opt = new Models.DiffOption(Models.Commit.EmptyTreeSHA1, _selectedStash.Parents[2], change);
        else
            opt = new Models.DiffOption(_selectedStash.Parents[0], _selectedStash.SHA, change);

        new Commands.DiffTool(_repo.FullPath, opt).Open();
    }

    /// <summary>
    /// スタッシュ内のファイルをワークツリーにチェックアウトする。
    /// 未追跡、追加、変更の各種別に応じて適切な親コミットからチェックアウトする。
    /// </summary>
    public async Task CheckoutFilesAsync(List<Models.Change> changes)
    {
        List<string> untracked = [];
        List<string> added = [];
        List<string> modified = [];

        foreach (var c in changes)
        {
            if (_untracked.Contains(c) && _selectedStash.Parents.Count == 3)
                untracked.Add(c.Path);
            else if (c.Index == Models.ChangeState.Added && _selectedStash.Parents.Count > 1)
                added.Add(c.Path);
            else
                modified.Add(c.Path);
        }

        var log = _repo.CreateLog($"Reset File to '{_selectedStash.Name}'");

        if (untracked.Count > 0)
            await new Commands.Checkout(_repo.FullPath)
                .Use(log)
                .MultipleFilesWithRevisionAsync(untracked, _selectedStash.Parents[2]);

        if (added.Count > 0)
            await new Commands.Checkout(_repo.FullPath)
                .Use(log)
                .MultipleFilesWithRevisionAsync(added, _selectedStash.Parents[1]);

        if (modified.Count > 0)
            await new Commands.Checkout(_repo.FullPath)
                .Use(log)
                .MultipleFilesWithRevisionAsync(modified, _selectedStash.SHA);

        log.Complete();
    }

    /// <summary>
    /// 選択されたスタッシュ内の変更をパッチとして適用する。
    /// </summary>
    public async Task ApplySelectedChanges(List<Models.Change> changes)
    {
        if (_selectedStash is null)
            return;

        List<Models.DiffOption> opts = [];
        foreach (var c in changes)
        {
            if (_untracked.Contains(c) && _selectedStash.Parents.Count == 3)
                opts.Add(new Models.DiffOption(Models.Commit.EmptyTreeSHA1, _selectedStash.Parents[2], c));
            else
                opts.Add(new Models.DiffOption(_selectedStash.Parents[0], _selectedStash.SHA, c));
        }

        using var temp = new TempFileScope();
        var succ = await Commands.SaveChangesAsPatch.ProcessStashChangesAsync(_repo.FullPath, opts, temp.Path);
        if (!succ)
            return;

        var log = _repo.CreateLog($"Apply changes from '{_selectedStash.Name}'");
        await new Commands.Apply(_repo.FullPath, temp.Path, true, string.Empty, string.Empty)
            .Use(log)
            .ExecAsync();

        log.Complete();
    }

    /// <summary>
    /// 検索フィルタに基づいて表示対象のスタッシュリストを更新する。
    /// </summary>
    private void RefreshVisible()
    {
        var filter = _searchFilter?.Trim();
        if (string.IsNullOrEmpty(filter))
        {
            VisibleStashes = _stashes;
        }
        else
        {
            List<Models.Stash> visible = [];
            foreach (var s in _stashes)
            {
                if (s.Message.Contains(filter, StringComparison.OrdinalIgnoreCase))
                    visible.Add(s);
            }

            VisibleStashes = visible;
        }
    }

    private Repository _repo = null;
    private List<Models.Stash> _stashes = [];
    private List<Models.Stash> _visibleStashes = [];
    private string _searchFilter = string.Empty;
    private Models.Stash _selectedStash = null;
    private List<Models.Change> _changes = null;
    private List<Models.Change> _untracked = [];
    private List<Models.Change> _selectedChanges = [];
    private DiffContext _diffContext = null;
}
