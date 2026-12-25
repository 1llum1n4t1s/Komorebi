// nullable 移行未実施。1 ファイルずつ null 注釈を入れてこの 2 行を削除していく。
#nullable disable warnings
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Avalonia.Collections;
using Avalonia.Threading;

using CommunityToolkit.Mvvm.ComponentModel;

namespace Komorebi.ViewModels;

/// <summary>
/// リポジトリのメインViewModel。
/// ブランチ、タグ、履歴、ワーキングコピー、スタッシュ、サブモジュール、
/// ワークツリー、Bisect、LFS、Git Flow、カスタムアクション、自動フェッチ等を統合管理する。
/// </summary>
public class Repository : ObservableObject, Models.IRepository
{
    /// <summary>ベアリポジトリかどうか。</summary>
    public bool IsBare
    {
        get;
    }

    /// <summary>リポジトリのフルパス（スラッシュ区切り、末尾スラッシュなし）。</summary>
    public string FullPath
    {
        get;
    }

    /// <summary>.gitディレクトリのフルパス（スラッシュ区切り）。</summary>
    public string GitDir
    {
        get;
    }

    /// <summary>リポジトリ固有の設定（カスタムアクション、テンプレート等）。</summary>
    public Models.RepositorySettings Settings
    {
        get => _settings;
    }

    /// <summary>リポジトリのUI状態（展開状態、ソートモード、履歴フィルタ等）。</summary>
    public Models.RepositoryUIStates UIStates
    {
        get => _uiStates;
    }

    /// <summary>Git Flow設定（master/develop/feature/release/hotfixのブランチ名プレフィックス）。</summary>
    public bool IsHistoryFiltersCollapsed
    {
        get => _uiStates.IsHistoryFiltersCollapsed;
        set
        {
            if (_uiStates.IsHistoryFiltersCollapsed != value)
            {
                _uiStates.IsHistoryFiltersCollapsed = value;
                OnPropertyChanged();
            }
        }
    }

    public Models.GitFlow GitFlow
    {
        get;
        set;
    } = new();

    /// <summary>履歴のフィルタモード（Include/Exclude/None）。</summary>
    public Models.FilterMode HistoryFilterMode
    {
        get => _historyFilterMode;
        private set => SetProperty(ref _historyFilterMode, value);
    }

    /// <summary>
    /// 履歴を現在のブランチ（HEAD）とその upstream に属するコミットだけに絞るかどうか。
    /// upstream 26fef126。有効化すると既存の履歴フィルターは解除する（両者は排他）。
    /// </summary>
    public bool FocusOnCurrentBranch
    {
        get => _uiStates.FocusOnCurrentBranch;
        set
        {
            if (value == _uiStates.FocusOnCurrentBranch)
                return;

            _uiStates.FocusOnCurrentBranch = value;
            OnPropertyChanged();

            // ClearHistoryFilters は内部で RefreshCommits するため、二重取得しないよう分岐する。
            if (value && _historyFilterMode != Models.FilterMode.None)
                ClearHistoryFilters();
            else
                RefreshCommits();
        }
    }

    /// <summary>
    /// 手動でフィルターが設定されたときに「現在のブランチに集中」を解除する。
    /// 呼び出し元がフィルター更新後に履歴を再取得するため、ここでは再取得しない。
    /// </summary>
    private void TurnOffFocusOnCurrentBranch()
    {
        if (!_uiStates.FocusOnCurrentBranch)
            return;

        _uiStates.FocusOnCurrentBranch = false;
        OnPropertyChanged(nameof(FocusOnCurrentBranch));
    }

    /// <summary>GPG SSH署名の許可済み署名者ファイルが設定されているかどうか。</summary>
    public bool HasAllowedSignersFile
    {
        get => _hasAllowedSignersFile;
    }

    /// <summary>選択中のビューインデックス。0=履歴、1=ワーキングコピー、2=スタッシュ。</summary>
    public int SelectedViewIndex
    {
        get => _selectedViewIndex;
        set
        {
            if (SetProperty(ref _selectedViewIndex, value))
            {
                SelectedView = value switch
                {
                    1 => _workingCopy,
                    2 => _stashesPage,
                    _ => _histories,
                };
            }
        }
    }

    /// <summary>
    /// 現在表示中のビューVM。ContentControl+DataTemplateで実ビューに変換される。
    /// SelectedViewIndexの変更に連動して切り替わる。
    /// </summary>
    public object SelectedView
    {
        get => _selectedView;
        set => SetProperty(ref _selectedView, value);
    }

    /// <summary>
    /// 履歴ビューVM。コンテンツツールバーの検索バインディング用にXAMLから参照する。
    /// </summary>
    public Histories HistoriesVM => _histories;

    /// <summary>
    /// ワーキングコピーVM。コンテンツツールバーの検索バインディング用にXAMLから参照する。
    /// </summary>
    public WorkingCopy WorkingCopyVM => _workingCopy;

    /// <summary>
    /// スタッシュページVM。コンテンツツールバーの検索バインディング用にXAMLから参照する。
    /// </summary>
    public StashesPage StashesPageVM => _stashesPage;

    /// <summary>履歴をトポロジカル順序で表示するかどうか。変更時にコミット一覧を再取得する。</summary>
    public bool EnableTopoOrderInHistory
    {
        get => _uiStates.EnableTopoOrderInHistory;
        set
        {
            if (value != _uiStates.EnableTopoOrderInHistory)
            {
                _uiStates.EnableTopoOrderInHistory = value;
                RefreshCommits();
            }
        }
    }

    /// <summary>履歴表示フラグ（マージコミット表示、ファーストペアレントのみ等）。変更時にコミット一覧を再取得する。</summary>
    public Models.HistoryShowFlags HistoryShowFlags
    {
        get => _uiStates.HistoryShowFlags;
        private set
        {
            if (value != _uiStates.HistoryShowFlags)
            {
                _uiStates.HistoryShowFlags = value;
                RefreshCommits();
            }
        }
    }

    /// <summary>履歴グラフで現在のブランチのみハイライトするかどうか。</summary>
    public bool OnlyHighlightCurrentBranchInHistory
    {
        get => GraphHighlighting != Models.CommitGraphHighlighting.All;
    }

    public Models.CommitGraphHighlighting GraphHighlighting
    {
        get => _uiStates.GraphHighlighting ?? (_uiStates.OnlyHighlightCurrentBranchInHistory ? Models.CommitGraphHighlighting.CurrentBranchOnly : Models.CommitGraphHighlighting.All);
        set
        {
            if (value == GraphHighlighting)
                return;
            _uiStates.GraphHighlighting = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(OnlyHighlightCurrentBranchInHistory));
            _histories?.RefreshGraph();
        }
    }

    /// <summary>サイドバーのフィルタ文字列。変更時にデバウンス付きでブランチツリー、タグ、サブモジュールの表示を再構築する。</summary>
    public string Filter
    {
        get => _filter;
        set
        {
            if (SetProperty(ref _filter, value))
            {
                if (_filterDebounceTimer is null)
                    // Close で Dispose しても、既に発火済みのコールバックが Post した ApplyFilter は後から走るため、
                    // UI スレッド側で _isClosed を確認する（Close は _visibleTags 等を null にする）。
                    _filterDebounceTimer = new System.Threading.Timer(_ => Dispatcher.UIThread.Post(() =>
                    {
                        if (_isClosed)
                            return;
                        ApplyFilter();
                    }), null, Timeout.Infinite, Timeout.Infinite);

                _filterDebounceTimer.Change(150, Timeout.Infinite);
            }
        }
    }

    /// <summary>フィルタの実適用処理。</summary>
    private void ApplyFilter()
    {
        var builder = BuildBranchTree(_branches, _remotes);
        LocalBranchTrees = builder.Locals;
        RemoteBranchTrees = builder.Remotes;
        RebuildPinnedBranchTrees();
        VisibleTags = BuildVisibleTags();
        VisibleSubmodules = BuildVisibleSubmodules();
    }

    /// <summary>リモートリポジトリの一覧。</summary>
    public List<Models.Remote> Remotes
    {
        get => _remotes;
        private set
        {
            if (SetProperty(ref _remotes, value))
            {
                // パフォーマンス: リモート名→Remoteの辞書を再構築（Find()のO(n)→O(1)に改善）
                _remoteByName = [];
                foreach (var r in value)
                    _remoteByName[r.Name] = r;
            }
        }
    }

    /// <summary>ブランチの一覧（ローカル・リモート両方）。</summary>
    public List<Models.Branch> Branches
    {
        get => _branches;
        private set
        {
            if (SetProperty(ref _branches, value))
            {
                // パフォーマンス: ブランチ名→Branchの辞書を再構築（Find()のO(n)→O(1)に改善）
                _localBranchByName = [];
                _branchByFriendlyName = [];
                _branchByFullName = [];
                foreach (var b in value)
                {
                    if (b.IsLocal)
                        _localBranchByName[b.Name] = b;
                    _branchByFriendlyName[b.FriendlyName] = b;
                    _branchByFullName[b.FullName] = b;
                }
            }
        }
    }

    /// <summary>リモート名でリモートを検索する。O(1)。見つからない場合はnullを返す。</summary>
    public Models.Remote FindRemoteByName(string name)
    {
        return name is not null && _remoteByName.TryGetValue(name, out var r) ? r : null;
    }

    /// <summary>名前でローカルブランチを検索する。O(1)。見つからない場合はnullを返す。</summary>
    public Models.Branch FindLocalBranchByName(string name)
    {
        return name is not null && _localBranchByName.TryGetValue(name, out var b) ? b : null;
    }

    /// <summary>FriendlyNameでブランチを検索する。O(1)。見つからない場合はnullを返す。</summary>
    public Models.Branch FindBranchByFriendlyName(string name)
    {
        return name is not null && _branchByFriendlyName.TryGetValue(name, out var b) ? b : null;
    }

    /// <summary>FullName（refs/heads/xxx や refs/remotes/origin/xxx）でブランチを検索する。O(1)。見つからない場合はnullを返す。</summary>
    public Models.Branch FindBranchByFullName(string fullName)
    {
        return fullName is not null && _branchByFullName.TryGetValue(fullName, out var b) ? b : null;
    }

    /// <summary>現在チェックアウト中のブランチ。HEAD変更時にAmendモードをリセットする。</summary>
    public Models.Branch CurrentBranch
    {
        get => _currentBranch;
        private set
        {
            var oldHead = _currentBranch?.Head;
            if (SetProperty(ref _currentBranch, value) && value is not null)
            {
                GetOwnerPage()?.ChangeDirtyState(Models.DirtyState.HasPendingPullOrPush, !value.IsTrackStatusVisible);
                if (oldHead != _currentBranch.Head && _workingCopy is { UseAmend: true })
                    _workingCopy.UseAmend = false;
            }
        }
    }

    /// <summary>ローカルブランチのツリー表示用ノード一覧。</summary>
    public List<BranchTreeNode> LocalBranchTrees
    {
        get => _localBranchTrees;
        private set => SetProperty(ref _localBranchTrees, value);
    }

    /// <summary>リモートブランチのツリー表示用ノード一覧。</summary>
    public List<BranchTreeNode> RemoteBranchTrees
    {
        get => _remoteBranchTrees;
        private set => SetProperty(ref _remoteBranchTrees, value);
    }

    /// <summary>ピン留めされたローカルブランチのサイドバー表示用ノード一覧（上流 0bf494f9）。</summary>
    public List<BranchTreeNode> PinnedBranchTrees
    {
        get => _pinnedBranchTrees;
        private set => SetProperty(ref _pinnedBranchTrees, value);
    }

    /// <summary>表示対象のピン留めブランチがあるかどうか。ピン留めグループの見出し表示に使う。</summary>
    public bool HasPinnedBranches
    {
        get => _hasPinnedBranches;
        private set => SetProperty(ref _hasPinnedBranches, value);
    }

    /// <summary>ワークツリーの一覧。</summary>
    public List<Worktree> Worktrees
    {
        get => _worktrees;
        private set => SetProperty(ref _worktrees, value);
    }

    /// <summary>タグの一覧。</summary>
    public List<Models.Tag> Tags
    {
        get => _tags;
        private set => SetProperty(ref _tags, value);
    }

    /// <summary>タグをツリー形式で表示するかどうか。変更時に表示リストを再構築する。</summary>
    public bool ShowTagsAsTree
    {
        get => _uiStates.ShowTagsAsTree;
        set
        {
            if (value != _uiStates.ShowTagsAsTree)
            {
                _uiStates.ShowTagsAsTree = value;
                VisibleTags = BuildVisibleTags();
                OnPropertyChanged();
            }
        }
    }

    /// <summary>フィルタ・ソート適用後の表示用タグコレクション（ツリーまたはリスト）。</summary>
    public object VisibleTags
    {
        get => _visibleTags;
        private set => SetProperty(ref _visibleTags, value);
    }

    /// <summary>サブモジュールの一覧。</summary>
    public List<Models.Submodule> Submodules
    {
        get => _submodules;
        private set => SetProperty(ref _submodules, value);
    }

    /// <summary>サブモジュールをツリー形式で表示するかどうか。変更時に表示リストを再構築する。</summary>
    public bool ShowSubmodulesAsTree
    {
        get => _uiStates.ShowSubmodulesAsTree;
        set
        {
            if (value != _uiStates.ShowSubmodulesAsTree)
            {
                _uiStates.ShowSubmodulesAsTree = value;
                VisibleSubmodules = BuildVisibleSubmodules();
                OnPropertyChanged();
            }
        }
    }

    /// <summary>フィルタ適用後の表示用サブモジュールコレクション（ツリーまたはリスト）。</summary>
    public object VisibleSubmodules
    {
        get => _visibleSubmodules;
        private set => SetProperty(ref _visibleSubmodules, value);
    }

    /// <summary>ローカル変更ファイル数。タブのダーティ状態インジケーターに使用する。</summary>
    public int LocalChangesCount
    {
        get => _localChangesCount;
        private set => SetProperty(ref _localChangesCount, value);
    }

    /// <summary>スタッシュの総数。</summary>
    public int StashesCount
    {
        get => _stashesCount;
        private set => SetProperty(ref _stashesCount, value);
    }

    /// <summary>ローカルブランチの総数（デタッチHEADを除く）。</summary>
    public int LocalBranchesCount
    {
        get => _localBranchesCount;
        private set => SetProperty(ref _localBranchesCount, value);
    }

    /// <summary>未追跡ファイルをローカル変更に含めるかどうか。変更時にワーキングコピーを再取得する。</summary>
    public bool IncludeUntracked
    {
        get => _uiStates.IncludeUntrackedInLocalChanges;
        set
        {
            if (value != _uiStates.IncludeUntrackedInLocalChanges)
            {
                _uiStates.IncludeUntrackedInLocalChanges = value;
                OnPropertyChanged();
                RefreshWorkingCopyChanges();
            }
        }
    }

    /// <summary>コミット検索中かどうか。trueで履歴ビューに切り替え、falseで検索を終了する。</summary>
    public bool IsSearchingCommits
    {
        get => _isSearchingCommits;
        set
        {
            if (SetProperty(ref _isSearchingCommits, value))
            {
                // 検索開始時は履歴ビューに切り替え、終了時は検索コンテキストをクリア
                if (value)
                    SelectedViewIndex = 0;
                else
                    _searchCommitContext.EndSearch();
            }
        }
    }

    /// <summary>コミット検索コンテキスト。検索条件と結果を管理する。</summary>
    public SearchCommitContext SearchCommitContext
    {
        get => _searchCommitContext;
    }

    /// <summary>サイドバーのピン留めブランチグループが展開されているかどうか。</summary>
    public bool IsPinnedBranchGroupExpanded
    {
        get => _uiStates.IsPinnedBranchesExpandedInSideBar;
        set
        {
            if (value != _uiStates.IsPinnedBranchesExpandedInSideBar)
            {
                _uiStates.IsPinnedBranchesExpandedInSideBar = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>サイドバーのローカルブランチグループが展開されているかどうか。</summary>
    public bool IsLocalBranchGroupExpanded
    {
        get => _uiStates.IsLocalBranchesExpandedInSideBar;
        set
        {
            if (value != _uiStates.IsLocalBranchesExpandedInSideBar)
            {
                _uiStates.IsLocalBranchesExpandedInSideBar = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>サイドバーのリモートグループが展開されているかどうか。</summary>
    public bool IsRemoteGroupExpanded
    {
        get => _uiStates.IsRemotesExpandedInSideBar;
        set
        {
            if (value != _uiStates.IsRemotesExpandedInSideBar)
            {
                _uiStates.IsRemotesExpandedInSideBar = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>サイドバーのタググループが展開されているかどうか。</summary>
    public bool IsTagGroupExpanded
    {
        get => _uiStates.IsTagsExpandedInSideBar;
        set
        {
            if (value != _uiStates.IsTagsExpandedInSideBar)
            {
                _uiStates.IsTagsExpandedInSideBar = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>サイドバーのサブモジュールグループが展開されているかどうか。</summary>
    public bool IsSubmoduleGroupExpanded
    {
        get => _uiStates.IsSubmodulesExpandedInSideBar;
        set
        {
            if (value != _uiStates.IsSubmodulesExpandedInSideBar)
            {
                _uiStates.IsSubmodulesExpandedInSideBar = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>サイドバーのワークツリーグループが展開されているかどうか。</summary>
    public bool IsWorktreeGroupExpanded
    {
        get => _uiStates.IsWorktreeExpandedInSideBar;
        set
        {
            if (value != _uiStates.IsWorktreeExpandedInSideBar)
            {
                _uiStates.IsWorktreeExpandedInSideBar = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>ローカルブランチを名前順でソートするかどうか。falseの場合はコミッター日時順。変更時にツリーを再構築する。</summary>
    public bool IsSortingLocalBranchByName
    {
        get => _uiStates.LocalBranchSortMode == Models.BranchSortMode.Name;
        set
        {
            _uiStates.LocalBranchSortMode = value ? Models.BranchSortMode.Name : Models.BranchSortMode.CommitterDate;
            OnPropertyChanged();

            var builder = BuildBranchTree(_branches, _remotes);
            LocalBranchTrees = builder.Locals;
            RemoteBranchTrees = builder.Remotes;
            RebuildPinnedBranchTrees();
        }
    }

    /// <summary>ブランチがピン留めされているかどうか（FullName で判定）。</summary>
    public bool IsBranchPinned(Models.Branch branch)
    {
        return _uiStates.PinnedBranches.Contains(branch.FullName);
    }

    /// <summary>ブランチのピン留めを切り替え、UI 状態を保存して表示を再構築する。</summary>
    public void TogglePinBranch(Models.Branch branch)
    {
        var pinned = _uiStates.PinnedBranches;
        if (!pinned.Remove(branch.FullName))
        {
            pinned.Add(branch.FullName);
            if (pinned.Count == 1)
                IsPinnedBranchGroupExpanded = true;
        }

        // UI 状態は他の項目と同じくリポジトリを閉じるとき（Unload）に保存される。
        RebuildPinnedBranchTrees();
    }

    /// <summary>
    /// ピン留めブランチのツリーを再構築する。存在しなくなったローカルブランチはピン留めから除く。
    /// サイドバーのフィルタ文字列があれば FullName で絞り込む（ツリーの構築と同じ規則）。
    /// </summary>
    private void RebuildPinnedBranchTrees()
    {
        var pinned = _uiStates.PinnedBranches;
        List<BranchTreeNode> nodes = [];
        List<string> stale = [];

        foreach (var fullName in pinned)
        {
            var branch = _branches.Find(x => x.IsLocal && x.FullName.Equals(fullName, StringComparison.Ordinal));
            if (branch is null)
            {
                stale.Add(fullName);
                continue;
            }

            if (!string.IsNullOrWhiteSpace(_filter) &&
                !branch.FullName.Contains(_filter.Trim(), StringComparison.OrdinalIgnoreCase))
                continue;

            nodes.Add(BranchTreeNode.Create(branch.Name, branch.FullName, branch, branch.CommitterDate));
        }

        // ブランチ一覧が未取得（空）の間は、ピン留めを失効扱いにして消さない。
        if (_branches.Count > 0)
        {
            foreach (var s in stale)
                pinned.Remove(s);
        }

        HasPinnedBranches = nodes.Count > 0;
        PinnedBranchTrees = nodes;
    }

    /// <summary>リモートブランチを名前順でソートするかどうか。falseの場合はコミッター日時順。変更時にツリーを再構築する。</summary>
    public bool IsSortingRemoteBranchByName
    {
        get => _uiStates.RemoteBranchSortMode == Models.BranchSortMode.Name;
        set
        {
            _uiStates.RemoteBranchSortMode = value ? Models.BranchSortMode.Name : Models.BranchSortMode.CommitterDate;
            OnPropertyChanged();

            var builder = BuildBranchTree(_branches, _remotes);
            LocalBranchTrees = builder.Locals;
            RemoteBranchTrees = builder.Remotes;
            RebuildPinnedBranchTrees();
        }
    }

    /// <summary>タグを名前順でソートするかどうか。falseの場合は作成日時順。変更時に表示リストを再構築する。</summary>
    public bool IsSortingTagsByName
    {
        get => _uiStates.TagSortMode == Models.TagSortMode.Name;
        set
        {
            _uiStates.TagSortMode = value ? Models.TagSortMode.Name : Models.TagSortMode.CreatorDate;
            OnPropertyChanged();
            VisibleTags = BuildVisibleTags();
        }
    }

    /// <summary>進行中の操作コンテキスト（マージ/リベース/チェリーピック等）。ワーキングコピーから取得する。</summary>
    public InProgressContext InProgressContext
    {
        get => _workingCopy?.InProgressContext;
    }

    /// <summary>Bisectの状態（None/InProgress/Finished）。</summary>
    public Models.BisectState BisectState
    {
        get => _bisectState;
        private set => SetProperty(ref _bisectState, value);
    }

    /// <summary>Bisectコマンドが実行中かどうか。UIのボタン無効化に使用する。</summary>
    public bool IsBisectCommandRunning
    {
        get => _isBisectCommandRunning;
        private set => SetProperty(ref _isBisectCommandRunning, value);
    }

    /// <summary>自動フェッチが実行中かどうか。実行中はポップアップ作成を抑制する。</summary>
    public bool IsAutoFetching
    {
        get => _isAutoFetching;
        private set => SetProperty(ref _isAutoFetching, value);
    }

    /// <summary>
    /// Close() 済みかを返す。Models.IRepository 経由で Watcher など外部から参照する用途。
    /// _isClosed が Models 層から見えなかった問題への対策。
    /// </summary>
    public bool IsClosed => _isClosed;

    /// <summary>課題トラッカー（Issue Tracker）のルール一覧。git configから読み込まれる。</summary>
    public AvaloniaList<Models.IssueTracker> IssueTrackers
    {
        get;
    } = [];

    /// <summary>コマンド実行ログの一覧。新しいログが先頭に追加される。</summary>
    public AvaloniaList<CommandLog> Logs
    {
        get;
    } = [];

    /// <summary>
    /// コンストラクタ。リポジトリのパスを正規化し、ワークツリーの場合はcommondirを解決する。
    /// </summary>
    public Repository(bool isBare, string path, string gitDir)
    {
        IsBare = isBare;
        FullPath = path.Replace('\\', '/').TrimEnd('/');
        GitDir = gitDir.Replace('\\', '/').TrimEnd('/');

        // ワークツリーの場合、commondirファイルから共有gitディレクトリを取得
        var commonDirFile = Path.Combine(GitDir, "commondir");
        var isWorktree = GitDir.IndexOf("/worktrees/", StringComparison.Ordinal) > 0 &&
                      File.Exists(commonDirFile);

        if (isWorktree)
        {
            // commondirが相対パスの場合はGitDirを基準に絶対パスに変換
            var commonDir = File.ReadAllText(commonDirFile).Trim();
            if (Path.IsPathRooted(commonDir))
                commonDir = new DirectoryInfo(commonDir).FullName;
            else
                commonDir = new DirectoryInfo(Path.Combine(GitDir, commonDir)).FullName;

            _gitCommonDir = commonDir.Replace('\\', '/').TrimEnd('/');
        }
        else
        {
            _gitCommonDir = GitDir;
        }
    }

    /// <summary>
    /// リポジトリを開く。設定・UI状態の読み込み、ファイル監視の開始、
    /// 各種ビューの初期化、自動フェッチタイマーの起動、全データの更新を行う。
    /// </summary>
    public void Open()
    {
        _settings = Models.RepositorySettings.Get(_gitCommonDir);
        _uiStates = Models.RepositoryUIStates.Load(GitDir);

        try
        {
            _watcher = new Models.Watcher(this, FullPath, _gitCommonDir);
        }
        catch (Exception ex)
        {
            App.RaiseException(string.Empty, App.Text("Error.FailedToStartWatcher", FullPath, ex.Message));
        }

        _historyFilterMode = _uiStates.GetHistoryFilterMode();
        _histories = new Histories(this);
        _workingCopy = new WorkingCopy(this) { CommitMessage = _uiStates.LastCommitMessage };
        _stashesPage = new StashesPage(this);
        _searchCommitContext = new SearchCommitContext(this);

        // ベアリポジトリはWorkingCopyタブが非表示なので、常にHistoriesを表示する。
        if (!IsBare && Preferences.Instance.ShowLocalChangesByDefault)
        {
            _selectedView = _workingCopy;
            _selectedViewIndex = 1;
        }
        else
        {
            _selectedView = _histories;
            _selectedViewIndex = 0;
        }

        RefreshAll();
    }

    /// <summary>
    /// リポジトリを閉じる。全ての非同期タスクをキャンセルし、
    /// タイマー・ウォッチャー・ビューを解放してリソースをクリーンアップする。
    /// </summary>
    public void Close()
    {
        // 先に _isClosed フラグを立てて、走行中の async タスクが冒頭または途中の
        // _isClosed チェックで早期 return できるようにする。null クリアより前に立てるのが重要。
        // /rere レビュー P0#1: 「_uiStates = null + _watcher は null にしない」の非対称が
        // race condition を生んでいた問題への対策。
        StopRefreshes();

        // Close 時刻をログに残す。
        // 「タブ閉じた直後にクラッシュ」報告でクラッシュ時刻と Close 時刻の比較が
        // 切り分けの起点になる。FullPath は PII (ユーザー名) を含むが、ログは
        // ローカルファイルでユーザー自身しか見ないため許容。
        Models.Logger.Log($"Repository.Close: {FullPath}", Models.LogLevel.Info);

        // アップストリームに準拠: 既存ウィジェットを解放してGC対象にする。
        SelectedView = null;
        Logs.Clear();

        // upstream 4f18ef16: 進行中操作のメッセージは後続の _workingCopy.Dispose() が MERGE_MSG へ保存する。
        // UI 状態にも残すと再オープン時に MERGE_MSG より古い値が優先されるため、その場合は保存しない。
        // git am 中は MERGE_MSG へ保存しない（WorkingCopy.Dispose 参照）ため、従来どおり UI 状態に残す。
        var lastCommitMessage = _workingCopy.InProgressContext is not null and not AmInProgress && !string.IsNullOrEmpty(_workingCopy.CommitMessage)
            ? string.Empty
            : _workingCopy.CommitMessage;
        _uiStates.Unload(lastCommitMessage);

        _filterDebounceTimer?.Dispose();
        _filterDebounceTimer = null;

        // RepositorySettings の静的キャッシュがプロセス寿命で成長し続けるのを防ぐ。
        // worktree とメインリポジトリは同じ komorebi.settings を共有するため、Evict は参照カウントを1つ減らすだけで、
        // 共有している他タブが開いている間はキャッシュを維持する（別インスタンスが並んで互いの変更を上書きするのを防ぐ）。
        // Close の二重呼び出しで他タブの参照まで減らさないよう、Open で取得した参照がある場合だけ手放す。
        if (_settings is not null)
            Models.RepositorySettings.Evict(_gitCommonDir);

        _settings = null;
        _historyFilterMode = Models.FilterMode.None;

        _watcher?.Dispose();
        _histories.Dispose();
        _workingCopy.Dispose();
        _stashesPage.Dispose();
        _searchCommitContext.Dispose();

        // upstream c1d08e29 (#2289) + Close 中に走っている非同期アクション (Fetch/Pull など) が
        // 触りうるフィールド ─ 具体的には _uiStates / _watcher / _histories / _workingCopy / _stashesPage /
        // _searchCommitContext ─ には null 代入を行わない。null 代入直後の race で NullReferenceException が
        // 出る経路を遮断し、代わりに _isClosed フラグで Close 済み判定を行って async タスクは早期 return する。
        // これらフィールドの解放は GC に任せる (Dispose 済みなのでリソースリークは無い)。
        //
        // 例外として、同期的にしか参照されないフィールド (_settings, _filterDebounceTimer, _visibleTags,
        // _visibleSubmodules) は従来通り null 代入する (上記 line 650/656/679/681)。これらは async から
        // 参照されないため race の対象外。Komorebi の Close 設計は upstream の IDisposable 全剥がしと
        // 旧設計 (全 null 代入) の中間で、リソース所有権を明示する選択。

        _localChangesCount = 0;
        _stashesCount = 0;

        _remotes.Clear();
        _branches.Clear();
        _localBranchTrees.Clear();
        _remoteBranchTrees.Clear();
        _pinnedBranchTrees.Clear();
        _tags.Clear();
        _visibleTags = null;
        _submodules.Clear();
        _visibleSubmodules = null;
    }

    /// <summary>新しいポップアップを作成できるかどうか。自動フェッチ中またはポップアップ実行中はfalse。</summary>
    public bool CanCreatePopup()
    {
        var page = GetOwnerPage();
        if (page is null)
            return false;

        return !_isAutoFetching && page.CanCreatePopup();
    }

    /// <summary>指定されたポップアップダイアログを表示する。</summary>
    public void ShowPopup(Popup popup)
    {
        var page = GetOwnerPage();
        if (page is not null)
            page.Popup = popup;
    }

    /// <summary>ポップアップを表示し、直接開始可能であれば即座に処理を実行する。</summary>
    public async Task ShowAndStartPopupAsync(Popup popup)
    {
        var page = GetOwnerPage();
        page.Popup = popup;

        if (popup.CanStartDirectly())
            await page.ProcessPopupAsync();
    }

    /// <summary>Git Flowが有効かどうか。設定が有効でmaster/developブランチが存在する場合にtrue。</summary>
    public bool IsGitFlowEnabled()
    {
        return GitFlow is { IsValid: true } &&
            _localBranchByName.ContainsKey(GitFlow.Master) &&
            _localBranchByName.ContainsKey(GitFlow.Develop);
    }

    /// <summary>指定ブランチのGit Flowタイプ（Feature/Release/Hotfix）を判定する。</summary>
    public Models.GitFlowBranchType GetGitFlowType(Models.Branch b)
    {
        if (!IsGitFlowEnabled())
            return Models.GitFlowBranchType.None;

        var name = b.Name;
        if (name.StartsWith(GitFlow.FeaturePrefix, StringComparison.Ordinal))
            return Models.GitFlowBranchType.Feature;
        if (name.StartsWith(GitFlow.ReleasePrefix, StringComparison.Ordinal))
            return Models.GitFlowBranchType.Release;
        if (name.StartsWith(GitFlow.HotfixPrefix, StringComparison.Ordinal))
            return Models.GitFlowBranchType.Hotfix;
        return Models.GitFlowBranchType.None;
    }

    /// <summary>Git LFSが有効かどうか。pre-pushフックの存在とLFSコマンドの含有を確認する。</summary>
    public bool IsLFSEnabled()
    {
        // upstream 36c0e216 の GitDir と異なり、worktree で共有する hooks ディレクトリを使う。
        var path = Path.Combine(_gitCommonDir, "hooks", "pre-push");
        if (!File.Exists(path))
            return false;

        try
        {
            var content = File.ReadAllText(path);
            return content.Contains("git lfs pre-push");
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Git LFSをこのリポジトリにインストールする。</summary>
    public async Task InstallLFSAsync()
    {
        var log = CreateLog("Install LFS");
        var succ = await new Commands.LFS(FullPath).Use(log).InstallAsync();
        if (succ)
            App.SendNotification(FullPath, App.Text("GitLFS.Enabled"));

        log.Complete();
    }

    /// <summary>指定パターンでLFSトラッキングを追加する。</summary>
    public async Task<bool> TrackLFSFileAsync(string pattern, bool isFilenameMode)
    {
        var log = CreateLog("Track LFS");
        var succ = await new Commands.LFS(FullPath)
            .Use(log)
            .TrackAsync(pattern, isFilenameMode);

        if (succ)
            App.SendNotification(FullPath, App.Text("GitLFS.PatternTracked", pattern));

        log.Complete();
        return succ;
    }

    /// <summary>LFSファイルをロックする。</summary>
    public async Task<bool> LockLFSFileAsync(string remote, string path)
    {
        var log = CreateLog("Lock LFS File");
        var succ = await new Commands.LFS(FullPath)
            .Use(log)
            .LockAsync(remote, path);

        if (succ)
            App.SendNotification(FullPath, App.Text("GitLFS.FileLocked", path));

        log.Complete();
        return succ;
    }

    /// <summary>LFSファイルのロックを解除する。forceがtrueの場合は他ユーザーのロックも解除する。</summary>
    public async Task<bool> UnlockLFSFileAsync(string remote, string path, bool force, bool notify)
    {
        var log = CreateLog("Unlock LFS File");
        var succ = await new Commands.LFS(FullPath)
            .Use(log)
            .UnlockAsync(remote, path, force);

        if (succ && notify)
            App.SendNotification(FullPath, App.Text("GitLFS.FileUnlocked", path));

        log.Complete();
        return succ;
    }

    /// <summary>新しいコマンドログを作成し、ログ一覧の先頭に追加する。</summary>
    public CommandLog CreateLog(string name)
    {
        var log = new CommandLog(name);
        Logs.Insert(0, log);
        return log;
    }

    /// <summary>
    /// 全データを一括更新する。コミット、ブランチ、タグ、サブモジュール、
    /// ワークツリー、ワーキングコピー、スタッシュ、課題トラッカー、Git Flow設定を再取得する。
    /// </summary>
    public void RefreshAll()
    {
        RefreshCommits();
        RefreshBranches();
        RefreshTags();
        RefreshSubmodules();
        RefreshWorktrees();
        RefreshWorkingCopyChanges();
        RefreshStashes();

        // タブクローズ後にバックグラウンド処理が UI に介入するのを防ぐため、Close で破棄される
        // _watcher の状態を最終ガードとして使う（専用 CancellationTokenSource 化はリファクタ範囲が大きいため）。
        Task.Run(async () =>
        {
            // 独立した3つのgitコマンド（global IssueTracker / local IssueTracker / Config）を並列実行する。
            // 各タスクは自前のリストに書き込むためスレッドセーフを確保。
            List<Models.IssueTracker> globalTrackers = [];
            List<Models.IssueTracker> localTrackers = [];

            var globalTask = new Commands.IssueTracker(FullPath, true).ReadAllAsync(globalTrackers, true);
            var localTask = new Commands.IssueTracker(FullPath, false).ReadAllAsync(localTrackers, false);
            var configTask = new Commands.Config(FullPath).ReadAllAsync();

            await Task.WhenAll(globalTask, localTask, configTask).ConfigureAwait(false);

            List<Models.IssueTracker> issuetrackers = [.. globalTrackers, .. localTrackers];
            Dispatcher.UIThread.Post(() =>
            {
                // Close 後に Post が配信されたら何もしない (旧 _watcher is null sentinel は
                // null 代入削除後に永遠に false だったため _isClosed フラグへ移行)
                if (_isClosed)
                    return;
                IssueTrackers.Clear();
                IssueTrackers.AddRange(issuetrackers);
            });

            var config = await configTask.ConfigureAwait(false);
            // _hasAllowedSignersFile は HasAllowedSignersFile プロパティを通じて UI バインドされるため、
            // バックグラウンドスレッドからの直接書き込みではなく UI スレッド経由で更新して
            // PropertyChanged 通知を発火させる。
            var hasAllowed = config.TryGetValue("gpg.ssh.allowedsignersfile", out var allowedSignersFile)
                             && !string.IsNullOrEmpty(allowedSignersFile);
            Dispatcher.UIThread.Post(() =>
            {
                if (_isClosed)
                    return;
                if (_hasAllowedSignersFile != hasAllowed)
                {
                    _hasAllowedSignersFile = hasAllowed;
                    OnPropertyChanged(nameof(HasAllowedSignersFile));
                }
            });

            var isNext = config.ContainsKey("gitflow.initialized") &&
                await Commands.GitFlow.IsNextAsync(FullPath).ConfigureAwait(false);
            GitFlow.Parse(config, isNext);
        });
    }

    /// <summary>フェッチダイアログを表示する。autoStartがtrueの場合は即座に実行を開始する。</summary>
    public async Task FetchAsync(bool autoStart)
    {
        if (!CanCreatePopup())
            return;

        if (_remotes.Count == 0)
        {
            App.RaiseException(FullPath, App.Text("Error.NoRemotes"));
            return;
        }

        if (autoStart)
            await ShowAndStartPopupAsync(new Fetch(this));
        else
            ShowPopup(new Fetch(this));
    }

    /// <summary>プルダイアログを表示する。autoStartがtrueで上流ブランチがある場合は即座に実行を開始する。</summary>
    public async Task PullAsync(bool autoStart)
    {
        if (IsBare || !CanCreatePopup())
            return;

        if (_remotes.Count == 0)
        {
            App.RaiseException(FullPath, App.Text("Error.NoRemotes"));
            return;
        }

        if (_currentBranch is null)
        {
            App.RaiseException(FullPath, App.Text("Error.CanNotFindBranch"));
            return;
        }

        var pull = new Pull(this, null);
        if (autoStart && pull.SelectedBranch is not null)
            await ShowAndStartPopupAsync(pull);
        else
            ShowPopup(pull);
    }

    /// <summary>プッシュダイアログを表示する。autoStartがtrueの場合は即座に実行を開始する。</summary>
    public async Task PushAsync(bool autoStart)
    {
        if (!CanCreatePopup())
            return;

        if (_remotes.Count == 0)
        {
            App.RaiseException(FullPath, App.Text("Error.NoRemotes"));
            return;
        }

        if (_currentBranch is null)
        {
            App.RaiseException(FullPath, App.Text("Error.CanNotFindBranch"));
            return;
        }

        if (autoStart)
            await ShowAndStartPopupAsync(new Push(this, null));
        else
            ShowPopup(new Push(this, null));
    }

    /// <summary>パッチ適用ダイアログを表示する。</summary>
    public void ApplyPatch()
    {
        if (CanCreatePopup())
            ShowPopup(new Apply(this));
    }

    /// <summary>カスタムアクションを実行する。コントロールがない場合は即座に開始、ある場合はダイアログを表示する。</summary>
    public async Task ExecCustomActionAsync(Models.CustomAction action, object scopeTarget)
    {
        if (!CanCreatePopup())
            return;

        var popup = new ExecuteCustomAction(this, action, scopeTarget);
        if (action.Controls.Count == 0)
            await ShowAndStartPopupAsync(popup);
        else
            ShowPopup(popup);
    }

    /// <summary>リポジトリのクリーンアップ（git gc）を実行する。</summary>
    public async Task CleanupAsync()
    {
        if (CanCreatePopup())
            await ShowAndStartPopupAsync(new Cleanup(this));
    }

    /// <summary>インデックスキャッシュをクリアする。</summary>
    public async Task ClearIndexCacheAsync()
    {
        if (CanCreatePopup())
            await ShowAndStartPopupAsync(new ClearIndexCache(this));
    }

    /// <summary>サイドバーのフィルタをクリアする。デバウンスをバイパスして即時適用する。</summary>
    public void ClearFilter()
    {
        _filterDebounceTimer?.Change(Timeout.Infinite, Timeout.Infinite);

        if (SetProperty(ref _filter, string.Empty, nameof(Filter)))
            ApplyFilter();
    }

    /// <summary>ファイル監視を一時的にロックする。IDisposableのDisposeでロック解除される。</summary>
    public IDisposable LockWatcher()
    {
        return _watcher?.Lock();
    }

    /// <summary>ブランチデータを手動で更新する。ブランチ、コミット、ワーキングコピー、ワークツリーを再取得する。</summary>
    public void MarkBranchesDirtyManually()
    {
        _watcher?.MarkBranchUpdated();
        RefreshBranches();
        RefreshCommits();
        RefreshWorkingCopyChanges();
        RefreshWorktrees();
    }

    /// <summary>タグデータを手動で更新する。タグとコミットを再取得する。</summary>
    public void MarkTagsDirtyManually()
    {
        _watcher?.MarkTagUpdated();
        RefreshTags();
        RefreshCommits();
    }

    /// <summary>ワーキングコピーデータを手動で更新する。</summary>
    public void MarkWorkingCopyDirtyManually()
    {
        _watcher?.MarkWorkingCopyUpdated();
        RefreshWorkingCopyChanges();
    }

    /// <summary>スタッシュデータを手動で更新する。</summary>
    public void MarkStashesDirtyManually()
    {
        _watcher?.MarkStashUpdated();
        RefreshStashes();
    }

    /// <summary>サブモジュールデータを手動で更新する。</summary>
    public void MarkSubmodulesDirtyManually()
    {
        _watcher?.MarkSubmodulesUpdated();
        RefreshSubmodules();
    }

    /// <summary>
    /// Detached HEAD状態で到達不能コミットが失われる場合に警告を表示する。
    /// ユーザーが続行を選択した場合、またはDetached HEADでない場合はtrueを返す。
    /// </summary>
    public async Task<bool> WarnIfDetachedHeadLosesCommitsAsync()
    {
        if (CurrentBranch is not { IsDetachedHead: true })
            return true;

        var refs = await new Commands.QueryRefsContainsCommit(FullPath, CurrentBranch.Head).GetResultAsync();
        if (refs.Count == 0)
            return await App.AskConfirmAsync(App.Text("Checkout.WarnLostCommits"));

        return true;
    }

    /// <summary>指定されたSHAのコミットに履歴ビューをナビゲートする。遅延モードではコミット読み込み完了後にナビゲートする。</summary>
    public void NavigateToCommit(string sha, bool isDelayMode = false)
    {
        if (isDelayMode)
        {
            _navigateToCommitDelayed = sha;
        }
        else
        {
            if (IsSearchingCommits)
                IsSearchingCommits = false;
            SelectedViewIndex = 0;
            _histories?.NavigateTo(sha);
        }
    }

    /// <summary>ワーキングコピーのコミットメッセージを設定する。</summary>
    public void SetCommitMessage(string message)
    {
        if (_workingCopy is not null)
            _workingCopy.CommitMessage = message;
    }

    /// <summary>ワーキングコピーのコミットメッセージをクリアする。</summary>
    public void ClearCommitMessage()
    {
        if (_workingCopy is not null)
            _workingCopy.CommitMessage = string.Empty;
    }

    /// <summary>履歴ビューで現在選択中のコミットを取得する。</summary>
    public Models.Commit GetSelectedCommitInHistory()
    {
        return (_histories?.DetailContext as CommitDetail)?.Commit;
    }

    /// <summary>全ての履歴フィルタをクリアし、ブランチツリーとタグのフィルタモードもリセットする。</summary>
    public void ClearHistoryFilters()
    {
        _uiStates.HistoryFilters.Clear();
        HistoryFilterMode = Models.FilterMode.None;

        ResetBranchTreeFilterMode(LocalBranchTrees);
        ResetBranchTreeFilterMode(RemoteBranchTrees);
        ResetTagFilterMode();
        RefreshCommits();
    }

    /// <summary>指定された履歴フィルタを削除し、フィルタモードを更新する。</summary>
    public void RemoveHistoryFilter(Models.HistoryFilter filter)
    {
        if (_uiStates.HistoryFilters.Remove(filter))
        {
            HistoryFilterMode = _uiStates.GetHistoryFilterMode();
            RefreshHistoryFilters(true);
        }
    }

    /// <summary>サイドバーの全セクションとブランチツリーの全フォルダノードを展開する。</summary>
    public void ExpandAllBranchNodes()
    {
        IsLocalBranchGroupExpanded = true;
        IsRemoteGroupExpanded = true;
        IsTagGroupExpanded = true;
        IsSubmoduleGroupExpanded = true;
        IsWorktreeGroupExpanded = true;

        var builder = BuildBranchTree(_branches, _remotes, true);
        LocalBranchTrees = builder.Locals;
        RemoteBranchTrees = builder.Remotes;
        RebuildPinnedBranchTrees();
    }

    /// <summary>サイドバーの全セクションとブランチツリーの全フォルダノードを折りたたむ。</summary>
    public void CollapseAllBranchNodes()
    {
        IsLocalBranchGroupExpanded = false;
        IsRemoteGroupExpanded = false;
        IsTagGroupExpanded = false;
        IsSubmoduleGroupExpanded = false;
        IsWorktreeGroupExpanded = false;

        _uiStates.ExpandedBranchNodesInSideBar = [];

        var builder = BuildBranchTree(_branches, _remotes);
        LocalBranchTrees = builder.Locals;
        RemoteBranchTrees = builder.Remotes;
        RebuildPinnedBranchTrees();
    }

    /// <summary>ブランチツリーノードの展開状態をUI状態に永続化する。フィルタ適用中は無視する。</summary>
    public void UpdateBranchNodeIsExpanded(BranchTreeNode node)
    {
        // _uiStates は null クリアしない方針になったため、Close 済み検出は _isClosed フラグで行う
        if (_isClosed || !string.IsNullOrWhiteSpace(_filter))
            return;

        if (node.IsExpanded)
        {
            if (!_uiStates.ExpandedBranchNodesInSideBar.Contains(node.Path))
                _uiStates.ExpandedBranchNodesInSideBar.Add(node.Path);
        }
        else
        {
            _uiStates.ExpandedBranchNodesInSideBar.Remove(node.Path);
        }
    }

    /// <summary>指定タグの履歴フィルタモードを設定し、フィルタを更新する。</summary>
    public void SetTagFilterMode(Models.Tag tag, Models.FilterMode mode)
    {
        // upstream 26fef126: 手動でフィルターを設定したら「現在のブランチに集中」は自動で解除する。
        TurnOffFocusOnCurrentBranch();

        var changed = _uiStates.UpdateHistoryFilters(tag.Name, Models.FilterType.Tag, mode);
        if (changed)
            RefreshHistoryFilters(true);
    }

    /// <summary>指定ブランチの履歴フィルタモードを設定する。ブランチオブジェクトからノードを検索して委譲する。</summary>
    public void SetBranchFilterMode(Models.Branch branch, Models.FilterMode mode, bool clearExists, bool refresh)
    {
        var node = FindBranchNode(branch.IsLocal ? _localBranchTrees : _remoteBranchTrees, branch.FullName);
        if (node is not null)
            SetBranchFilterMode(node, mode, clearExists, refresh);
    }

    /// <summary>
    /// 指定ブランチツリーノードの履歴フィルタモードを設定する。
    /// ブランチの場合は上流も連動、フォルダの場合は子ブランチのフィルタを削除する。
    /// 親フォルダのフィルタモードもリセットする。
    /// </summary>
    public void SetBranchFilterMode(BranchTreeNode node, Models.FilterMode mode, bool clearExists, bool refresh)
    {
        // upstream 26fef126: 手動でフィルターを設定したら「現在のブランチに集中」は自動で解除する。
        TurnOffFocusOnCurrentBranch();

        var isLocal = node.Path.StartsWith("refs/heads/", StringComparison.Ordinal);
        var tree = isLocal ? _localBranchTrees : _remoteBranchTrees;

        if (clearExists)
        {
            _uiStates.HistoryFilters.Clear();
            HistoryFilterMode = Models.FilterMode.None;
        }

        if (node.Backend is Models.Branch branch)
        {
            var type = isLocal ? Models.FilterType.LocalBranch : Models.FilterType.RemoteBranch;
            var changed = _uiStates.UpdateHistoryFilters(node.Path, type, mode);
            if (!changed)
                return;

            if (isLocal && !string.IsNullOrEmpty(branch.Upstream) && !branch.IsUpstreamGone)
                _uiStates.UpdateHistoryFilters(branch.Upstream, Models.FilterType.RemoteBranch, mode);
        }
        else
        {
            var type = isLocal ? Models.FilterType.LocalBranchFolder : Models.FilterType.RemoteBranchFolder;
            var changed = _uiStates.UpdateHistoryFilters(node.Path, type, mode);
            if (!changed)
                return;

            _uiStates.RemoveBranchFiltersByPrefix(node.Path);
        }

        var parentType = isLocal ? Models.FilterType.LocalBranchFolder : Models.FilterType.RemoteBranchFolder;
        var cur = node;
        do
        {
            var lastSepIdx = cur.Path.LastIndexOf('/');
            if (lastSepIdx <= 0)
                break;

            var parentPath = cur.Path[..lastSepIdx];
            var parent = FindBranchNode(tree, parentPath);
            if (parent is null)
                break;

            _uiStates.UpdateHistoryFilters(parent.Path, parentType, Models.FilterMode.None);
            cur = parent;
        } while (true);

        RefreshHistoryFilters(refresh);
    }

    /// <summary>全変更をスタッシュするダイアログを表示する。autoStartがtrueの場合は即座に実行する。</summary>
    public async Task StashAllAsync(bool autoStart)
    {
        if (!CanCreatePopup())
            return;

        var popup = new StashChanges(this, null);
        if (autoStart)
            await ShowAndStartPopupAsync(popup);
        else
            ShowPopup(popup);
    }

    /// <summary>マージ/リベース/チェリーピックのスキップを実行する。</summary>
    public async Task SkipMergeAsync()
    {
        if (_workingCopy is not null)
            await _workingCopy.SkipMergeAsync();
    }

    /// <summary>マージ/リベース/チェリーピックの中止を実行する。</summary>
    public async Task AbortMergeAsync()
    {
        if (_workingCopy is not null)
            await _workingCopy.AbortMergeAsync();
    }

    /// <summary>指定スコープのカスタムアクション一覧を取得する。グローバルとリポジトリ固有の両方を含む。</summary>
    public List<(Models.CustomAction, CustomActionContextMenuLabel)> GetCustomActions(Models.CustomActionScope scope)
    {
        List<(Models.CustomAction, CustomActionContextMenuLabel)> actions = [];

        foreach (var act in Preferences.Instance.CustomActions)
        {
            if (act.Scope == scope)
                actions.Add((act, new CustomActionContextMenuLabel(act.Name, true)));
        }

        foreach (var act in _settings.CustomActions)
        {
            if (act.Scope == scope)
                actions.Add((act, new CustomActionContextMenuLabel(act.Name, false)));
        }

        return actions;
    }

    /// <summary>
    /// Bisectサブコマンド（start/good/bad/reset等）を実行する。
    /// 完了後にブランチを更新し、HEADにナビゲートする。
    /// </summary>
    public async Task ExecBisectCommandAsync(string subcmd)
    {
        IsBisectCommandRunning = true;

        var log = CreateLog($"Bisect({subcmd})");

        // ロック保持中に MarkBranchesDirtyManually を呼ぶと FSW バッファイベントが解除後に
        // Refresh のキャンセルを引き起こすため、git コマンドのみブロックスコープでロックする。
        bool succ;
        using (_watcher?.Lock())
        {
            succ = await new Commands.Bisect(FullPath, subcmd).Use(log).ExecAsync();
            log.Complete();
        }

        var head = await new Commands.QueryRevisionByRefName(FullPath, "HEAD").GetResultAsync();
        var nlIdx = log.Content.IndexOf('\n');
        var bisectMsg = nlIdx >= 0 ? log.Content[nlIdx..].Trim() : log.Content.Trim();
        if (!succ)
            App.RaiseException(FullPath, bisectMsg);
        else if (log.Content.Contains("is the first bad commit"))
            App.SendNotification(FullPath, bisectMsg);

        MarkBranchesDirtyManually();
        NavigateToCommit(head, true);
        IsBisectCommandRunning = false;
    }

    /// <summary>サブモジュールが存在する可能性があるかを判定する（.gitmodulesの存在とサイズで判断）。
    /// Watcher.Tick は 100ms 周期で呼ばれ、FSW イベント毎にも呼ばれるため、結果を 1 秒 TTL でキャッシュする。
    /// .gitmodules の新規作成・削除が Watcher で検知された場合は <see cref="InvalidateSubmoduleCache"/>
    /// で即時無効化される。</summary>
    public bool MayHaveSubmodules()
    {
        var now = Environment.TickCount64;
        if (_submoduleCacheExpiryTick > now)
            return _submoduleCacheValue;

        var modulesFile = Path.Combine(FullPath, ".gitmodules");
        var info = new FileInfo(modulesFile);
        var result = info.Exists && info.Length > 20;

        _submoduleCacheValue = result;
        _submoduleCacheExpiryTick = now + 1000;   // 1 秒 TTL
        return result;
    }

    /// <summary><see cref="MayHaveSubmodules"/> のキャッシュを即時無効化する。
    /// .gitmodules の作成・削除・更新を Watcher 側で検知したときに呼ぶ。</summary>
    public void InvalidateSubmoduleCache()
    {
        _submoduleCacheExpiryTick = 0;
    }

    // Komorebi: Watcher と Close の CTS 所有権の移動だけを排他する。
    // Cancel の同期コールバックが UI 待ちや再入を伴っても、ロックを保持しない。
    private bool TryRenewCancellation(ref CancellationTokenSource source, out CancellationToken token)
    {
        CancellationTokenSource previous;
        lock (_refreshLock)
        {
            if (_isClosed)
            {
                token = new CancellationToken(true);
                return false;
            }

            previous = source;
            var current = new CancellationTokenSource();
            source = current;
            token = current.Token;
        }

        CancelAndDispose(previous);
        return !_isClosed && !token.IsCancellationRequested;
    }

    private void StopRefreshes()
    {
        CancellationTokenSource[] sources;
        lock (_refreshLock)
        {
            _isClosed = true;
            sources = [_cancellationRefreshBranches, _cancellationRefreshTags,
                _cancellationRefreshWorkingCopyChanges, _cancellationRefreshCommits, _cancellationRefreshStashes];
            _cancellationRefreshBranches = null;
            _cancellationRefreshTags = null;
            _cancellationRefreshWorkingCopyChanges = null;
            _cancellationRefreshCommits = null;
            _cancellationRefreshStashes = null;
        }

        foreach (var source in sources)
            CancelAndDispose(source);
    }

    private static void CancelAndDispose(CancellationTokenSource source)
    {
        if (source is null)
            return;

        try
        {
            source.Cancel();
        }
        finally
        {
            source.Dispose();
        }
    }

    /// <summary>
    /// ブランチとリモートの一覧を非同期で再取得し、ブランチツリーを再構築する。
    /// 前回の取得中タスクがあればキャンセルする。
    /// </summary>
    public void RefreshBranches()
    {
        if (!TryRenewCancellation(ref _cancellationRefreshBranches, out var token))
            return;

        Task.Run(async () =>
        {
            if (_isClosed || token.IsCancellationRequested)
                return;

            var branchesTask = new Commands.QueryBranches(FullPath) { CancellationToken = token }.GetResultAsync();
            var remotesTask = new Commands.QueryRemotes(FullPath) { CancellationToken = token }.GetResultAsync();
            await Task.WhenAll(branchesTask, remotesTask).ConfigureAwait(false);

            var branches = branchesTask.Result;
            var remotes = remotesTask.Result;
            var builder = BuildBranchTree(branches, remotes);

            // 上流 9bdbc660: 以降に UI 反映の完了へ依存する処理は無いので、Invoke で待たず Post する。
            Dispatcher.UIThread.Post(() =>
            {
                if (_isClosed || token.IsCancellationRequested)
                    return;

                Remotes = remotes;
                Branches = branches;
                CurrentBranch = branches.Find(x => x.IsCurrent);
                LocalBranchTrees = builder.Locals;
                RemoteBranchTrees = builder.Remotes;
                RebuildPinnedBranchTrees();
                ValidateHistoryFilters(true);

                var localBranchesCount = 0;
                foreach (var b in branches)
                {
                    if (b.IsLocal && !b.IsDetachedHead)
                        localBranchesCount++;
                }
                LocalBranchesCount = localBranchesCount;

                if (_workingCopy is not null)
                    _workingCopy.HasRemotes = remotes.Count > 0;

                var hasPendingPullOrPush = CurrentBranch?.IsTrackStatusVisible ?? false;
                GetOwnerPage()?.ChangeDirtyState(Models.DirtyState.HasPendingPullOrPush, !hasPendingPullOrPush);
            });

        }, token);
    }

    /// <summary>ワークツリー一覧を非同期で再取得し、UIに反映する。</summary>
    public void RefreshWorktrees()
    {
        // 他の Refresh* と同じく、Close 後に走り出した・完了したタスクは UI に触れない（PITFALLS「Repository.Close」）。
        if (_isClosed)
            return;

        Task.Run(async () =>
        {
            if (_isClosed)
                return;

            var worktrees = await new Commands.Worktree(FullPath).ReadAllAsync().ConfigureAwait(false);
            if (_isClosed)
                return;

            var cleaned = Worktree.Build(FullPath, worktrees);
            Dispatcher.UIThread.Post(() =>
            {
                if (_isClosed)
                    return;

                Worktrees = cleaned;
            });
        });
    }

    /// <summary>
    /// タグ一覧を非同期で再取得し、表示用タグリストを再構築する。
    /// 前回の取得中タスクがあればキャンセルする。
    /// </summary>
    public void RefreshTags()
    {
        if (!TryRenewCancellation(ref _cancellationRefreshTags, out var token))
            return;

        Task.Run(async () =>
        {
            if (_isClosed || token.IsCancellationRequested)
                return;

            var tags = await new Commands.QueryTags(FullPath) { CancellationToken = token }.GetResultAsync().ConfigureAwait(false);
            Dispatcher.UIThread.Post(() =>
            {
                if (_isClosed || token.IsCancellationRequested)
                    return;

                Tags = tags;
                ValidateHistoryFilters(false);
                VisibleTags = BuildVisibleTags();
            });
        }, token);
    }

    /// <summary>
    /// コミット履歴を非同期で再取得し、コミットグラフを再構築する。
    /// フィルタ条件と最大件数を適用する。前回の取得中タスクがあればキャンセルする。
    /// </summary>
    public void RefreshCommits()
    {
        if (!TryRenewCancellation(ref _cancellationRefreshCommits, out var token))
            return;
        var highlighting = GraphHighlighting;

        Task.Run(async () =>
        {
            try
            {
                // Close 後の async タスクは _uiStates / _histories へアクセスする前に早期 return する
                if (_isClosed || token.IsCancellationRequested)
                    return;

                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    if (_isClosed)
                        return;
                    _histories.IsLoading = true;
                });

                if (_isClosed || token.IsCancellationRequested)
                    return;

                var builder = new StringBuilder();
                builder.Append('-').Append(Preferences.Instance.MaxHistoryCommits).Append(' ');

                if (_uiStates.FocusOnCurrentBranch)
                {
                    // upstream 26fef126 / 1b080758: 現在のブランチとその upstream に属するコミットだけを表示する。
                    var upstream = await new Commands.QueryUpstreamOfCurrentBranch(FullPath) { CancellationToken = token }
                        .GetResultAsync()
                        .ConfigureAwait(false);
                    builder.Append(_uiStates.BuildHistoryParamsForCurrentBranch(upstream));
                }
                else
                {
                    builder.Append(_uiStates.BuildHistoryParams(GitDir));
                }

                Models.Logger.Log($"RefreshCommits開始: {FullPath}", Models.LogLevel.Debug);
                var commits = await new Commands.QueryCommits(FullPath, builder.ToString()) { CancellationToken = token }.GetResultAsync().ConfigureAwait(false);
                Models.Logger.Log($"RefreshCommits: {commits.Count}件取得、グラフ解析開始", Models.LogLevel.Debug);

                if (_isClosed || token.IsCancellationRequested)
                    return;

                var graph = Models.CommitGraph.Parse(commits, _uiStates.HistoryShowFlags.HasFlag(Models.HistoryShowFlags.FirstParentOnly), highlighting);

                // bisect情報の収集はgitプロセス起動+ファイルI/Oを伴うため、UIスレッドに入る前に済ませる
                var bisectSnapshot = _histories?.QueryBisectInfo() ?? (null, Models.BisectState.None);

                Dispatcher.UIThread.Post(() =>
                {
                    if (_isClosed || token.IsCancellationRequested)
                        return;

                    if (_histories is not null)
                    {
                        _histories.IsLoading = false;
                        // Graph を先に代入してから Commits を代入する。Commits の setter は SelectedCommits の
                        // PropertyChanged を通じて View の Select → Histories.RefreshGraph を走らせ得るため、
                        // 後から Graph を代入すると、その UI スレッド上の CommitGraph.Parse の結果を捨てて再度 Parse してしまう。
                        // 順序を入れ替え、setter 側で Graph が差し替わった場合はその結果を残して Parse を 1 回にする。
                        // 注意: ReferenceEquals による判定は「Graph の書き手はこのラムダと Histories.RefreshGraph だけ」
                        // という別ファイルをまたぐ不変条件に依存する。将来 Graph の書き手が増えると、
                        // 再解析を誤って省くおそれがある。
                        _histories.Graph = graph;
                        _histories.Commits = commits;
                        if (ReferenceEquals(_histories.Graph, graph) &&
                            (GraphHighlighting != highlighting || GraphHighlighting >= Models.CommitGraphHighlighting.SelectedCommitsOnly))
                            _histories.RefreshGraph();

                        BisectState = _histories.ApplyBisectInfo(bisectSnapshot);

                        if (!string.IsNullOrEmpty(_navigateToCommitDelayed))
                            NavigateToCommit(_navigateToCommitDelayed);
                    }

                    _navigateToCommitDelayed = string.Empty;
                });
            }
            catch (Exception ex)
            {
                Models.Logger.LogException($"RefreshCommits失敗: {FullPath}", ex);
                Dispatcher.UIThread.Post(() =>
                {
                    if (_histories is not null)
                        _histories.IsLoading = false;
                });
            }
        }, token);
    }

    /// <summary>
    /// サブモジュール一覧を非同期で再取得する。
    /// .gitmodulesが存在しない場合はクリアし、変更がある場合のみUIを更新する。
    /// </summary>
    public void RefreshSubmodules()
    {
        // Close 後は何もしない。Close は同期 UI 経路専用の _visibleSubmodules を null にするため、
        // BuildVisibleSubmodules を呼ぶ UI ラムダ内でも _isClosed を確認する（PITFALLS「Repository.Close」）。
        if (_isClosed)
            return;

        if (!MayHaveSubmodules())
        {
            if (_submodules.Count > 0)
            {
                Dispatcher.UIThread.Post(() =>
                {
                    if (_isClosed)
                        return;

                    Submodules = [];
                    VisibleSubmodules = BuildVisibleSubmodules();
                });
            }

            return;
        }

        Task.Run(async () =>
        {
            if (_isClosed)
                return;

            List<Models.Submodule> submodules;
            try
            {
                submodules = await new Commands.QuerySubmodules(FullPath).GetResultAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Models.Logger.LogException($"RefreshSubmodules失敗: {FullPath}", ex);
                return;
            }

            if (_isClosed)
                return;

            // パフォーマンス: 差分比較のための Dictionary 構築と foreach を UI スレッドから外す。
            // 以前は UI スレッド Invoke 内で 2 ループ ＋ Dictionary 構築を行っており、
            // サブモジュールが多い（100+）リポジトリで Watcher ティック毎に UI ジャンクを誘発していた。
            // 現スレッド（Task.Run）で _submodules のスナップショットだけ UI スレッドから取り、
            // 比較処理はここで行い、最終代入のみ UI スレッドで行う。
            List<Models.Submodule> currentSnapshot = null;
            Dispatcher.UIThread.Invoke(() =>
            {
                if (!_isClosed)
                    currentSnapshot = [.. _submodules];
            });

            // Invoke 待ちの間に Close された場合はスナップショットを取らずに終える
            if (currentSnapshot is null)
                return;

            bool hasChanged = currentSnapshot.Count != submodules.Count;
            if (!hasChanged)
            {
                var old = new Dictionary<string, Models.Submodule>(currentSnapshot.Count);
                foreach (var module in currentSnapshot)
                    old[module.Path] = module;

                foreach (var module in submodules)
                {
                    if (!old.TryGetValue(module.Path, out var exist))
                    {
                        hasChanged = true;
                        break;
                    }

                    if (!exist.SHA.Equals(module.SHA, StringComparison.Ordinal) ||
                        !exist.Branch.Equals(module.Branch, StringComparison.Ordinal) ||
                        !exist.URL.Equals(module.URL, StringComparison.Ordinal) ||
                        exist.Status != module.Status)
                    {
                        hasChanged = true;
                        break;
                    }
                }
            }

            if (!hasChanged)
                return;

            Dispatcher.UIThread.Post(() =>
            {
                if (_isClosed)
                    return;

                Submodules = submodules;
                VisibleSubmodules = BuildVisibleSubmodules();
            });
        });
    }

    /// <summary>
    /// ワーキングコピーの変更一覧を非同期で再取得する。
    /// ベアリポジトリの場合は何もしない。前回の取得中タスクがあればキャンセルする。
    /// </summary>
    public void RefreshWorkingCopyChanges()
    {
        if (IsBare)
            return;

        if (!TryRenewCancellation(ref _cancellationRefreshWorkingCopyChanges, out var token))
            return;
        // 2回目以降の QueryLocalChanges は noOptionalLocks=true で optional locks を取得しない。
        // これは意図的で、FSW 連打時の index.lock 競合を避けるための最適化（初回のみ index 更新を許可）。
        var noOptionalLocks = Interlocked.Add(ref _queryLocalChangesTimes, 1) > 1;

        Task.Run(async () =>
        {
            try
            {
                // Close 後の async タスクは _uiStates へアクセスする前に早期 return
                if (_isClosed || token.IsCancellationRequested)
                    return;

                var changes = await new Commands.QueryLocalChanges(FullPath, _uiStates.IncludeUntrackedInLocalChanges, noOptionalLocks)
                {
                    CancellationToken = token,
                }
                    .GetResultAsync()
                    .ConfigureAwait(false);

                // _workingCopy も null クリアしない方針なので _isClosed で判定
                if (_isClosed || token.IsCancellationRequested)
                    return;

                changes.Sort((l, r) => Models.NumericSort.Compare(l.Path, r.Path));
                _workingCopy.SetData(changes, token);

                Dispatcher.UIThread.Post(() =>
                {
                    if (_isClosed || token.IsCancellationRequested)
                        return;

                    LocalChangesCount = changes.Count;
                    OnPropertyChanged(nameof(InProgressContext));
                    GetOwnerPage()?.ChangeDirtyState(Models.DirtyState.HasLocalChanges, changes.Count == 0);
                });
            }
            catch (Exception ex)
            {
                Models.Logger.LogException($"RefreshWorkingCopyChanges失敗: {FullPath}", ex);
            }
        }, token);
    }

    /// <summary>
    /// スタッシュ一覧を非同期で再取得する。
    /// ベアリポジトリの場合は何もしない。前回の取得中タスクがあればキャンセルする。
    /// </summary>
    public void RefreshStashes()
    {
        if (IsBare)
            return;

        if (!TryRenewCancellation(ref _cancellationRefreshStashes, out var token))
            return;

        Task.Run(async () =>
        {
            try
            {
                if (_isClosed || token.IsCancellationRequested)
                    return;

                var stashes = await new Commands.QueryStashes(FullPath) { CancellationToken = token }.GetResultAsync().ConfigureAwait(false);
                Dispatcher.UIThread.Post(() =>
                {
                    if (_isClosed || token.IsCancellationRequested)
                        return;

                    if (_stashesPage is not null)
                        _stashesPage.Stashes = stashes;

                    StashesCount = stashes.Count;
                });
            }
            catch (Exception ex)
            {
                Models.Logger.LogException($"RefreshStashes失敗: {FullPath}", ex);
            }
        }, token);
    }

    /// <summary>履歴表示フラグ（First Parent Only等）をトグルする。</summary>
    public void ToggleHistoryShowFlag(Models.HistoryShowFlags flag)
    {
        if (_uiStates.HistoryShowFlags.HasFlag(flag))
            HistoryShowFlags -= flag;
        else
            HistoryShowFlags |= flag;
    }

    /// <summary>新しいブランチ作成ダイアログを表示する。初回コミット前はエラーを表示する。</summary>
    public void CreateNewBranch()
    {
        if (_currentBranch is null)
        {
            App.RaiseException(FullPath, App.Text("Error.NoBranchBeforeFirstCommit"));
            return;
        }

        if (CanCreatePopup())
            ShowPopup(new CreateBranch(this, _currentBranch));
    }

    /// <summary>
    /// 指定ブランチをチェックアウトする。
    /// ローカルブランチがワークツリーに紐付いている場合はワークツリーを開く。
    /// リモートブランチの場合はローカル追跡ブランチがあればそちらを使用し、
    /// なければ新規ブランチ作成ダイアログを表示する。
    /// </summary>
    public async Task CheckoutBranchAsync(Models.Branch branch)
    {
        if (branch.IsLocal)
        {
            var worktree = _worktrees.Find(x => x.IsAttachedTo(branch));
            if (worktree is not null)
            {
                OpenWorktree(worktree);
                return;
            }
        }

        if (IsBare)
            return;

        if (!CanCreatePopup())
            return;

        if (branch.IsLocal)
        {
            await ShowAndStartPopupAsync(new Checkout(this, branch));
        }
        else
        {
            foreach (var b in _branches)
            {
                if (b.IsLocal &&
                    string.Equals(b.Upstream, branch.FullName, StringComparison.Ordinal) &&
                    b.Ahead.Count == 0)
                {
                    if (b.Behind.Count > 0)
                        ShowPopup(new CheckoutAndFastForward(this, b, branch));
                    else if (!b.IsCurrent)
                        await CheckoutBranchAsync(b);

                    return;
                }
            }

            ShowPopup(new CreateBranch(this, branch));
        }
    }

    /// <summary>指定タグのコミットを取得し、そのコミットに基づいてブランチをチェックアウトする。</summary>
    public async Task CheckoutTagAsync(Models.Tag tag)
    {
        var c = await new Commands.QuerySingleCommit(FullPath, tag.SHA).GetResultAsync();
        if (c is not null && _histories is not null)
            await _histories.CheckoutBranchByCommitAsync(c);
    }

    /// <summary>ブランチ削除の確認ダイアログを表示する。</summary>
    public void DeleteBranch(Models.Branch branch)
    {
        if (CanCreatePopup())
            ShowPopup(new DeleteBranch(this, branch));
    }

    /// <summary>複数ブランチの一括削除確認ダイアログを表示する。</summary>
    public void DeleteMultipleBranches(List<Models.Branch> branches, bool isLocal)
    {
        if (CanCreatePopup())
            ShowPopup(new DeleteMultipleBranches(this, branches, isLocal));
    }

    /// <summary>複数ブランチのマージダイアログを表示する。</summary>
    public void MergeMultipleBranches(List<Models.Branch> branches)
    {
        if (CanCreatePopup())
            ShowPopup(new MergeMultiple(this, branches));
    }

    /// <summary>新しいタグ作成ダイアログを表示する。初回コミット前はエラーを表示する。</summary>
    public void CreateNewTag()
    {
        if (_currentBranch is null)
        {
            App.RaiseException(FullPath, App.Text("Error.NoBranchBeforeFirstCommit"));
            return;
        }

        if (CanCreatePopup())
            ShowPopup(new CreateTag(this, _currentBranch));
    }

    /// <summary>タグ削除の確認ダイアログを表示する。</summary>
    public void DeleteTag(Models.Tag tag)
    {
        if (CanCreatePopup())
            ShowPopup(new DeleteTag(this, tag));
    }

    /// <summary>リモート追加ダイアログを表示する。</summary>
    public void AddRemote()
    {
        if (CanCreatePopup())
            ShowPopup(new AddRemote(this));
    }

    /// <summary>リモート削除の確認ダイアログを表示する。</summary>
    public void DeleteRemote(Models.Remote remote)
    {
        if (CanCreatePopup())
            ShowPopup(new DeleteRemote(this, remote));
    }

    /// <summary>サブモジュール追加ダイアログを表示する。</summary>
    public void AddSubmodule()
    {
        if (CanCreatePopup())
            ShowPopup(new AddSubmodule(this));
    }

    /// <summary>サブモジュール更新ダイアログを表示する。</summary>
    public void UpdateSubmodules()
    {
        if (CanCreatePopup())
            ShowPopup(new UpdateSubmodules(this, null));
    }

    /// <summary>
    /// 更新可能なサブモジュールを自動更新する。
    /// 設定で確認が有効な場合は確認ダイアログを表示する。
    /// </summary>
    public async Task AutoUpdateSubmodulesAsync(Models.ICommandLog log)
    {
        // Pull/Checkout などの実行中にタブを閉じると Close() が _settings を null にする（PITFALLS「Repository.Close」）。
        // async タスクは _isClosed で早期 return し、呼び出し元（ポップアップ）は例外にならず自動スタッシュの復元へ進める。
        // _settings は await をまたいで参照しないよう、閉じられていない時点の値をローカルへ取っておく。
        var settings = _settings;
        if (_isClosed || settings is null)
            return;

        var submodules = await new Commands.QueryUpdatableSubmodules(FullPath, false).GetResultAsync();
        if (_isClosed || submodules.Count == 0)
            return;

        do
        {
            if (settings.AskBeforeAutoUpdatingSubmodules)
            {
                var builder = new StringBuilder();
                builder.Append("\n\n");
                foreach (var s in submodules)
                    builder.Append("- ").Append(s).Append('\n');
                builder.Append("\n");

                var msg = App.Text("Checkout.WarnUpdatingSubmodules", builder.ToString());
                var shouldContinue = await App.AskConfirmAsync(msg, Models.ConfirmButtonType.YesNo);
                if (!shouldContinue || _isClosed)
                    break;
            }

            await new Commands.Submodule(FullPath)
                .Use(log)
                .UpdateAsync(submodules, false, settings.EnableRecursiveWhenAutoUpdatingSubmodules, false);
        } while (false);
    }

    /// <summary>指定サブモジュールを新しいタブで開く。リポジトリノードが未登録の場合は自動作成する。</summary>
    public void OpenSubmodule(string submodule)
    {
        var selfPage = GetOwnerPage();
        if (selfPage is null)
            return;

        var root = Path.GetFullPath(Path.Combine(FullPath, submodule));
        App.GetLauncher().OpenSubRepository(selfPage, root);
    }

    /// <summary>ワークツリー追加ダイアログを表示する。</summary>
    public void AddWorktree()
    {
        if (CanCreatePopup())
            ShowPopup(new AddWorktree(this));
    }

    /// <summary>不要なワークツリーのプルーン（削除）を実行する。</summary>
    public async Task PruneWorktreesAsync()
    {
        if (CanCreatePopup())
            await ShowAndStartPopupAsync(new PruneWorktrees(this));
    }

    /// <summary>指定ワークツリーを新しいタブで開く。現在のワークツリーの場合は何もしない。</summary>
    public void OpenWorktree(Worktree worktree)
    {
        if (worktree.IsCurrent)
            return;

        var node = Preferences.Instance.FindNode(worktree.FullPath) ??
            new RepositoryNode
            {
                Id = worktree.FullPath,
                Name = Path.GetFileName(worktree.FullPath),
                Bookmark = 0,
                IsRepository = true,
            };

        App.GetLauncher().OpenRepositoryInTab(node, null);
    }

    /// <summary>指定ワークツリーをロックし、誤削除を防止する。</summary>
    public async Task LockWorktreeAsync(Worktree worktree)
    {
        using var lockWatcher = _watcher?.Lock();
        var log = CreateLog("Lock Worktree");
        var succ = await new Commands.Worktree(FullPath).Use(log).LockAsync(worktree.FullPath);
        if (succ)
            worktree.IsLocked = true;
        log.Complete();
    }

    /// <summary>指定ワークツリーのロックを解除する。</summary>
    public async Task UnlockWorktreeAsync(Worktree worktree)
    {
        using var lockWatcher = _watcher?.Lock();
        var log = CreateLog("Unlock Worktree");
        var succ = await new Commands.Worktree(FullPath).Use(log).UnlockAsync(worktree.FullPath);
        if (succ)
            worktree.IsLocked = false;
        log.Complete();
    }

    /// <summary>
    /// 優先OpenAIサービスのリストを取得する。
    /// リポジトリ固有の設定があればそれを優先し、なければ全サービスを返す。
    /// </summary>
    public List<AI.Service> GetPreferredOpenAIServices()
    {
        var services = Preferences.Instance.OpenAIServices;
        if (services is null || services.Count == 0)
            return [];

        if (services.Count == 1)
            return [services[0]];

        var preferred = _settings.PreferredOpenAIService;
        List<AI.Service> all = [];
        foreach (var service in services)
        {
            if (service.Name.Equals(preferred, StringComparison.Ordinal))
                return [service];

            all.Add(service);
        }

        return all;
    }

    /// <summary>全変更の破棄確認ダイアログを表示する。</summary>
    public void DiscardAllChanges()
    {
        if (CanCreatePopup())
            ShowPopup(new Discard(this));
    }

    /// <summary>全スタッシュのクリア確認ダイアログを表示する。</summary>
    public void ClearStashes()
    {
        if (CanCreatePopup())
            ShowPopup(new ClearStashes(this));
    }

    /// <summary>
    /// 指定コミットをパッチファイルとして保存する。
    /// ファイル名はインデックスとコミットサブジェクトから安全な文字列を生成する。
    /// </summary>
    public async Task<bool> SaveCommitAsPatchAsync(Models.Commit commit, string folder, int index = 0)
    {
        HashSet<char> ignoredChars = ['/', '\\', ':', ',', '*', '?', '\"', '<', '>', '|', '`', '$', '^', '%', '[', ']', '+', '-'];
        var builder = new StringBuilder();
        builder.Append(index.ToString("D4"));
        builder.Append('-');

        var chars = commit.Subject.ToCharArray();
        var len = 0;
        foreach (var c in chars)
        {
            if (!ignoredChars.Contains(c))
            {
                if (c == ' ' || c == '\t')
                    builder.Append('-');
                else
                    builder.Append(c);

                len++;

                if (len >= 48)
                    break;
            }
        }
        builder.Append(".patch");

        var saveTo = Path.Combine(folder, builder.ToString());
        var log = CreateLog("Save Commit as Patch");
        var succ = await new Commands.FormatPatch(FullPath, commit.SHA, saveTo).Use(log).ExecAsync();
        log.Complete();
        return succ;
    }

    /// <summary>このリポジトリが表示されているランチャーページを取得する。見つからない場合はnull。</summary>
    private LauncherPage GetOwnerPage()
    {
        var launcher = App.GetLauncher();
        if (launcher is null)
            return null;

        foreach (var page in launcher.Pages)
        {
            if (page.Node.Id.Equals(FullPath))
                return page;
        }

        return null;
    }

    /// <summary>
    /// ブランチとリモートからブランチツリーを構築する。
    /// フィルタが設定されている場合はフィルタに一致するブランチのみを含める。
    /// 構築後にフィルタモードを適用する。
    /// </summary>
    private BranchTreeNode.Builder BuildBranchTree(List<Models.Branch> branches, List<Models.Remote> remotes, bool forceExpanded = false)
    {
        var builder = new BranchTreeNode.Builder(_uiStates.LocalBranchSortMode, _uiStates.RemoteBranchSortMode);
        var filter = _filter?.Trim();
        if (string.IsNullOrEmpty(filter))
        {
            if (!forceExpanded)
                builder.SetExpandedNodes(_uiStates.ExpandedBranchNodesInSideBar);
            builder.Run(branches, remotes, forceExpanded);

            // 再構築後のツリーから実際に展開されているパスを収集して保存する。
            // IsCurrentによる自動展開も含め、存在しないパスは自然に除外される。
            List<string> expanded = [];
            BranchTreeNode.Builder.CollectExpandedPaths(builder.Locals, expanded);
            BranchTreeNode.Builder.CollectExpandedPaths(builder.Remotes, expanded);
            _uiStates.ExpandedBranchNodesInSideBar = expanded;
        }
        else
        {
            List<Models.Branch> visibles = [];
            foreach (var b in branches)
            {
                if (b.FullName.Contains(filter, StringComparison.OrdinalIgnoreCase))
                    visibles.Add(b);
            }

            builder.Run(visibles, remotes, true);
        }

        var filterMap = _uiStates.GetHistoryFiltersMap();
        UpdateBranchTreeFilterMode(builder.Locals, filterMap);
        UpdateBranchTreeFilterMode(builder.Remotes, filterMap);
        return builder;
    }

    /// <summary>
    /// 表示用タグコレクションを構築する。
    /// ソートモードに応じてソートし、フィルタを適用後、ツリーまたはリスト形式で返す。
    /// </summary>
    private object BuildVisibleTags()
    {
        switch (_uiStates.TagSortMode)
        {
            case Models.TagSortMode.CreatorDate:
                _tags.Sort((l, r) => r.CreatorDate.CompareTo(l.CreatorDate));
                break;
            default:
                _tags.Sort((l, r) => Models.NumericSort.Compare(l.Name, r.Name));
                break;
        }

        List<Models.Tag> visible = [];
        var filter = _filter?.Trim();
        if (string.IsNullOrEmpty(filter))
        {
            visible.AddRange(_tags);
        }
        else
        {
            foreach (var t in _tags)
            {
                if (t.Name.Contains(filter, StringComparison.OrdinalIgnoreCase))
                    visible.Add(t);
            }
        }

        var filterMap = _uiStates.GetHistoryFiltersMap();
        UpdateTagFilterMode(filterMap);

        if (_uiStates.ShowTagsAsTree)
        {
            var tree = TagCollectionAsTree.Build(visible, _visibleTags as TagCollectionAsTree);
            foreach (var node in tree.Tree)
                node.UpdateFilterMode(filterMap);
            return tree;
        }
        else
        {
            var list = new TagCollectionAsList(visible);
            foreach (var item in list.TagItems)
                item.FilterMode = filterMap.GetValueOrDefault(item.Tag.Name, Models.FilterMode.None);
            return list;
        }
    }

    /// <summary>
    /// 表示用サブモジュールコレクションを構築する。
    /// フィルタを適用後、ツリーまたはリスト形式で返す。
    /// </summary>
    private object BuildVisibleSubmodules()
    {
        List<Models.Submodule> visible = [];
        var filter = _filter?.Trim();
        if (string.IsNullOrEmpty(filter))
        {
            visible.AddRange(_submodules);
        }
        else
        {
            foreach (var s in _submodules)
            {
                if (s.Path.Contains(filter, StringComparison.OrdinalIgnoreCase))
                    visible.Add(s);
            }
        }

        if (_uiStates.ShowSubmodulesAsTree)
            return SubmoduleCollectionAsTree.Build(visible, _visibleSubmodules as SubmoduleCollectionAsTree);
        else
            return new SubmoduleCollectionAsList() { Submodules = visible };
    }

    /// <summary>履歴フィルタモードを更新し、refreshがtrueの場合はブランチツリー・タグ・コミットを再描画する。</summary>
    private void RefreshHistoryFilters(bool refresh)
    {
        HistoryFilterMode = _uiStates.GetHistoryFilterMode();
        if (!refresh)
            return;

        var map = _uiStates.GetHistoryFiltersMap();
        UpdateBranchTreeFilterMode(LocalBranchTrees, map);
        UpdateBranchTreeFilterMode(RemoteBranchTrees, map);
        UpdateTagFilterMode(map);
        RefreshCommits();
    }

    /// <summary>ブランチツリーの各ノードにフィルタモードを再帰的に適用する。</summary>
    private static void UpdateBranchTreeFilterMode(List<BranchTreeNode> nodes, Dictionary<string, Models.FilterMode> map)
    {
        foreach (var node in nodes)
        {
            var mode = map.GetValueOrDefault(node.Path, Models.FilterMode.None);
            if (node.FilterMode != mode)
                node.FilterMode = mode;

            if (!node.IsBranch)
                UpdateBranchTreeFilterMode(node.Children, map);
        }
    }

    /// <summary>タグのフィルタモードを更新する（ツリー形式またはリスト形式に対応）。</summary>
    private void UpdateTagFilterMode(Dictionary<string, Models.FilterMode> map)
    {
        if (VisibleTags is TagCollectionAsTree tree)
        {
            foreach (var node in tree.Tree)
                node.UpdateFilterMode(map);
        }
        else if (VisibleTags is TagCollectionAsList list)
        {
            foreach (var item in list.TagItems)
                item.FilterMode = map.GetValueOrDefault(item.Tag.Name, Models.FilterMode.None);
        }
    }

    /// <summary>ブランチツリーの全ノードのフィルタモードをNoneに再帰的にリセットする。</summary>
    private static void ResetBranchTreeFilterMode(List<BranchTreeNode> nodes)
    {
        foreach (var node in nodes)
        {
            node.FilterMode = Models.FilterMode.None;
            if (!node.IsBranch)
                ResetBranchTreeFilterMode(node.Children);
        }
    }

    /// <summary>全タグのフィルタモードをNoneにリセットする（ツリー形式またはリスト形式に対応）。</summary>
    private void ResetTagFilterMode()
    {
        if (VisibleTags is TagCollectionAsTree tree)
        {
            Dictionary<string, Models.FilterMode> filters = [];
            foreach (var node in tree.Tree)
                node.UpdateFilterMode(filters);
        }
        else if (VisibleTags is TagCollectionAsList list)
        {
            foreach (var item in list.TagItems)
                item.FilterMode = Models.FilterMode.None;
        }
    }

    /// <summary>指定パスに一致するブランチツリーノードを再帰的に検索する。見つからない場合はnull。</summary>
    private static BranchTreeNode FindBranchNode(List<BranchTreeNode> nodes, string path)
    {
        if (string.IsNullOrEmpty(path))
            return null;

        foreach (var node in nodes)
        {
            if (node.Path.Equals(path, StringComparison.Ordinal))
                return node;

            if (path.StartsWith(node.Path, StringComparison.Ordinal))
            {
                var founded = FindBranchNode(node.Children, path);
                if (founded is not null)
                    return founded;
            }
        }

        return null;
    }

    /// <summary>
    /// リモート単位の自動 fetch 設定を更新する。
    /// </summary>
    public async Task ToggleAutoFetchOnRemoteAsync(Models.Remote remote)
    {
        var disabled = !remote.DisableAutoFetch;
        if (await new Commands.Config(FullPath).SetAsync($"remote.{remote.Name}.disableautofetch", disabled ? "true" : "false"))
            remote.DisableAutoFetch = disabled;
    }

    /// <summary>
    /// UI スレッド上で 1 回分の自動フェッチを実行する。
    /// <see cref="AutoFetchService"/> から呼び出される。インターバル判定はサービス側で行うため、
    /// ここではリポジトリ固有の安全条件（クローズ中・ロックファイル・ポップアップ中・リモート無し）のみチェックする。
    /// </summary>
    public async Task RunAutoFetchAsync()
    {
        // _uiStates は null クリアしない方針になったため、Close 済み検出は _isClosed フラグで行う
        if (_isClosed)
            return;

        if (!CanCreatePopup())
            return;

        var lockFile = Path.Combine(GitDir, "index.lock");
        if (File.Exists(lockFile))
            return;

        List<string> remotes = [];
        foreach (var r in _remotes)
        {
            if (!r.DisableAutoFetch)
                remotes.Add(r.Name);
        }

        if (remotes.Count == 0)
            return;

        CommandLog log = null;
        IsAutoFetching = true;
        try
        {
            log = CreateLog("Auto-Fetch");

            if (_uiStates.FetchAllRemotes)
            {
                foreach (var remote in remotes)
                    await new Commands.Fetch(FullPath, remote).Use(log).RunAsync();
            }
            else
            {
                var remote = !string.IsNullOrEmpty(_settings.DefaultRemote) ?
                    remotes.Find(x => x.Equals(_settings.DefaultRemote, StringComparison.Ordinal)) :
                    remotes[0];

                if (!string.IsNullOrEmpty(remote))
                    await new Commands.Fetch(FullPath, remote).Use(log).RunAsync();
            }
        }
        catch (Exception ex)
        {
            // autofetch の失敗は UI の操作性を損なわないよう処理を続けるが、原因調査のため警告を残す（今までは握り潰し）。
            // タブを閉じた直後の競合による例外は想定内なので記録しない。
            if (!_isClosed)
                Models.Logger.Log($"自動 fetch に失敗: {FullPath} - {ex.Message}", Models.LogLevel.Warning);
        }
        finally
        {
            // 例外経路でも IsAutoFetching を必ず戻す。true のまま固着すると CanCreatePopup() が false を返し
            // ポップアップが永久に開けなくなるため critical。
            IsAutoFetching = false;
            log?.Complete();
        }
    }

    private readonly string _gitCommonDir = null;                                    // 共有gitディレクトリパス（worktree用）
    private Models.RepositorySettings _settings = null;                                // リポジトリ固有設定
    private Models.RepositoryUIStates _uiStates = null;                                // UI状態（フィルタ、展開状態等）
    private Models.FilterMode _historyFilterMode = Models.FilterMode.None;             // 履歴フィルタモード
    private bool _hasAllowedSignersFile = false;                                       // GPG許可署名者ファイルの存在フラグ
    private long _queryLocalChangesTimes = 0;                                          // ローカル変更クエリの実行回数（Interlocked.Add のオーバーロード型に合わせ long）

    private Models.Watcher _watcher = null;                                            // ファイルシステム監視
    private Histories _histories = null;                                               // 履歴ビューVM
    private WorkingCopy _workingCopy = null;                                           // ワーキングコピーVM
    private StashesPage _stashesPage = null;                                           // スタッシュページVM
    // volatile で別スレッドからの可視性を保証。
    // UI スレッドで Close() が `_isClosed = true` をセットし、Task.Run 上で動く Refresh* タスクが
    // バックグラウンドスレッドから `if (_isClosed)` を読む。x86 では強メモリモデルで実害は出にくいが、
    // ARM64 (win-arm64/linux-arm64/macOS-arm64) では reorder で stale read する経路があり得るため明示。
    private volatile bool _isClosed = false;                                           // Close() 済み判定フラグ (race-safe な sentinel)
    private object _selectedView = null;                                               // 現在表示中のビューVM（ContentControl用）
    private int _selectedViewIndex = 0;                                                // 選択中のビューインデックス

    private int _localBranchesCount = 0;                                               // ローカルブランチ数
    private int _localChangesCount = 0;                                                // ローカル変更数
    private int _stashesCount = 0;                                                     // スタッシュ数

    private bool _isSearchingCommits = false;                                          // コミット検索中フラグ
    private SearchCommitContext _searchCommitContext = null;                            // コミット検索コンテキスト

    private string _filter = string.Empty;                                             // サイドバーフィルタ文字列
    private List<Models.Remote> _remotes = [];                                         // リモート一覧
    private List<Models.Branch> _branches = [];                                        // ブランチ一覧
    // パフォーマンス: O(1)ルックアップ辞書（Remotes/Branches更新時に自動再構築）
    private Dictionary<string, Models.Remote> _remoteByName = [];
    private Dictionary<string, Models.Branch> _localBranchByName = [];
    private Dictionary<string, Models.Branch> _branchByFriendlyName = [];
    private Dictionary<string, Models.Branch> _branchByFullName = [];
    private Models.Branch _currentBranch = null;                                       // 現在のブランチ
    private List<BranchTreeNode> _localBranchTrees = [];                               // ローカルブランチツリー
    private List<BranchTreeNode> _remoteBranchTrees = [];                              // リモートブランチツリー
    private List<BranchTreeNode> _pinnedBranchTrees = [];                              // ピン留めブランチ（サイドバー上部）
    private bool _hasPinnedBranches = false;                                           // 表示対象のピン留めブランチがあるか
    private List<Worktree> _worktrees = [];                                            // ワークツリー一覧
    private List<Models.Tag> _tags = [];                                               // タグ一覧
    private object _visibleTags = null;                                                // 表示用タグコレクション
    private List<Models.Submodule> _submodules = [];                                   // サブモジュール一覧
    private object _visibleSubmodules = null;                                          // 表示用サブモジュールコレクション
    private string _navigateToCommitDelayed = string.Empty;                            // 遅延ナビゲーション先コミットSHA

    private bool _isAutoFetching = false;                                              // 自動フェッチ実行中フラグ
    // 自動フェッチタイマーは AutoFetchService に移行（グローバル 1 本化）

    private Models.BisectState _bisectState = Models.BisectState.None;                 // Bisect状態
    private bool _isBisectCommandRunning = false;                                      // Bisectコマンド実行中フラグ

    private System.Threading.Timer _filterDebounceTimer = null;                          // フィルタデバウンスタイマー
    private readonly System.Threading.Lock _refreshLock = new();                       // lock 文専用（Monitor.* 不使用）
    private CancellationTokenSource _cancellationRefreshBranches = null;               // ブランチ更新キャンセルトークン
    private CancellationTokenSource _cancellationRefreshTags = null;                   // タグ更新キャンセルトークン
    private CancellationTokenSource _cancellationRefreshWorkingCopyChanges = null;     // ワーキングコピー更新キャンセルトークン
    private CancellationTokenSource _cancellationRefreshCommits = null;                // コミット更新キャンセルトークン
    private CancellationTokenSource _cancellationRefreshStashes = null;                // スタッシュ更新キャンセルトークン

    // MayHaveSubmodules() のキャッシュ。Watcher.Tick の高頻度呼び出しで毎回 FileInfo を new する
    // コストを避けるため 1 秒 TTL でキャッシュする。キャッシュミス時のみディスク I/O が走る。
    private bool _submoduleCacheValue;
    private long _submoduleCacheExpiryTick;
    private void ValidateHistoryFilters(bool forBranch)
    {
        if (_historyFilterMode == Models.FilterMode.None)
            return;

        HashSet<string> set = new(StringComparer.Ordinal);

        if (forBranch)
        {
            foreach (var b in _branches)
                set.Add(b.FullName);

            foreach (var f in _uiStates.HistoryFilters)
            {
                if (f.Type is Models.FilterType.LocalBranch or Models.FilterType.RemoteBranch)
                    f.IsValid = set.Contains(f.Pattern);
            }
        }
        else
        {
            foreach (var t in _tags)
                set.Add(t.Name);

            foreach (var f in _uiStates.HistoryFilters)
            {
                if (f.Type is Models.FilterType.Tag)
                    f.IsValid = set.Contains(f.Pattern);
            }
        }
    }


}
