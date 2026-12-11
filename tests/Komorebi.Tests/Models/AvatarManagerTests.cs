using Komorebi.Models;

namespace Komorebi.Tests.Models;

/// <summary>
/// AvatarManager のダウンロードループ。実ネットワークと Avalonia 資産に依存しないよう、
/// ダウンロード本体を差し替えられる内部シームを通して検証する。
/// </summary>
public class AvatarManagerTests
{
    private static readonly TimeSpan s_wait = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Stop_MidBatch_WaitsForInflightDownloadsBeforeLoopReturns()
    {
        // バッチの途中（1 件目を開始した直後、2 件目のセマフォ取得前）でキャンセルする。
        // 以前はループが即 return して using のセマフォが破棄され、走行中の Release が
        // ObjectDisposedException になった。ループは開始済みの全件の終了を待ってから戻らなければならない。
        var manager = new AvatarManager();
        using var cts = new CancellationTokenSource();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new SemaphoreSlim(0);
        var running = 0;
        var releaseFailures = new List<Exception>();

        async Task Download(string email, SemaphoreSlim semaphore, CancellationToken token)
        {
            Interlocked.Increment(ref running);
            started.Release();
            // ループは download を同期的に呼ぶため、ここでのキャンセルは 2 件目の WaitAsync より前に起きる
            cts.Cancel();
            try
            {
                await gate.Task;
            }
            finally
            {
                Interlocked.Decrement(ref running);
                try
                {
                    semaphore.Release();
                }
                catch (ObjectDisposedException ex)
                {
                    lock (releaseFailures)
                        releaseFailures.Add(ex);
                }
            }
        }

        for (var i = 0; i < 4; i++)
            manager.EnqueueRequest($"user{i}@example.invalid");

        var loop = manager.RunDownloadLoopAsync(Download, cts.Token);
        Assert.True(await started.WaitAsync(s_wait, TestContext.Current.CancellationToken));
        await Task.Delay(300, TestContext.Current.CancellationToken);
        Assert.False(loop.IsCompleted, "走行中のダウンロードがあるうちにループが戻った");

        gate.SetResult();
        await loop.WaitAsync(s_wait, TestContext.Current.CancellationToken);

        Assert.Equal(0, Volatile.Read(ref running));
        Assert.Empty(releaseFailures);
    }

    [Fact]
    public async Task Request_WhileIdle_WakesLoopAndRespectsParallelLimit()
    {
        var manager = new AvatarManager();
        using var cts = new CancellationTokenSource();
        var done = new SemaphoreSlim(0);
        var running = 0;
        var maxRunning = 0;
        const int total = 9;

        async Task Download(string email, SemaphoreSlim semaphore, CancellationToken token)
        {
            try
            {
                var now = Interlocked.Increment(ref running);
                int seen;
                while (now > (seen = Volatile.Read(ref maxRunning)) && Interlocked.CompareExchange(ref maxRunning, now, seen) != seen)
                {
                }

                await Task.Delay(30, CancellationToken.None);
                Interlocked.Decrement(ref running);
                manager.CompleteRequest(email);
                done.Release();
            }
            finally
            {
                semaphore.Release();
            }
        }

        var loop = manager.RunDownloadLoopAsync(Download, cts.Token);
        // ループが空で待機に入ってから要求する（シグナルで起きることの確認）
        await Task.Delay(200, TestContext.Current.CancellationToken);
        for (var i = 0; i < total; i++)
            manager.EnqueueRequest($"user{i}@example.invalid");
        // 同じ要求の二重登録は無視される
        manager.EnqueueRequest("user0@example.invalid");

        for (var i = 0; i < total; i++)
            Assert.True(await done.WaitAsync(s_wait, TestContext.Current.CancellationToken));

        await cts.CancelAsync();
        await loop.WaitAsync(s_wait, TestContext.Current.CancellationToken);

        Assert.InRange(maxRunning, 1, 4);
    }

    [Fact]
    public async Task DownloadOne_HttpTimeout_CompletesRequestAndDoesNotRefetch()
    {
        // 本番の DownloadOneAsync を通す。HttpClient.Timeout は token 未キャンセルのまま
        // TaskCanceledException になる。これを停止扱いで握ると要求が残り、同じ batch を永久に再取得する。
        var store = Path.Combine(Path.GetTempPath(), $"komorebi-avatar-{Guid.NewGuid():N}");
        Directory.CreateDirectory(store);
        var handler = new HangingHandler();
        using var http = new HttpClient(handler) { Timeout = TimeSpan.FromMilliseconds(150) };
        var manager = new AvatarManager { Http = http };
        manager.UseStorePath(store);
        using var cts = new CancellationTokenSource();
        try
        {
            manager.EnqueueRequest("user@example.invalid");
            // 不具合時は要求が残って再取得が続くため、テスト側を塞がないよう別スレッドで走らせる
            var loop = Task.Run(() => manager.RunDownloadLoopAsync(manager.DownloadOneAsync, cts.Token), TestContext.Current.CancellationToken);
            await Task.Delay(1000, TestContext.Current.CancellationToken);
            await cts.CancelAsync();
            await loop.WaitAsync(s_wait, TestContext.Current.CancellationToken);

            Assert.Equal(1, Volatile.Read(ref handler.Calls));
        }
        finally
        {
            Directory.Delete(store, true);
        }
    }

    private sealed class HangingHandler : HttpMessageHandler
    {
        public int Calls;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref Calls);
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            throw new InvalidOperationException("unreachable");
        }
    }

    [Fact]
    public async Task Download_ThrowsCancellationWithoutStop_CompletesRequestAndDoesNotRepeat()
    {
        // HttpClient.Timeout は token 未キャンセルのまま TaskCanceledException になる。
        // 要求が残ると同じ batch を永久に再取得していた。
        var manager = new AvatarManager();
        using var cts = new CancellationTokenSource();
        var calls = 0;

        Task Download(string email, SemaphoreSlim semaphore, CancellationToken token)
        {
            Interlocked.Increment(ref calls);
            semaphore.Release();
            throw new TaskCanceledException("timeout");
        }

        manager.EnqueueRequest("user@example.invalid");
        // 要求が残る不具合では同期的に空転し続けるため、テスト側を塞がないよう別スレッドで走らせる
        var loop = Task.Run(() => manager.RunDownloadLoopAsync(Download, cts.Token), TestContext.Current.CancellationToken);
        await Task.Delay(500, TestContext.Current.CancellationToken);
        await cts.CancelAsync();
        await loop.WaitAsync(s_wait, TestContext.Current.CancellationToken);

        Assert.Equal(1, Volatile.Read(ref calls));
    }

    [Fact]
    public async Task Stop_WhileIdle_ReturnsPromptlyWithoutThrowing()
    {
        var manager = new AvatarManager();
        using var cts = new CancellationTokenSource();
        var loop = manager.RunDownloadLoopAsync((_, semaphore, _) =>
        {
            semaphore.Release();
            return Task.CompletedTask;
        }, cts.Token);

        await Task.Delay(100, TestContext.Current.CancellationToken);
        await cts.CancelAsync();

        await loop.WaitAsync(s_wait, TestContext.Current.CancellationToken);
        Assert.True(loop.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task Request_BeforeStart_ReturnsNullWithoutQueueing()
    {
        var manager = new AvatarManager();

        Assert.Null(manager.Request("user@example.invalid", false));
        Assert.Null(manager.Request("user@example.invalid", true));

        // キューに入っていないこと: ループは待機し続け、ダウンロードは一度も呼ばれない
        using var cts = new CancellationTokenSource();
        var calls = 0;
        var loop = manager.RunDownloadLoopAsync((_, semaphore, _) =>
        {
            Interlocked.Increment(ref calls);
            semaphore.Release();
            return Task.CompletedTask;
        }, cts.Token);
        await Task.Delay(300, TestContext.Current.CancellationToken);
        await cts.CancelAsync();
        await loop.WaitAsync(s_wait, TestContext.Current.CancellationToken);
        Assert.Equal(0, Volatile.Read(ref calls));
    }
}
