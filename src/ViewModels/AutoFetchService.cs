// nullable 移行未実施。1 ファイルずつ null 注釈を入れてこの 2 行を削除していく。
#nullable disable warnings
using System;
using System.Collections.Generic;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;

using Avalonia.Threading;

namespace Komorebi.ViewModels;

/// <summary>
/// グローバル自動フェッチ＆リモート到達性スキャンを一本化して回すシングルトン・バックグラウンドサービス。
/// <para>
/// 旧設計: <c>Repository._autoFetchTimer</c> がリポジトリごとに 5 秒ティックで回り、
///        開いているタブの git fetch だけ行っていた。
/// 新設計: 1 つのサービスが <see cref="Preferences.EnableAutoFetch"/> /
///        <see cref="Preferences.AutoFetchInterval"/> を共通設定として使い、
///        インターバルごとに以下を一括実行する。
/// </para>
/// <list type="number">
///   <item>Phase A: 全登録 <see cref="RepositoryNode"/> のリモート到達性スキャン
///                  （<c>git ls-remote</c>、同時実行 4 まで）</item>
///   <item>Phase B: 現在開いている全 <see cref="Repository"/> タブの自動フェッチ</item>
/// </list>
/// 起動は <see cref="App.TryLaunchAsNormal"/>、停止は <see cref="App.Quit"/> から。
/// 本クラスは <see cref="Preferences"/> / <see cref="RepositoryNode"/> / <see cref="Repository"/> を
/// 直接オーケストレーションするため ViewModels 層に配置する（Models 層から ViewModels への逆依存を避ける）。
/// </summary>
public class AutoFetchService
{
    /// <summary>
    /// バックグラウンドループのウェイク間隔。
    /// TriggerNow の応答遅延上限でもある（設定のインターバル未到達時は即座にスピンせずこの周期で目覚める）。
    /// </summary>
    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(30);

    /// <summary>シングルトンインスタンス。Lazy で thread-safe な遅延初期化を保証する。</summary>
    public static AutoFetchService Instance => s_instance.Value;

    private static readonly Lazy<AutoFetchService> s_instance = new(() => new AutoFetchService(), System.Threading.LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>
    /// バックグラウンドループを開始する。再呼び出しは無視される（多重起動防止）。
    /// 複数スレッドからの同時 Start でもループが 1 本しか走らないよう
    /// <see cref="Interlocked.CompareExchange{T}(ref T, T, T)"/> で CTS を atomic に入れ替える。
    /// </summary>
    public void Start()
    {
        var freshCts = new CancellationTokenSource();
        // TOCTOU 対策: _cts が null の場合だけ freshCts を書き込み、既に他スレッドが入れたら負ける
        if (Interlocked.CompareExchange(ref _cts, freshCts, null) is not null)
        {
            freshCts.Dispose();
            return;
        }

        var token = freshCts.Token;

        Task.Run(async () =>
        {
            // 起動直後に 1 回目が走るように _lastRun は既定の NeverRun のまま
            while (!token.IsCancellationRequested)
            {
                // 30 秒待機 or 手動トリガ（TriggerNow）で即座にウェイクアップ
                await WaitForNextTickAsync(TickInterval, token).ConfigureAwait(false);

                if (token.IsCancellationRequested)
                    break;

                try
                {
                    await TickAsync(token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    // キャンセルは正常経路、ログ不要
                }
                catch (Exception ex)
                {
                    // 個別ティック失敗をログに残す。
                    // シナリオ D 「auto-fetch が遅い/効かない」の切り分け起点として必須。
                    Models.Logger.LogException("AutoFetch tick failed", ex);
                }
            }
        });
    }

    /// <summary>
    /// 手動トリガの予約を読み取りと同時に消費する（TriggerNow と同じロックで原子的に行い、
    /// 読み取りと消去の間に届いた要求を消さない）。
    /// </summary>
    internal bool ConsumePendingTrigger()
    {
        lock (_syncLock)
        {
            var pending = _pendingTrigger;
            _pendingTrigger = false;
            return pending;
        }
    }

    /// <summary>
    /// 次のティックまで待つ。<paramref name="delay"/> の経過、<see cref="TriggerNow"/> による手動トリガ、
    /// キャンセルのいずれかで戻る。待機に入る時点で手動トリガが予約済み（サイクル実行中に呼ばれた分を含む）
    /// なら待たずに戻るため、実行中の要求は終了直後の追加サイクルとして必ず実行される。
    /// </summary>
    internal async Task WaitForNextTickAsync(TimeSpan delay, CancellationToken token)
    {
        var trigger = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_syncLock)
        {
            _forceTrigger = trigger;

            // TriggerNow は「予約 → ロック内で _forceTrigger を完了」の順。ここは「公開 → ロック内で予約確認」の順なので、
            // どちらが先でも要求を取りこぼさない。
            if (_pendingTrigger)
                trigger.TrySetResult();
        }

        using (token.Register(() => trigger.TrySetResult()))
        using (var delayCts = CancellationTokenSource.CreateLinkedTokenSource(token))
        {
            // Task.Delay はキャンセル時に例外を投げるため、待機が終わったら delayCts で確実に打ち切る
            await Task.WhenAny(Task.Delay(delay, delayCts.Token), trigger.Task).ConfigureAwait(false);
            await delayCts.CancelAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// バックグラウンドループを停止する。アプリ終了時に 1 回だけ呼び出す。
    /// <see cref="Interlocked.Exchange{T}(ref T, T)"/> で CTS を atomic に剥がして
    /// 二重 Dispose を防ぐ。
    /// </summary>
    public void Stop()
    {
        var cts = Interlocked.Exchange(ref _cts, null);
        if (cts is null)
            return;

        try
        {
            cts.Cancel();
        }
        finally
        {
            cts.Dispose();
        }
    }

    /// <summary>
    /// 次のティックを待たずに即座に 1 サイクルを走らせる。手動ボタンからの「強制再スキャン」に使う。
    /// サイクル実行中に呼ばれた場合は、実行終了直後に追加でもう 1 サイクル走るように
    /// <see cref="_pendingTrigger"/> フラグを立てる（ユーザーの「今すぐ」期待に沿う）。
    /// </summary>
    public void TriggerNow()
    {
        // 次回インターバルチェックを回避するため最終実行時刻をリセットする
        _lastRun = NeverRun;

        // 実行中なら予約が残り、WaitForNextTickAsync が待たずに戻るため終了直後に追加の 1 サイクルが走る。
        // 非実行中（待機中）ならウェイトを解除して即ティック。予約と解除は TickAsync の消費と同じロックで行う。
        lock (_syncLock)
        {
            _pendingTrigger = true;
            _forceTrigger?.TrySetResult();
        }
    }

    /// <summary>
    /// 1 サイクル分の処理を実行する。設定無効・インターバル未到達・既に実行中のときは早期リターン。
    /// 手動トリガ（<see cref="TriggerNow"/>）は <see cref="Preferences.EnableAutoFetch"/> を無視して
    /// Phase A（到達性スキャン）のみ強制実行する。Phase B（fetch）は EnableAutoFetch=true のときだけ走る。
    /// 「フェッチは嫌だがバッジは更新したい」という要求に応えるための設計。
    /// </summary>
    private async Task TickAsync(CancellationToken token)
    {
        // TOCTOU 回避のため atomic CompareExchange でロックを取得。
        // 旧: `if (_isRunning) return; ... _isRunning = true;` で 2 つのスレッドが同時に通過する race があった。
        if (Interlocked.CompareExchange(ref _isRunningInt, 1, 0) != 0)
            return;

        // ロック取得後は全パスを try/finally で囲う。早期 return（無効・インターバル未到達・オフライン）でも
        // 必ず _isRunningInt を解放する。これを怠ると 1 回目以降のティックで「インターバル未到達 → 解放漏れ」が起き、
        // _isRunningInt が 1 のまま固着して冒頭ガードが常に true を返し、自動フェッチが二度と走らなくなる。
        try
        {
            // 手動トリガの予約は最初に消費する。以降で例外が出ても予約が残って空転することはなく、
            // 消費後に届いた要求は次のサイクルへ持ち越される。
            var forced = ConsumePendingTrigger();
            var enabled = Preferences.Instance.EnableAutoFetch;

            if (!enabled && !forced)
            {
                // 自動フェッチ無効 + 手動トリガ無 → 何もしない
                _lastRun = NeverRun;
                return;
            }

            // インターバル計算（設定値は 1〜60 分、0 以下は 1 分にクランプ）
            var intervalMinutes = Math.Max(1, Preferences.Instance.AutoFetchInterval);
            var interval = TimeSpan.FromMinutes(intervalMinutes);

            // 手動トリガが立っていればインターバルチェックを迂回する
            // 経過時間は単調増加クロックで測る（壁時計だと夏時間の切替や手動の時刻変更で間隔がずれる）
            if (!forced && _lastRun != NeverRun && TimeSpan.FromMilliseconds(Environment.TickCount64 - _lastRun) < interval)
                return;

            // オフライン判定: ネットワーク未接続なら前回値を保持したままスキャンをスキップする
            // （全リモートがタイムアウトで赤バッジになる「機内モード誤判定」を防ぐ）
            if (!NetworkInterface.GetIsNetworkAvailable())
            {
                // _lastRun は進めない（回復後の次ティックで即実行させる）
                return;
            }

            // Phase A: 全登録リポの到達性スキャン（手動トリガ時も自動フェッチ有効時も走らせる）
            await ScanReachabilityAsync(token).ConfigureAwait(false);

            // Phase A 完了時点のスキャン結果を preference.json に永続化する。
            // UI スレッドで同期 I/O (Serialize + File.Copy + File.Move) を
            // 走らせると、Phase A 完了直後にユーザーが UI 操作する瞬間に 5-30ms (NVMe) / 100-500ms (HDD/AV) の
            // フリーズが発生する。Task.Run でワーカースレッドに完全に外す。
            if (!token.IsCancellationRequested)
            {
                try
                {
                    await Task.Run(() => Preferences.Instance.Save(), token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    // キャンセル経路は正常
                }
                catch (Exception ex)
                {
                    // 保存失敗もログに残す (今までは握り潰し)
                    Models.Logger.LogException("AutoFetch Phase A 後の Preferences.Save 失敗", ex);
                }
            }

            if (token.IsCancellationRequested)
                return;

            // Phase B: 開いているリポのフェッチ
            // 条件: EnableAutoFetch=true **かつ** 手動トリガではないとき（定期サイクルのみ）
            // 手動トリガ（ツールバー「リモート到達性を確認」ボタン）は read-only な操作として
            // fetch を発生させない（ユーザーはバッジ更新だけを期待しているため）。
            if (enabled && !forced)
                await FetchOpenReposAsync(token).ConfigureAwait(false);

            _lastRun = Environment.TickCount64;
        }
        finally
        {
            Interlocked.Exchange(ref _isRunningInt, 0);
        }
    }

    /// <summary>
    /// 全登録 RepositoryNode に対してリモート到達性スキャンを並列実行する（同時 4 件まで）。
    /// </summary>
    private static async Task ScanReachabilityAsync(CancellationToken token)
    {
        // RepositoryNodes ツリーは UI スレッド側で Add/Move/Delete が走るため、
        // ワーカースレッドから直接走査すると InvalidOperationException のリスクがある。
        // Dispatcher 上でフラット化スナップショットを取得してからバックグラウンド実行に渡す。
        List<RepositoryNode> repoNodes = await Dispatcher.UIThread.InvokeAsync(() =>
        {
            List<RepositoryNode> sink = [];
            CollectRepoNodes(Preferences.Instance.RepositoryNodes, sink);
            return sink;
        });

        if (repoNodes.Count == 0)
            return;

        using var gate = new SemaphoreSlim(4);
        var tasks = new List<Task>(repoNodes.Count);
        foreach (var node in repoNodes)
        {
            tasks.Add(Task.Run(async () =>
            {
                try
                {
                    await gate.WaitAsync(token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }

                try
                {
                    await node.CheckRemotesReachabilityAsync(token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    // キャンセルは正常経路
                }
                catch (Exception ex)
                {
                    // 個別ノード失敗をログに残す (node.Name で特定可能化)
                    Models.Logger.LogException($"AutoFetch reachability check failed: {node.Name}", ex);
                }
                finally
                {
                    gate.Release();
                }
            }, token));
        }

        try
        {
            await Task.WhenAll(tasks).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // キャンセル経路は正常
        }
        catch (Exception ex)
        {
            // 個別例外は WhenAll 内の Task.Run catch でログ済みだが、
            // WhenAll 自体の集約例外 (例: 全タスクの cancellation) も記録する
            Models.Logger.LogException("AutoFetch reachability scan aggregate failed", ex);
        }
    }

    /// <summary>
    /// 現在 Launcher.Pages で開かれている Repository タブそれぞれに対して自動フェッチを実行する。
    /// </summary>
    private static async Task FetchOpenReposAsync(CancellationToken token)
    {
        var launcher = App.GetLauncher();
        if (launcher is null)
            return;

        // Launcher.Pages は AvaloniaList（UI スレッド専用）なので UI スレッドでスナップショットを取る
        List<Repository> repos = [];
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            foreach (var page in launcher.Pages)
            {
                if (page.Data is Repository r)
                    repos.Add(r);
            }
        });

        // 複数タブのフェッチを並列実行する。git fetch は I/O バウンドなので、
        // 逐次実行だと N タブで N×フェッチ時間の待機になるが、Task.WhenAll なら最長フェッチ時間のみ。
        // RunAutoFetchAsync は UI スレッド前提なので個別に Dispatcher.InvokeAsync を通す。
        var tasks = new List<Task>(repos.Count);
        foreach (var repo in repos)
        {
            if (token.IsCancellationRequested)
                break;
            tasks.Add(SafeRunAutoFetchAsync(repo));
        }

        if (tasks.Count > 0)
            await Task.WhenAll(tasks).ConfigureAwait(false);
    }

    /// <summary>
    /// 個別リポジトリの自動フェッチを例外安全にラップする。失敗は記録するがループ全体は止めない。
    /// リポジトリ単位の失敗もログに残す。
    /// </summary>
    private static async Task SafeRunAutoFetchAsync(Repository repo)
    {
        try
        {
            await Dispatcher.UIThread.InvokeAsync(repo.RunAutoFetchAsync);
        }
        catch (OperationCanceledException)
        {
            // キャンセル経路は正常
        }
        catch (Exception ex)
        {
            Models.Logger.LogException($"AutoFetch failed: {repo.FullPath}", ex);
        }
    }

    /// <summary>
    /// ノード階層を再帰的に走査し、リポジトリノードのみをフラットリストに集める。
    /// </summary>
    private static void CollectRepoNodes(List<RepositoryNode> source, List<RepositoryNode> sink)
    {
        foreach (var node in source)
        {
            if (node.IsRepository)
                sink.Add(node);
            else if (node.SubNodes.Count > 0)
                CollectRepoNodes(node.SubNodes, sink);
        }
    }

    private CancellationTokenSource _cts;
    // 前回サイクル完了時の Environment.TickCount64（ミリ秒）。未実行は NeverRun。
    private const long NeverRun = -1;
    private long _lastRun = NeverRun;
    private readonly Lock _syncLock = new();
    private TaskCompletionSource _forceTrigger;
    // TOCTOU 回避のため int (0=idle, 1=running) + Interlocked.CompareExchange に変更。
    // 旧 `volatile bool _isRunning` だと Test-Then-Set が 2 命令に分割されて race の余地があった。
    private int _isRunningInt;
    // volatile: TriggerNow() は UI スレッドから呼ばれ、TickAsync() はバックグラウンドループで読む非対称構造。
    // Volatile.Read/Write で保護しているが、将来の保守者が直接アクセスに変えてもサイレントバグ化しないよう宣言自体も volatile にする。
    private volatile bool _pendingTrigger;
}
