// nullable 移行未実施。1 ファイルずつ null 注釈を入れてこの 2 行を削除していく。
#nullable disable warnings
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

using Avalonia.Threading;

using CommunityToolkit.Mvvm.ComponentModel;

namespace Komorebi.ViewModels;

/// <summary>
/// 管理外（unmanaged）リポジトリの最小限の情報を <c>$GIT_DIR/sourcegit.node</c> に永続化するための入れ物。
/// worktree/submodule のようにワークスペースに登録されないリポジトリでも、
/// ブックマークとフレンドリー名だけは gitディレクトリ側に保存して次回オープン時に復元する。
/// </summary>
public class RepositoryNodeMinimalInfo
{
    /// <summary>ユーザーが設定した表示名。</summary>
    public string FriendlyName { get; set; } = string.Empty;

    /// <summary>ブックマークのインデックス。</summary>
    public int Bookmark { get; set; } = 0;
}

/// <summary>
/// リポジトリツリー内のノード（リポジトリまたはグループフォルダ）を表すViewModel。
/// ウェルカム画面やランチャーのサイドバーに表示されるツリー構造の各項目を管理する。
/// </summary>
public class RepositoryNode : ObservableObject
{
    /// <summary>
    /// リモート 1 件あたりの ls-remote タイムアウト時間。接続・TLS・SSH handshake の合計上限。
    /// </summary>
    private static readonly TimeSpan ReachabilityCheckTimeout = TimeSpan.FromSeconds(15);

    /// <summary>
    /// ノードの一意識別子。リポジトリの場合はフルパス、グループの場合はグループ名。
    /// パス区切り文字は正規化され、末尾のスラッシュは除去される。
    /// </summary>
    public string Id
    {
        get => _id;
        set
        {
            var normalized = value.Replace('\\', '/').TrimEnd('/');
            SetProperty(ref _id, normalized);
        }
    }

    /// <summary>
    /// ノードの表示名。UIに表示されるリポジトリ名またはグループ名。
    /// </summary>
    public string Name
    {
        get => _name;
        set => SetProperty(ref _name, value);
    }

    /// <summary>
    /// ブックマークのインデックス。色分け用のブックマーク識別子（0はブックマークなし）。
    /// </summary>
    public int Bookmark
    {
        get => _bookmark;
        set => SetProperty(ref _bookmark, value);
    }

    /// <summary>
    /// このノードがリポジトリかどうか。falseの場合はグループフォルダ。
    /// </summary>
    public bool IsRepository
    {
        get => _isRepository;
        set => SetProperty(ref _isRepository, value);
    }

    /// <summary>
    /// このノードがワークスペースに登録されない「管理外」リポジトリ（worktree/submoduleを
    /// コマンドライン等から直接開いた場合など）かどうか。true の場合、ブックマークとフレンドリー名は
    /// <c>preference.json</c> ではなく <c>$GIT_DIR/sourcegit.node</c> に保存する。JSON保存対象外。
    /// </summary>
    [JsonIgnore]
    public bool IsUnmanaged
    {
        get;
        set;
    } = false;

    /// <summary>
    /// ツリー上でこのノードが展開されているかどうか。
    /// </summary>
    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetProperty(ref _isExpanded, value);
    }

    /// <summary>
    /// 検索フィルタリング時の表示/非表示状態。JSON保存対象外。
    /// </summary>
    [JsonIgnore]
    public bool IsVisible
    {
        get => _isVisible;
        set => SetProperty(ref _isVisible, value);
    }

    /// <summary>
    /// リポジトリのパスが存在しない場合にtrueを返す。無効なリポジトリの検出に使用。
    /// </summary>
    [JsonIgnore]
    public bool IsInvalid
    {
        get => _isRepository && !Directory.Exists(_id);
    }

    /// <summary>
    /// ツリー内のネスト深度。UIのインデント表示に使用。JSON保存対象外。
    /// </summary>
    [JsonIgnore]
    public int Depth
    {
        get;
        set;
    } = 0;

    /// <summary>
    /// リポジトリの現在のステータス（未コミットの変更数など）。
    /// </summary>
    public Models.RepositoryStatus Status
    {
        get => _status;
        set => SetProperty(ref _status, value);
    }

    /// <summary>
    /// リモートの到達可能性状態。Welcome 画面のバッジ表示に使用する。
    /// 前回スキャン結果を保持して次回起動時の初期表示に使う目的で JSON に保存する。
    /// スキャン中は値を変更せず、完了時に最終結果で直接上書きする（Checking 状態は未使用）。
    /// </summary>
    public Models.RemoteReachability RemoteReachability
    {
        get => _remoteReachability;
        set => SetProperty(ref _remoteReachability, value);
    }

    /// <summary>
    /// 直近のスキャンで到達不可だったリモート名のカンマ区切り文字列。ツールチップ表示用。
    /// プライバシー配慮のため JSON 保存対象外。内部サーバー名などのプライベートな情報を含む可能性があるため
    /// preference.json には残さない（バッジの色は <see cref="RemoteReachability"/> のみで復元する）。
    /// </summary>
    [JsonIgnore]
    public string UnreachableRemotesText
    {
        get => _unreachableRemotesText;
        set => SetProperty(ref _unreachableRemotesText, value);
    }

    /// <summary>
    /// 子ノードのリスト。グループフォルダの場合に子リポジトリやサブグループを保持する。
    /// </summary>
    public List<RepositoryNode> SubNodes
    {
        get;
        set;
    } = [];

    /// <summary>
    /// ノードを開く。リポジトリの場合は新しいタブで開き、グループの場合は全子ノードを再帰的に開く。
    /// </summary>
    public void Open()
    {
        if (IsRepository)
        {
            App.GetLauncher().OpenRepositoryInTab(this, null);
            return;
        }

        foreach (var subNode in SubNodes)
            subNode.Open();
    }

    /// <summary>
    /// ノードの編集ダイアログを表示する。名前やパスの変更が可能。
    /// </summary>
    public void Edit()
    {
        var activePage = App.GetLauncher().ActivePage;
        if (activePage is not null && activePage.CanCreatePopup())
            activePage.Popup = new EditRepositoryNode(this);
    }

    /// <summary>
    /// このノードの下にサブフォルダ（グループ）を作成するダイアログを表示する。
    /// </summary>
    public void AddSubFolder()
    {
        var activePage = App.GetLauncher().ActivePage;
        if (activePage is not null && activePage.CanCreatePopup())
            activePage.Popup = new CreateGroup(this);
    }

    /// <summary>
    /// ノードを別のグループに移動するダイアログを表示する。
    /// </summary>
    public void Move()
    {
        var activePage = App.GetLauncher().ActivePage;
        if (activePage is not null && activePage.CanCreatePopup())
            activePage.Popup = new MoveRepositoryNode(this);
    }

    /// <summary>
    /// リポジトリをOSのファイルマネージャで開く。
    /// </summary>
    public void OpenInFileManager()
    {
        if (!IsRepository || IsInvalid)
            return;
        Native.OS.OpenInFileManager(_id);
    }

    /// <summary>
    /// リポジトリのディレクトリでターミナルを開く。
    /// </summary>
    public void OpenTerminal()
    {
        if (!IsRepository || IsInvalid)
            return;
        Native.OS.OpenTerminal(_id);
    }

    /// <summary>
    /// 管理外リポジトリのブックマーク・フレンドリー名を <c>$GIT_DIR/sourcegit.node</c> から読み込む。
    /// ファイルが存在しない、または壊れている場合は既定値のまま何もしない。
    /// </summary>
    /// <param name="gitDir">対象リポジトリの <c>.git</c> ディレクトリパス。</param>
    public void LoadMinimalInfo(string gitDir)
    {
        var savedTo = Path.Combine(gitDir, "sourcegit.node");
        if (!File.Exists(savedTo))
            return;

        try
        {
            var minimalInfo = JsonSerializer.Deserialize(File.ReadAllText(savedTo), JsonCodeGen.Default.RepositoryNodeMinimalInfo);
            if (!string.IsNullOrEmpty(minimalInfo.FriendlyName))
                Name = minimalInfo.FriendlyName;
            Bookmark = minimalInfo.Bookmark;
        }
        catch (Exception ex)
        {
            // 読み込みエラーは既定値のまま使用して続行する。原因調査のため警告を残す。
            Models.Logger.Log($"リポジトリノード情報の読み込みに失敗したため既定値を使用: {savedTo} - {ex.Message}", Models.LogLevel.Warning);
        }
    }

    /// <summary>
    /// 管理外リポジトリのブックマーク・フレンドリー名を <c>$GIT_DIR/sourcegit.node</c> に保存する。
    /// タブを閉じるタイミングで呼ばれるため、リポジトリのディレクトリが既に削除されているケースを
    /// 想定してガードする（upstream #2480: worktree/submodule削除後のタブクローズでクラッシュしていた）。
    /// </summary>
    /// <param name="gitDir">対象リポジトリの <c>.git</c> ディレクトリパス。</param>
    public void SaveMinimalInfo(string gitDir)
    {
        if (!Directory.Exists(gitDir))
            return;

        var savedTo = Path.Combine(gitDir, "sourcegit.node");
        var minimalInfo = new RepositoryNodeMinimalInfo
        {
            FriendlyName = Name,
            Bookmark = Bookmark
        };

        try
        {
            // 上流との差分: 書込み途中のクラッシュでファイルが壊れないよう、一時ファイル経由で置換する
            // （RepositorySettings / RepositoryUIStates と同じ AtomicTextFile。失敗時は例外を戻すので下で握りつぶす）。
            Models.AtomicTextFile.WriteAllText(savedTo, JsonSerializer.Serialize(minimalInfo, JsonCodeGen.Default.RepositoryNodeMinimalInfo));
        }
        catch (Exception ex)
        {
            // 書き込みエラー（リポジトリディレクトリがタブを開いたまま削除された等）でもタブを閉じる処理は続行する。警告だけ残す。
            Models.Logger.Log($"リポジトリノード情報の保存に失敗: {savedTo} - {ex.Message}", Models.LogLevel.Warning);
        }
    }

    /// <summary>
    /// ノードの削除確認ダイアログを表示する。
    /// </summary>
    public void Delete()
    {
        var activePage = App.GetLauncher().ActivePage;
        if (activePage is not null && activePage.CanCreatePopup())
            activePage.Popup = new DeleteRepositoryNode(this);
    }

    /// <summary>
    /// リポジトリのステータスを非同期に更新する。
    /// グループノードの場合は全子ノードを再帰的に更新する。
    /// 強制更新でない場合、前回の更新から10秒以内の再更新はスキップする。
    /// </summary>
    /// <param name="force">trueの場合、クールダウン期間を無視して強制更新する</param>
    /// <param name="token">キャンセルトークン</param>
    public async Task UpdateStatusAsync(bool force, CancellationToken? token)
    {
        if (token is { IsCancellationRequested: true })
            return;

        if (!_isRepository)
        {
            Status = null;

            if (SubNodes.Count > 0)
                await UpdateStatusAsync(SubNodes, force, token);

            return;
        }

        await UpdateRepositoryStatusAsync(force);
    }

    /// <summary>状態確認の同時実行数の上限（git プロセスの過剰起動を避ける）。</summary>
    private const int MaxParallelStatusChecks = 4;

    /// <summary>
    /// 複数のノード（グループ配下を含む）の状態を、リポジトリ単位に平坦化して並列に更新する。
    /// 同時実行は <see cref="MaxParallelStatusChecks"/> 件まで。UI スレッドから呼ぶこと
    /// （グループの Status 代入と、各リポジトリの Status 代入を UI スレッドで行うため）。
    /// </summary>
    internal static async Task UpdateStatusAsync(List<RepositoryNode> roots, bool force, CancellationToken? token)
    {
        if (token is { IsCancellationRequested: true })
            return;

        // 列挙中のコレクション変更を回避するため、先に平坦化したスナップショットを作る
        List<RepositoryNode> repos = [];
        CollectStatusTargets(roots, repos);
        if (repos.Count == 0)
            return;

        using var gate = new SemaphoreSlim(MaxParallelStatusChecks);
        var tasks = new List<Task>(repos.Count);
        foreach (var repo in repos)
            tasks.Add(UpdateGatedAsync(repo, gate, force, token));

        await Task.WhenAll(tasks);
    }

    /// <summary>グループノードの Status を空にしつつ、リポジトリノードだけを集める。</summary>
    private static void CollectStatusTargets(List<RepositoryNode> source, List<RepositoryNode> sink)
    {
        foreach (var node in source)
        {
            if (node._isRepository)
            {
                sink.Add(node);
                continue;
            }

            node.Status = null;
            if (node.SubNodes.Count > 0)
                CollectStatusTargets(node.SubNodes, sink);
        }
    }

    /// <summary>セマフォで同時実行数を絞ってから 1 件分の状態を更新する。継続は呼び出し元（UI）の文脈で動く。</summary>
    private static async Task UpdateGatedAsync(RepositoryNode node, SemaphoreSlim gate, bool force, CancellationToken? token)
    {
        await gate.WaitAsync();
        try
        {
            if (token is { IsCancellationRequested: true })
                return;

            await node.UpdateRepositoryStatusAsync(force);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>リポジトリノード 1 件の状態を更新する（クールダウンと無効パスの扱いを含む）。</summary>
    private async Task UpdateRepositoryStatusAsync(bool force)
    {
        if (!Directory.Exists(_id))
        {
            _lastUpdateStatus = DateTime.Now;
            Status = null;
            OnPropertyChanged(nameof(IsInvalid));
            return;
        }

        // 強制更新でなければ10秒のクールダウンを適用
        if (!force)
        {
            var passed = DateTime.Now - _lastUpdateStatus;
            if (passed.TotalSeconds < 10.0)
                return;
        }

        _lastUpdateStatus = DateTime.Now;
        Status = await new Commands.QueryRepositoryStatus(_id).GetResultAsync();
        OnPropertyChanged(nameof(IsInvalid));
    }

    /// <summary>
    /// このリポジトリの全リモートに対して到達可能性をチェックする。
    /// リポジトリノード（IsRepository == true）のみ処理し、グループノードは何もしない。
    /// グループ配下のリポジトリ列挙は呼び出し側（AutoFetchService.CollectRepoNodes）でフラット化済みの前提。
    /// この関数内でグループ再帰を行うとセマフォ同時実行制御をバイパスできる「伏線」になるため廃止。
    /// 1 リモートあたり 15 秒のタイムアウトを適用する。
    /// </summary>
    /// <param name="token">キャンセルトークン。null の場合はキャンセルなし。</param>
    public async Task CheckRemotesReachabilityAsync(CancellationToken? token)
    {
        if (token is { IsCancellationRequested: true })
            return;

        // グループノードは対象外（契約: 呼び出し側でフラット化してリポジトリノードだけ渡す）
        if (!_isRepository)
            return;

        // 無効なリポジトリ（パス消失）はスキップして状態をリセット
        if (!Directory.Exists(_id))
        {
            await SetReachabilityOnUIAsync(Models.RemoteReachability.Unknown, string.Empty);
            return;
        }

        // スキャン中は前回値（バッジ）を保ったまま裏で確認する。完了時に最終結果で上書きするため
        // Checking 状態への一時遷移はせず、UI フリッカを避ける。

        // リポジトリのリモート一覧を取得する
        var remotes = await new Commands.QueryRemotes(_id).GetResultAsync();
        if (remotes == null || remotes.Count == 0)
        {
            await SetReachabilityOnUIAsync(Models.RemoteReachability.NoRemotes, string.Empty);
            return;
        }

        // SSH キー設定を 1 回の git config -l で一括取得する
        // （リモート数分の per-remote git config プロセス起動を回避）
        var configs = await new Commands.Config(_id).ReadAllAsync();
        var globalSSHKey = Preferences.Instance?.GlobalSSHKey;

        // リモートごとに 15 秒のタイムアウトで逐次チェックする（同一リポ内は並列化しすぎない）
        int reachable = 0;
        List<string> failed = [];
        foreach (var remote in remotes)
        {
            if (token is { IsCancellationRequested: true })
                return;

            using var cts = token is { } t
                ? CancellationTokenSource.CreateLinkedTokenSource(t)
                : new CancellationTokenSource();
            cts.CancelAfter(ReachabilityCheckTimeout);

            // 事前読み込み済み config から SSH キー値を解決（per-remote の git config 呼び出しを回避）
            configs.TryGetValue($"remote.{remote.Name}.sshkey", out var configValue);
            var sshKey = Commands.Command.ResolveSSHKeyValue(configValue, globalSSHKey);

            bool ok;
            try
            {
                ok = await new Commands.Remote(_id).CheckReachabilityAsync(remote.Name, sshKey, cts.Token);
            }
            catch
            {
                ok = false;
            }

            if (ok)
                reachable++;
            else
                failed.Add(remote.Name);
        }

        // 結果を集計して状態とツールチップ用文字列を更新する
        Models.RemoteReachability finalState;
        if (failed.Count == 0)
            finalState = Models.RemoteReachability.AllReachable;
        else if (reachable == 0)
            finalState = Models.RemoteReachability.AllUnreachable;
        else
            finalState = Models.RemoteReachability.SomeUnreachable;

        await SetReachabilityOnUIAsync(finalState, string.Join(", ", failed));
    }

    /// <summary>
    /// Reachability 関連プロパティの書き込みを UI スレッドにマーシャリングする。
    /// <see cref="AutoFetchService"/> は Task.Run で本メソッドを呼ぶため、SetProperty から発火する
    /// PropertyChanged を UI スレッドで起こさないと Avalonia バインディング側で Thread affinity
    /// 違反のリスクがある。
    /// </summary>
    private async Task SetReachabilityOnUIAsync(Models.RemoteReachability state, string unreachableText)
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            RemoteReachability = state;
            UnreachableRemotesText = unreachableText;
            return;
        }

        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            RemoteReachability = state;
            UnreachableRemotesText = unreachableText;
        });
    }

    private string _id = string.Empty;
    private string _name = string.Empty;
    private bool _isRepository = false;
    private int _bookmark = 0;
    private bool _isExpanded = false;
    private bool _isVisible = true;
    private Models.RepositoryStatus _status = null;
    private Models.RemoteReachability _remoteReachability = Models.RemoteReachability.Unknown;
    private string _unreachableRemotesText = string.Empty;
    private DateTime _lastUpdateStatus = DateTime.UnixEpoch.ToLocalTime();
}
