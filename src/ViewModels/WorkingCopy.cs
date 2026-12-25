// nullable 移行未実施。1 ファイルずつ null 注釈を入れてこの 2 行を削除していく。
#nullable disable warnings
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Komorebi.ViewModels;

/// <summary>
/// ワーキングコピー（作業ディレクトリ）のViewModel。
/// ステージング、アンステージング、コミット、コンフリクト解決、マージ操作を管理する。
/// </summary>
public class WorkingCopy : ObservableObject, IDisposable
{
    /// <summary>検索条件に一致した変更数と全変更数。</summary>
    public string UnstagedCountInfo => _visibleUnstaged.Count == _unstaged.Count ? $"({_unstaged.Count})" : $"({_visibleUnstaged.Count}/{_unstaged.Count})";

    /// <summary>検索条件に一致したステージ済み変更数と全変更数。</summary>
    public string StagedCountInfo => _visibleStaged.Count == _staged.Count ? $"({_staged.Count})" : $"({_visibleStaged.Count}/{_staged.Count})";

    /// <summary>
    /// 対応するリポジトリViewModel。
    /// </summary>
    public Repository Repository
    {
        get => _repo;
    }

    /// <summary>
    /// 未追跡ファイルを変更一覧に含めるかどうか。
    /// </summary>
    public bool IncludeUntracked
    {
        get => _repo.IncludeUntracked;
        set
        {
            if (_repo.IncludeUntracked != value)
            {
                _repo.IncludeUntracked = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>
    /// リモートが存在するかどうか。
    /// </summary>
    public bool HasRemotes
    {
        get => _hasRemotes;
        set => SetProperty(ref _hasRemotes, value);
    }

    /// <summary>
    /// 未解決のコンフリクトが存在するかどうか。
    /// </summary>
    public bool HasUnsolvedConflicts
    {
        get => _hasUnsolvedConflicts;
        set => SetProperty(ref _hasUnsolvedConflicts, value);
    }

    /// <summary>
    /// 進行中の操作コンテキスト（チェリーピック、リベース、リバート、マージ）。
    /// </summary>
    public InProgressContext InProgressContext
    {
        get => _inProgressContext;
        private set => SetProperty(ref _inProgressContext, value);
    }

    /// <summary>
    /// ステージング操作が実行中かどうか。
    /// </summary>
    public bool IsStaging
    {
        get => _isStaging;
        private set => SetProperty(ref _isStaging, value);
    }

    /// <summary>
    /// アンステージング操作が実行中かどうか。
    /// </summary>
    public bool IsUnstaging
    {
        get => _isUnstaging;
        private set => SetProperty(ref _isUnstaging, value);
    }

    /// <summary>
    /// コミット操作が実行中かどうか。
    /// </summary>
    public bool IsCommitting
    {
        get => _isCommitting;
        private set => SetProperty(ref _isCommitting, value);
    }

    /// <summary>
    /// Signed-off-byをコミットに付加するかどうか。
    /// </summary>
    public bool EnableSignOff
    {
        get => _repo.UIStates.EnableSignOffForCommit;
        set => _repo.UIStates.EnableSignOffForCommit = value;
    }

    /// <summary>
    /// pre-commitフックの検証をスキップするかどうか（--no-verify）。
    /// </summary>
    public bool NoVerifyOnCommit
    {
        get => _repo.UIStates.NoVerifyOnCommit;
        set => _repo.UIStates.NoVerifyOnCommit = value;
    }

    /// <summary>
    /// 直前のコミットを修正（amend）するかどうか。
    /// 有効化時にHEADのコミットメッセージを読み込み、無効化時にメッセージをクリアする。
    /// </summary>
    public bool UseAmend
    {
        get => _useAmend;
        set
        {
            if (SetProperty(ref _useAmend, value))
            {
                if (value)
                {
                    // amend有効化: HEADコミットのメッセージを取得
                    var currentBranch = _repo.CurrentBranch;
                    if (currentBranch is null)
                    {
                        App.RaiseException(_repo.FullPath, App.Text("Error.NoCommitsToAmend"));
                        _useAmend = false;
                        OnPropertyChanged();
                        return;
                    }

                    CommitMessage = new Commands.QueryCommitFullMessage(_repo.FullPath, currentBranch.Head).GetResult();
                }
                else
                {
                    // amend無効化: メッセージと作者リセットをクリア
                    CommitMessage = string.Empty;
                    ResetAuthor = false;
                }

                // ステージング状態の再計算は amend 切替時に HEAD 取得 + 差分照会の git を発行する。
                // 大規模リポでは数秒かかり得るため、UI スレッドをブロックせず Task.Run で実行する。
                var snapshot = _cached;
                Task.Run(() =>
                {
                    var staged = GetStagedChanges(snapshot);
                    Dispatcher.UIThread.Post(() =>
                    {
                        Staged = staged;
                        VisibleStaged = GetVisibleChanges(_staged);
                        SelectedStaged = [];
                    });
                });
            }
        }
    }

    /// <summary>
    /// amend時にコミット作者をリセットするかどうか（--reset-author）。
    /// </summary>
    public bool ResetAuthor
    {
        get => _resetAuthor;
        set => SetProperty(ref _resetAuthor, value);
    }

    /// <summary>
    /// 変更ファイルの表示フィルタ文字列。変更時にフィルタ結果を再計算する。
    /// </summary>
    public string Filter
    {
        get => _filter;
        set
        {
            if (SetProperty(ref _filter, value))
            {
                if (_isLoadingData)
                    return;

                // フィルタに基づいて表示対象を再計算
                VisibleUnstaged = GetVisibleChanges(_unstaged);
                VisibleStaged = GetVisibleChanges(_staged);
                SelectedUnstaged = [];
            }
        }
    }

    /// <summary>
    /// アンステージド（未ステージ）の変更リスト。
    /// </summary>
    public List<Models.Change> Unstaged
    {
        get => _unstaged;
        private set
        {
            if (SetProperty(ref _unstaged, value))
                OnPropertyChanged(nameof(UnstagedCountInfo));
        }
    }

    /// <summary>
    /// フィルタ適用後の表示用アンステージド変更リスト。
    /// </summary>
    public List<Models.Change> VisibleUnstaged
    {
        get => _visibleUnstaged;
        private set
        {
            if (SetProperty(ref _visibleUnstaged, value))
                OnPropertyChanged(nameof(UnstagedCountInfo));
        }
    }

    /// <summary>
    /// ステージド（ステージ済み）の変更リスト。
    /// </summary>
    public List<Models.Change> Staged
    {
        get => _staged;
        private set
        {
            if (SetProperty(ref _staged, value))
                OnPropertyChanged(nameof(StagedCountInfo));
        }
    }

    /// <summary>
    /// フィルタ適用後の表示用ステージド変更リスト。
    /// </summary>
    public List<Models.Change> VisibleStaged
    {
        get => _visibleStaged;
        private set
        {
            if (SetProperty(ref _visibleStaged, value))
                OnPropertyChanged(nameof(StagedCountInfo));
        }
    }

    /// <summary>
    /// 選択されたアンステージド変更リスト。
    /// 選択変更時に対応する差分詳細を更新する。ステージド側の選択はクリアされる。
    /// </summary>
    public List<Models.Change> SelectedUnstaged
    {
        get => _selectedUnstaged;
        set
        {
            if (SetProperty(ref _selectedUnstaged, value))
            {
                if (value is null || value.Count == 0)
                {
                    if (_selectedStaged is null || _selectedStaged.Count == 0)
                        SetDetail(null, true);
                }
                else
                {
                    // アンステージド選択時はステージド側の選択をクリア
                    if (_selectedStaged is { Count: > 0 })
                        SelectedStaged = [];

                    if (value.Count == 1 && value is not ChangeSelection { IsSingleFolder: true })
                        SetDetail(value[0], true);
                    else
                        SetDetail(null, true);
                }
            }
        }
    }

    /// <summary>
    /// 選択されたステージド変更リスト。
    /// 選択変更時に対応する差分詳細を更新する。アンステージド側の選択はクリアされる。
    /// </summary>
    public List<Models.Change> SelectedStaged
    {
        get => _selectedStaged;
        set
        {
            if (SetProperty(ref _selectedStaged, value))
            {
                if (value is null || value.Count == 0)
                {
                    if (_selectedUnstaged is null || _selectedUnstaged.Count == 0)
                        SetDetail(null, false);
                }
                else
                {
                    // ステージド選択時はアンステージド側の選択をクリア
                    if (_selectedUnstaged is { Count: > 0 })
                        SelectedUnstaged = [];

                    if (value.Count == 1 && value is not ChangeSelection { IsSingleFolder: true })
                        SetDetail(value[0], false);
                    else
                        SetDetail(null, false);
                }
            }
        }
    }

    /// <summary>
    /// 選択された変更の詳細コンテキスト（差分ビューまたはコンフリクトビュー）。
    /// </summary>
    public object DetailContext
    {
        get => _detailContext;
        private set => SetProperty(ref _detailContext, value);
    }

    /// <summary>
    /// コミットメッセージ。
    /// </summary>
    public string CommitMessage
    {
        get => _commitMessage;
        set => SetProperty(ref _commitMessage, value);
    }

    /// <summary>
    /// コンストラクタ。リポジトリViewModelを設定する。
    /// </summary>
    public WorkingCopy(Repository repo)
    {
        _repo = repo;
    }

    /// <summary>
    /// リソースを解放する。進行中のマージメッセージがあればファイルに保存する。
    /// </summary>
    public void Dispose()
    {
        // 進行中の操作がある場合、コミットメッセージをMERGE_MSGに保存。
        // git am は MERGE_MSG を使わず（rebase-apply/final-commit を使う）、完了後も消さないため、
        // 書くと次の無関係なコミットに古い本文が読み込まれる。am 中は保存しない（実 Git で確認済み）。
        if (_inProgressContext is not null and not AmInProgress && !string.IsNullOrEmpty(_commitMessage))
            File.WriteAllText(Path.Combine(_repo.GitDir, "MERGE_MSG"), _commitMessage);

        // Repository は `_workingCopy = null` を行わない方針なので、
        // ここで `_repo = null` を行うと非対称になる。両方とも参照を維持し GC に任せる。
        _inProgressContext = null;

        // 全コレクションをクリアしてUI通知を発行
        _selectedUnstaged.Clear();
        OnPropertyChanged(nameof(SelectedUnstaged));

        _selectedStaged.Clear();
        OnPropertyChanged(nameof(SelectedStaged));

        _visibleUnstaged.Clear();
        OnPropertyChanged(nameof(VisibleUnstaged));

        _visibleStaged.Clear();
        OnPropertyChanged(nameof(VisibleStaged));

        _unstaged.Clear();
        OnPropertyChanged(nameof(Unstaged));

        _staged.Clear();
        OnPropertyChanged(nameof(Staged));

        _detailContext = null;
        _commitMessage = string.Empty;
    }

    /// <summary>
    /// 変更データを設定し、ステージド/アンステージドリストを更新する。
    /// 変更がない場合は選択の再描画のみ行う。変更がある場合は前回の選択状態を可能な限り復元する。
    /// </summary>
    public void SetData(List<Models.Change> changes, CancellationToken cancellationToken)
    {
        // upstream f7a4e66c: amend の比較元が変わる場合は既存の完全更新経路で再取得する。
        if (!_useAmend && !IsChanged(_cached, changes))
        {
            // 変更なし: 選択の差分詳細のみリフレッシュ
            // 進行中操作の判定（コンストラクタが git を起動する）は UI スレッドの外で行う。
            if (cancellationToken.IsCancellationRequested)
                return;

            var unchangedInProgress = DetectInProgressContext();

            Dispatcher.UIThread.Invoke(() =>
            {
                if (cancellationToken.IsCancellationRequested)
                    return;

                HasUnsolvedConflicts = _cached.Find(x => x.IsConflicted) is not null;
                ApplyInProgressState(unchangedInProgress);
                UpdateDetail();
            });

            return;
        }

        // 前回の選択状態を記憶
        HashSet<string> lastSelectedUnstaged = [];
        HashSet<string> lastSelectedStaged = [];
        if (_selectedUnstaged is { Count: > 0 })
        {
            foreach (var c in _selectedUnstaged)
                lastSelectedUnstaged.Add(c.Path);
        }
        else if (_selectedStaged is { Count: > 0 })
        {
            foreach (var c in _selectedStaged)
                lastSelectedStaged.Add(c.Path);
        }

        // アンステージド変更を抽出
        List<Models.Change> unstaged = [];
        var hasConflict = false;
        foreach (var c in changes)
        {
            if (c.WorkTree != Models.ChangeState.None)
            {
                unstaged.Add(c);
                hasConflict |= c.IsConflicted;
            }
        }

        if (hasConflict)
        {
            // コンフリクトファイルを先頭にソート
            unstaged.Sort((a, b) =>
            {
                if (a.IsConflicted != b.IsConflicted)
                    return a.IsConflicted ? -1 : 1;
                return Models.NumericSort.Compare(a.Path, b.Path);
            });
        }

        // フィルタ適用と前回の選択を復元
        var visibleUnstaged = GetVisibleChanges(unstaged);
        List<Models.Change> selectedUnstaged = [];
        foreach (var c in visibleUnstaged)
        {
            if (lastSelectedUnstaged.Contains(c.Path))
                selectedUnstaged.Add(c);
        }

        var staged = GetStagedChanges(changes);

        var visibleStaged = GetVisibleChanges(staged);
        List<Models.Change> selectedStaged = [];
        foreach (var c in visibleStaged)
        {
            if (lastSelectedStaged.Contains(c.Path))
                selectedStaged.Add(c);
        }

        // 何も選択されていないがコンフリクトがある場合、最初のコンフリクトを自動選択
        if (selectedUnstaged.Count == 0 && selectedStaged.Count == 0 && hasConflict)
        {
            // hasConflict は全 unstaged から立てるが、探索対象はフィルタ適用後なので
            // 「コンフリクトはあるが今の絞り込みでは見えない」場合に null が返る。
            // null を選択リストへ入れると ChangeCollectionView 側の走査で NRE になるため弾く。
            var firstConflict = Preferences.Instance.UnstagedChangeViewMode == Models.ChangeViewMode.Tree
                ? FindFirstConflictInTree(ChangeTreeNode.Build(visibleUnstaged, [], Preferences.Instance.EnableCompactFoldersInChangesTree))
                : visibleUnstaged.Find(x => x.IsConflicted);
            if (firstConflict is not null)
                selectedUnstaged.Add(firstConflict);
        }

        // 進行中操作の判定（コンストラクタが git を起動する）は UI スレッドの外で行う。
        if (cancellationToken.IsCancellationRequested)
            return;

        var detectedInProgress = DetectInProgressContext();

        // UIスレッドでプロパティを一括更新
        Dispatcher.UIThread.Invoke(() =>
        {
            if (cancellationToken.IsCancellationRequested)
                return;

            _isLoadingData = true;
            _cached = changes;
            HasUnsolvedConflicts = hasConflict;
            VisibleUnstaged = visibleUnstaged;
            VisibleStaged = visibleStaged;
            Unstaged = unstaged;
            Staged = staged;
            SelectedUnstaged = selectedUnstaged;
            SelectedStaged = selectedStaged;
            _isLoadingData = false;

            ApplyInProgressState(detectedInProgress);
            UpdateDetail();
        });
    }

    /// <summary>
    /// 変更をステージングする。コンフリクトが未解決の変更はスキップされる。
    /// </summary>
    /// <returns>対象の <c>git add</c> が成功した場合はtrue。</returns>
    public async Task<bool> StageChangesAsync(List<Models.Change> changes, Models.Change next, bool markDirty = true)
    {
        var canStaged = await GetCanStageChangesAsync(changes);
        var count = canStaged.Count;
        if (count == 0)
            return false;

        IsStaging = true;

        // パスリストを一時ファイルに書き出してgit addを実行。
        // LockWatcher はコマンド実行中だけ保持する（ブロック構文）。MarkWorkingCopyDirtyManually を
        // ロック保持中に呼ぶと FSW イベントの重複処理で UI 更新が消失することがある（Discard.cs 同パターン）。
        var log = _repo.CreateLog("Stage");
        try
        {
            using var temp = new TempFileScope();
            await temp.WriteNullTerminatedPathsAsync(canStaged.Select(c => c.Path));

            bool succ;
            using (_repo.LockWatcher())
                succ = await new Commands.Add(_repo.FullPath, temp.Path).Use(log).ExecAsync();

            // Komorebi 独自修正: 失敗を呼び出し元へ返す。失敗時も一部だけステージされている
            // 可能性があるため、表示は再取得する。
            // 上流 93b5ac25: 選択を次のファイルへ進めるのは成功時だけ（失敗時は選択を保つ）。
            if (succ)
                _selectedUnstaged = next is not null ? [next] : [];

            if (markDirty)
                _repo.MarkWorkingCopyDirtyManually();

            return succ;
        }
        finally
        {
            log.Complete();
            IsStaging = false;
        }
    }

    /// <summary>
    /// 変更をアンステージングする。amend中はupdate-index、通常時はgit resetを使用する。
    /// </summary>
    public async Task UnstageChangesAsync(List<Models.Change> changes, Models.Change next)
    {
        var count = changes.Count;
        if (count == 0)
            return;

        IsUnstaging = true;

        // LockWatcher はコマンド実行中だけ保持する（ブロック構文）。
        // MarkWorkingCopyDirtyManually はロック解除後に呼ぶ（Discard.cs パターン準拠）。
        var log = _repo.CreateLog("Unstage");
        var succ = false;
        if (_useAmend)
        {
            // amend中はupdate-indexコマンドを使用
            log.AppendLine("$ git update-index --index-info ");
            using (_repo.LockWatcher())
                succ = await new Commands.UpdateIndexInfo(_repo.FullPath, changes).ExecAsync();
        }
        else
        {
            // リネームされたファイルは元のパスも含める
            using var temp = new TempFileScope();
            List<string> paths = [];
            foreach (var c in changes)
            {
                paths.Add(c.Path);
                if (c.Index == Models.ChangeState.Renamed)
                    paths.Add(c.OriginalPath);
            }
            await temp.WriteNullTerminatedPathsAsync(paths);

            using (_repo.LockWatcher())
                succ = await new Commands.Reset(_repo.FullPath, temp.Path).Use(log).ExecAsync();
        }
        log.Complete();

        // 上流 93b5ac25: 選択を次のファイルへ進めるのは成功時だけ。
        if (succ)
            _selectedStaged = next is not null ? [next] : [];

        _repo.MarkWorkingCopyDirtyManually();
        IsUnstaging = false;
    }

    /// <summary>
    /// 変更をパッチファイルとして保存する。
    /// </summary>
    public async Task SaveChangesToPatchAsync(List<Models.Change> changes, bool isUnstaged, string saveTo)
    {
        var succ = await Commands.SaveChangesAsPatch.ProcessLocalChangesAsync(_repo.FullPath, changes, isUnstaged, saveTo);
        if (succ)
            App.SendNotification(_repo.FullPath, App.Text("SaveAsPatchSuccess"));
    }

    /// <summary>
    /// 変更を破棄するダイアログを表示する。
    /// </summary>
    public void Discard(List<Models.Change> changes, Models.Change next = null)
    {
        if (_repo.CanCreatePopup())
            _repo.ShowPopup(new Discard(_repo, changes, () => SelectedUnstaged = next is null ? [] : [next]));
    }

    /// <summary>
    /// 変更フィルタをクリアする。
    /// </summary>
    public void ClearFilter()
    {
        Filter = string.Empty;
    }

    /// <summary>
    /// コンフリクトを「相手側（theirs）」で解決する。
    /// 削除コンフリクトはファイルを削除し、その他はcheckout --theirsで解決する。
    /// </summary>
    public Task UseTheirsAsync(List<Models.Change> changes) => ResolveConflictsBySideAsync(changes, useTheirs: true);

    /// <summary>
    /// コンフリクトを「自分側（mine/ours）」で解決する。
    /// 削除コンフリクトはファイルを削除し、その他はcheckout --oursで解決する。
    /// </summary>
    public Task UseMineAsync(List<Models.Change> changes) => ResolveConflictsBySideAsync(changes, useTheirs: false);

    /// <summary>
    /// コンフリクトを指定側（theirs/mine）で解決する共通ヘルパー。
    /// 削除系コンフリクトはファイルを直接削除し、その他はcheckoutで解決後、ステージングする。
    /// </summary>
    private async Task ResolveConflictsBySideAsync(List<Models.Change> changes, bool useTheirs)
    {
        List<string> files = [];
        List<string> needStage = [];
        var logName = useTheirs ? "Use Theirs" : "Use Mine";
        var log = _repo.CreateLog(logName);

        // ロック保持中に MarkWorkingCopyDirtyManually を呼ぶと FSW バッファイベントが解除後に
        // 再 _updateWC をセットして RefreshWorkingCopyChanges のキャンセルを引き起こすため、
        // git コマンド実行のみブロックスコープでロックし、Mark 呼び出しはロック外に出す。
        using (_repo.LockWatcher())
        {
            // useTheirs: 「相手側が削除」= DeletedByThem / AddedByUs を削除対象にする
            // useMine:   「自分側が削除」= DeletedByUs / AddedByThem を削除対象にする
            foreach (var change in changes)
            {
                if (!change.IsConflicted)
                    continue;

                var shouldDelete = change.ConflictReason is Models.ConflictReason.BothDeleted
                    || (useTheirs
                        ? change.ConflictReason is Models.ConflictReason.DeletedByThem or Models.ConflictReason.AddedByUs
                        : change.ConflictReason is Models.ConflictReason.DeletedByUs or Models.ConflictReason.AddedByThem);

                if (shouldDelete)
                {
                    var fullpath = Path.Combine(_repo.FullPath, change.Path);
                    if (File.Exists(fullpath))
                        File.Delete(fullpath);

                    needStage.Add(change.Path);
                }
                else
                {
                    files.Add(change.Path);
                }
            }

            if (files.Count > 0)
            {
                var checkout = new Commands.Checkout(_repo.FullPath).Use(log);
                var succ = useTheirs
                    ? await checkout.UseTheirsAsync(files)
                    : await checkout.UseMineAsync(files);
                if (succ)
                    needStage.AddRange(files);
            }

            // 解決したファイルをステージング
            if (needStage.Count > 0)
            {
                using var temp = new TempFileScope();
                await temp.WriteNullTerminatedPathsAsync(needStage);
                await new Commands.Add(_repo.FullPath, temp.Path).Use(log).ExecAsync();
            }

            log.Complete();
        }

        _repo.MarkWorkingCopyDirtyManually();
    }

    /// <summary>
    /// 外部マージツールでコンフリクトを解決する。
    /// </summary>
    public async Task<bool> UseExternalMergeToolAsync(Models.Change change)
    {
        return await new Commands.MergeTool(_repo.FullPath, change?.Path).OpenAsync();
    }

    /// <summary>
    /// 外部差分ツールで変更を表示する。
    /// </summary>
    public void UseExternalDiffTool(Models.Change change, bool isUnstaged)
    {
        new Commands.DiffTool(_repo.FullPath, new Models.DiffOption(change, isUnstaged)).Open();
    }

    /// <summary>
    /// 進行中のマージ/リベース/チェリーピック/リバートを続行する。
    /// コミットメッセージがあればMERGE_MSGに保存してから続行する。
    /// </summary>
    public async Task ContinueMergeAsync()
    {
        if (_inProgressContext is not null)
        {
            using var lockWatcher = _repo.LockWatcher();
            IsCommitting = true;

            // カスタムコミットメッセージをMERGE_MSGに保存
            var mergeMsgFile = Path.Combine(_repo.GitDir, "MERGE_MSG");
            if (File.Exists(mergeMsgFile) && !string.IsNullOrWhiteSpace(_commitMessage))
                await File.WriteAllTextAsync(mergeMsgFile, _commitMessage);

            var log = _repo.CreateLog($"Continue {_inProgressContext.Name}");
            await _inProgressContext.ContinueAsync(log);
            log.Complete();

            CommitMessage = string.Empty;
            IsCommitting = false;
        }
        else
        {
            _repo.MarkWorkingCopyDirtyManually();
        }
    }

    /// <summary>
    /// 進行中のマージ/リベース操作の現在のステップをスキップする。
    /// </summary>
    public async Task SkipMergeAsync()
    {
        if (IsCommitting)
            return;

        if (_inProgressContext is not null)
        {
            using var lockWatcher = _repo.LockWatcher();
            IsCommitting = true;

            var log = _repo.CreateLog($"Skip {_inProgressContext.Name}");
            await _inProgressContext.SkipAsync(log);
            log.Complete();

            CommitMessage = string.Empty;
            IsCommitting = false;
        }
        else
        {
            _repo.MarkWorkingCopyDirtyManually();
        }
    }

    /// <summary>
    /// 進行中のマージ/リベース操作を中止して元の状態に戻す。
    /// </summary>
    public async Task AbortMergeAsync()
    {
        if (IsCommitting)
            return;

        if (_inProgressContext is not null)
        {
            using var lockWatcher = _repo.LockWatcher();
            IsCommitting = true;

            var log = _repo.CreateLog($"Abort {_inProgressContext.Name}");
            await _inProgressContext.AbortAsync(log);
            log.Complete();

            CommitMessage = string.Empty;
            IsCommitting = false;
        }
        else
        {
            _repo.MarkWorkingCopyDirtyManually();
        }
    }

    /// <summary>
    /// コミットメッセージテンプレートを適用する。
    /// </summary>
    public void ApplyCommitMessageTemplate(Models.CommitTemplate tmpl)
    {
        CommitMessage = tmpl.Apply(_repo.CurrentBranch, _staged);
    }

    /// <summary>
    /// コミットメッセージの履歴をクリアする（確認ダイアログ付き）。
    /// </summary>
    public async Task ClearCommitMessageHistoryAsync()
    {
        var sure = await App.AskConfirmAsync(App.Text("WorkingCopy.ClearCommitHistories.Confirm"));

        // 確認ダイアログの表示中にタブが閉じられると Settings は null になる（docs/PITFALLS.md「Repository.Close」）
        if (sure && !_repo.IsClosed)
            _repo.Settings.CommitMessages.Clear();
    }

    /// <summary>
    /// コミットを実行する。デタッチドHEAD確認、空コミット確認、自動ステージ、自動プッシュに対応する。
    /// </summary>
    public async Task CommitAsync(bool autoStage, bool autoPush)
    {
        if (string.IsNullOrWhiteSpace(_commitMessage))
            return;

        if (!_repo.CanCreatePopup())
        {
            App.RaiseException(_repo.FullPath, App.Text("Error.RepoHasUnfinishedJob"));
            return;
        }

        // 未解決コンフリクトがある場合は自動ステージ不可
        if (autoStage && HasUnsolvedConflicts)
        {
            App.RaiseException(_repo.FullPath, App.Text("Error.RepoHasConflicts"));
            return;
        }

        // デタッチドHEADの場合は確認
        if (_repo.CurrentBranch is { IsDetachedHead: true })
        {
            var msg = App.Text("WorkingCopy.ConfirmCommitWithDetachedHead");
            var sure = await App.AskConfirmAsync(msg);
            if (!sure)
                return;
        }

        // フィルタにより非表示のステージド変更がある場合は確認
        if (!string.IsNullOrEmpty(_filter) && _staged.Count > _visibleStaged.Count)
        {
            var msg = App.Text("WorkingCopy.ConfirmCommitWithFilter", _staged.Count, _visibleStaged.Count, _staged.Count - _visibleStaged.Count);
            var sure = await App.AskConfirmAsync(msg);
            if (!sure)
                return;
        }

        var allowEmpty = false;

        // 空コミットの確認
        if (!_useAmend)
        {
            if ((!autoStage && _staged.Count == 0) || (autoStage && _cached.Count == 0))
            {
                var rs = await App.AskConfirmEmptyCommitAsync(_cached.Count > 0, _selectedUnstaged is { Count: > 0 });
                if (rs == Models.ConfirmEmptyCommitResult.Cancel)
                    return;

                if (rs == Models.ConfirmEmptyCommitResult.StageAllAndCommit)
                    autoStage = true;
                else if (rs == Models.ConfirmEmptyCommitResult.StageSelectedAndCommit)
                {
                    if (!await StageChangesAsync(_selectedUnstaged, null))
                        return;
                }
                else if (rs == Models.ConfirmEmptyCommitResult.CreateEmptyCommit)
                    allowEmpty = true;
            }
        }

        // 上の確認ダイアログや StageChangesAsync の await 中にタブが閉じられると、
        // Settings（_settings = null）が null になり下の PushCommitMessage で NRE になる。閉じた後は何もしない。
        if (_repo.IsClosed)
            return;

        IsCommitting = true;

        // ロック保持中に MarkBranchesDirtyManually や ShowAndStartPopupAsync（モーダル待ち）を呼ぶと
        // FSW バッファイベントが解除後に Refresh をキャンセルさせるため、git コマンド実行のみ
        // ブロックスコープでロックし、後続処理はロック外に出す。
        bool succ;
        bool needPush = false;
        Models.Branch pushBranch = null;

        using (_repo.LockWatcher())
        {
            _repo.Settings.PushCommitMessage(_commitMessage);

            // 自動ステージが有効な場合は全アンステージド変更をステージ。
            // ここは外側の LockWatcher 保持中なので markDirty:false とし、
            // 更新はロック解除後の MarkBranchesDirtyManually に一本化する。
            if (autoStage && _unstaged.Count > 0)
            {
                if (!await StageChangesAsync(_unstaged, null, markDirty: false))
                {
                    IsCommitting = false;
                    return;
                }
            }

            var log = _repo.CreateLog("Commit");
            succ = await new Commands.Commit(_repo.FullPath, _commitMessage, EnableSignOff, NoVerifyOnCommit, _useAmend, _resetAuthor, allowEmpty)
                    .Use(log)
                    .RunAsync();

            log.Complete();

            if (succ)
            {
                // UseAmend プロパティ経由で更新することで staged changes のリフレッシュを確実に発火させる
                UseAmend = false;
                CommitMessage = string.Empty;
                // 自動プッシュが有効でリモートがある場合はプッシュ意思を覚えておき、ロック外で処理する
                if (autoPush && _repo.Remotes.Count > 0)
                {
                    if (_repo.CurrentBranch is null)
                    {
                        var currentBranchName = await new Commands.QueryCurrentBranch(_repo.FullPath).GetResultAsync();
                        pushBranch = new Models.Branch() { Name = currentBranchName };
                    }
                    needPush = true;
                }
            }
        }

        // モーダル Push ダイアログはロック解除後に表示する（ダイアログ表示中に FSW を遮断したくない）
        if (needPush && _repo.CanCreatePopup())
            await _repo.ShowAndStartPopupAsync(new Push(_repo, pushBranch));

        _repo.MarkBranchesDirtyManually();
        _repo.RefreshSubmodules(); // コミットではsubmoduleのHEADは変わらない(stageの時点で変わっている)ため、ここで手動リフレッシュが必要
        IsCommitting = false;
    }

    /// <summary>
    /// フィルタ文字列に基づいて表示対象の変更リストを取得する。
    /// </summary>
    private List<Models.Change> GetVisibleChanges(List<Models.Change> changes)
    {
        var filter = _filter?.Trim();
        if (string.IsNullOrEmpty(filter))
            return changes;

        List<Models.Change> visible = [];

        foreach (var c in changes)
        {
            if (c.Path.Contains(filter, StringComparison.OrdinalIgnoreCase))
                visible.Add(c);
        }

        return visible;
    }

    /// <summary>
    /// ステージング可能な変更を取得する。未解決コンフリクトは解決済みのもののみ含める。
    /// </summary>
    private async Task<List<Models.Change>> GetCanStageChangesAsync(List<Models.Change> changes)
    {
        if (!HasUnsolvedConflicts)
            return changes;

        // git プロセスを無制限に増やさないよう、解決チェックは小さく並列化する
        List<Models.Change> conflicted = [];
        List<Models.Change> outs = [];

        foreach (var c in changes)
        {
            if (c.IsConflicted)
            {
                // BothAdded/BothModifiedのみ解決済みかチェック
                if (c.ConflictReason is Models.ConflictReason.BothAdded or Models.ConflictReason.BothModified)
                    conflicted.Add(c);
                // その他のコンフリクトは未解決として除外
            }
            else
            {
                outs.Add(c);
            }
        }

        if (conflicted.Count > 0)
        {
            var maxParallel = Math.Clamp(Environment.ProcessorCount, 1, 4);
            using var throttler = new SemaphoreSlim(maxParallel);
            var tasks = conflicted.Select(async change =>
            {
                await throttler.WaitAsync().ConfigureAwait(false);
                try
                {
                    var state = await new Commands.QueryConflictFileState(_repo.FullPath, change)
                        .GetResultAsync()
                        .ConfigureAwait(false);
                    return (change, resolved: state == Models.ConflictFileState.Resolved);
                }
                finally
                {
                    throttler.Release();
                }
            });

            var results = await Task.WhenAll(tasks).ConfigureAwait(false);
            foreach (var (change, resolved) in results)
            {
                if (resolved)
                    outs.Add(change);
            }
        }

        return outs;
    }

    /// <summary>
    /// ステージド変更リストを取得する。amend時はHEADとの差分を、通常時はインデックスの変更を返す。
    /// </summary>
    private List<Models.Change> GetStagedChanges(List<Models.Change> cached)
    {
        if (_useAmend)
        {
            // amend時: HEADの親との差分を取得。
            // QuerySingleCommit は失敗時 null を返す契約なので、参照前に必ずガードする。
            // （HEAD 未生成のリポジトリや一時的な git 失敗でここが NRE になると、
            //   呼び出し元の Task.Run 内で例外が握り潰されステージド一覧が黙って更新されなくなる）
            var head = new Commands.QuerySingleCommit(_repo.FullPath, "HEAD").GetResult();
            if (head is null)
            {
                Models.Logger.Log($"amend用のHEAD取得に失敗したため、ステージド一覧を空として扱います: {_repo.FullPath}", Models.LogLevel.Warning);
                return [];
            }

            var changes = new Commands.QueryStagedChangesWithAmend(_repo.FullPath, head.Parents.Count == 0 ? Models.Commit.EmptyTreeSHA1 : $"{head.SHA}^").GetResult();
            changes.Sort((l, r) => Models.NumericSort.Compare(l.Path, r.Path));
            return changes;
        }

        List<Models.Change> rs = [];
        foreach (var c in cached)
        {
            if (c.Index != Models.ChangeState.None)
                rs.Add(c);
        }
        return rs;
    }

    /// <summary>
    /// 現在の選択状態に基づいて差分詳細を更新する。
    /// </summary>
    private void UpdateDetail()
    {
        if (_selectedUnstaged.Count == 1 && _selectedUnstaged is not ChangeSelection { IsSingleFolder: true })
            SetDetail(_selectedUnstaged[0], true);
        else if (_selectedStaged.Count == 1 && _selectedStaged is not ChangeSelection { IsSingleFolder: true })
            SetDetail(_selectedStaged[0], false);
        else
            SetDetail(null, false);
    }

    /// <summary>
    /// <see cref="DetectInProgressContext"/> の結果。コンストラクタが投げた例外は
    /// UI スレッド側の反映位置まで保持し、従来と同じ位置で投げ直す。
    /// </summary>
    private readonly record struct InProgressDetection(InProgressContext Context, ExceptionDispatchInfo Error);

    /// <summary>
    /// gitディレクトリ内のファイルを検査して進行中の操作（チェリーピック、リベース、Am、リバート、マージ）を判定し、
    /// 対応する InProgressContext を作る。コンストラクタが同期で git を起動するため背景スレッドから呼ぶ。
    /// 上流の <c>UpdateInProgressState</c> に対応する前半。判定を背景スレッドで行い、反映を
    /// <see cref="ApplyInProgressState"/>（UI スレッド）で行う（DIVERGE.md の 7 章）。
    /// UI のフィールド（<c>_inProgressContext</c> など）は読まない。
    /// 判定から UI への反映までの間に外部の操作で状態が進むと、一瞬古い Context が反映されうる
    /// （従来もコンストラクタが git を待つ間に同種のずれがあった）。次の監視イベントで直る。
    /// </summary>
    private InProgressDetection DetectInProgressContext()
    {
        try
        {
            // gitディレクトリ内のマーカーファイルで進行中の操作を判定
            InProgressContext context;
            if (File.Exists(Path.Combine(_repo.GitDir, "CHERRY_PICK_HEAD")))
                context = new CherryPickInProgress(_repo);
            else if (Directory.Exists(Path.Combine(_repo.GitDir, "rebase-merge")) || File.Exists(Path.Combine(_repo.GitDir, "rebase-apply", "rebasing")))
                context = new RebaseInProgress(_repo);
            else if (File.Exists(Path.Combine(_repo.GitDir, "rebase-apply", "applying")))
                // upstream ef017624 / 61e9fcc1: git am は rebase と同じ rebase-apply を使うため、マーカーで区別する。
                // 上流はマーカーのない rebase-apply を進行なしとみなして削除するが、Komorebi は
                // apply backend の rebase（rebasing マーカー）を Rebase として扱い、利用者の状態を消さないよう削除しない。
                context = new AmInProgress(_repo);
            else if (File.Exists(Path.Combine(_repo.GitDir, "REVERT_HEAD")))
                context = new RevertInProgress(_repo);
            else if (File.Exists(Path.Combine(_repo.GitDir, "MERGE_HEAD")))
                context = new MergeInProgress(_repo);
            else
                context = null;

            return new InProgressDetection(context, null);
        }
        catch (Exception ex)
        {
            // コンストラクタは File.ReadAllText などで例外を投げうる。従来は UI スレッドの反映中に出ていたため、
            // 保持して ApplyInProgressState の同じ位置（代入の直前）で投げ直す。
            return new InProgressDetection(null, ExceptionDispatchInfo.Capture(ex));
        }
    }

    /// <summary>
    /// 判定済みの進行中操作を反映し、コミットメッセージを自動入力・消去する。UI スレッドから呼ぶ。
    /// 上流の <c>UpdateInProgressState</c> に対応する後半（判定は <see cref="DetectInProgressContext"/>）。
    /// </summary>
    private void ApplyInProgressState(InProgressDetection detected)
    {
        var oldType = _inProgressContext is not null ? _inProgressContext.GetType() : null;

        // 判定中に例外が出ていた場合は、従来と同じくここ（代入前）で投げる
        detected.Error?.Throw();
        InProgressContext = detected.Context;

        // 状態が変わっていなくて既にメッセージがある場合はスキップ
        if (_inProgressContext is not null && _inProgressContext.GetType() == oldType && !string.IsNullOrEmpty(_commitMessage))
            return;

        if (_inProgressContext is null)
        {
            // 上流 0b253cc5: 外部で終了した操作の自動入力だけを消し、ユーザーの編集は保持する。
            if (oldType is not null && IsAutoLoadedCommitMessage())
                CommitMessage = string.Empty;
            // upstream 4f18ef16: cherry-pick/revert --no-commit は進行中状態を残さず MERGE_MSG だけを書く。
            // 入力欄が空なら、その MERGE_MSG を読み込んでコミット時に使えるようにする。
            else if (string.IsNullOrEmpty(_commitMessage))
                LoadCommitMessageFromFile(Path.Combine(_repo.GitDir, "MERGE_MSG"));

            return;
        }

        // MERGE_MSGファイルからコミットメッセージを読み込み
        if (LoadCommitMessageFromFile(Path.Combine(_repo.GitDir, "MERGE_MSG")))
            return;

        if (_inProgressContext is RebaseInProgress rebasing)
        {
            // リベース中: rebase-merge/messageファイルからメッセージを読み込み
            if (LoadCommitMessageFromFile(Path.Combine(_repo.GitDir, "rebase-merge", "message")))
                return;

            if (rebasing.StoppedAt is not null)
                SetAutoLoadedCommitMessage(new Commands.QueryCommitFullMessage(_repo.FullPath, rebasing.StoppedAt.SHA).GetResult());
        }
        else if (_inProgressContext is AmInProgress)
        {
            // upstream ef017624: git am は適用中パッチのメッセージを rebase-apply/final-commit に置く。
            LoadCommitMessageFromFile(Path.Combine(_repo.GitDir, "rebase-apply", "final-commit"));
        }
    }

    /// <summary>
    /// ファイルからコミットメッセージを読み込む。成功した場合trueを返す。
    /// </summary>
    private bool LoadCommitMessageFromFile(string file)
    {
        if (!File.Exists(file))
            return false;

        var msg = File.ReadAllText(file).Trim();
        if (string.IsNullOrEmpty(msg))
            return false;

        SetAutoLoadedCommitMessage(msg);
        return true;
    }

    private static Models.Change FindFirstConflictInTree(List<ChangeTreeNode> nodes)
    {
        foreach (var node in nodes)
        {
            if (node.IsFolder)
            {
                var found = FindFirstConflictInTree(node.Children);
                if (found is not null)
                    return found;
            }
            else if (node.Change.IsConflicted)
            {
                return node.Change;
            }
        }
        return null;
    }

    /// <summary>操作により自動入力したメッセージを記録する。</summary>
    private void SetAutoLoadedCommitMessage(string msg)
    {
        _autoLoadedCommitMessage = msg;
        CommitMessage = msg;
    }

    private bool IsAutoLoadedCommitMessage()
    {
        return !string.IsNullOrEmpty(_autoLoadedCommitMessage) &&
            string.Equals(_autoLoadedCommitMessage, _commitMessage, StringComparison.Ordinal);
    }

    private void SetDetail(Models.Change change, bool isUnstaged)
    {
        if (_isLoadingData)
            return;

        if (change is null)
            DetailContext = null;
        else if (change.IsConflicted)
            DetailContext = new Conflict(_repo, this, change);
        else
            DetailContext = new DiffContext(_repo.FullPath, new Models.DiffOption(change, isUnstaged), _detailContext as DiffContext);
    }

    /// <summary>
    /// 2つの変更リストが異なるかどうかを判定する。パス、インデックス、ワークツリー状態を比較する。
    /// </summary>
    private static bool IsChanged(List<Models.Change> old, List<Models.Change> cur)
    {
        if (old.Count != cur.Count)
            return true;

        for (int idx = 0; idx < old.Count; idx++)
        {
            var o = old[idx];
            var c = cur[idx];
            if (!o.Path.Equals(c.Path, StringComparison.Ordinal) || o.Index != c.Index || o.WorkTree != c.WorkTree)
                return true;
        }

        return false;
    }

    private Repository _repo = null;
    private bool _isLoadingData = false;
    private bool _isStaging = false;
    private bool _isUnstaging = false;
    private bool _isCommitting = false;
    private bool _useAmend = false;
    private bool _resetAuthor = false;
    private bool _hasRemotes = false;
    private List<Models.Change> _cached = [];
    private List<Models.Change> _unstaged = [];
    private List<Models.Change> _visibleUnstaged = [];
    private List<Models.Change> _staged = [];
    private List<Models.Change> _visibleStaged = [];
    private List<Models.Change> _selectedUnstaged = [];
    private List<Models.Change> _selectedStaged = [];
    private object _detailContext = null;
    private string _filter = string.Empty;
    private string _commitMessage = string.Empty;

    private bool _hasUnsolvedConflicts = false;
    private InProgressContext _inProgressContext = null;
    private string _autoLoadedCommitMessage;

}
