using Komorebi.ViewModels;

namespace Komorebi.Tests.ViewModels;

/// <summary>AutoFetchService の待機と手動トリガ（TriggerNow）の取りこぼし防止。</summary>
public class AutoFetchServiceTests
{
    private static readonly TimeSpan s_longDelay = TimeSpan.FromSeconds(60);

    [Fact]
    public async Task TriggerNow_DuringCycle_RunsExtraCycleWithoutWaitingForInterval()
    {
        var service = new AutoFetchService();

        // サイクル実行中（待機していない）に届いた要求。以前は完了済みの TCS への通知で失われ、
        // 次のウェイクが最大 30 秒遅れた。
        service.TriggerNow();

        var waiting = service.WaitForNextTickAsync(s_longDelay, CancellationToken.None);
        await waiting.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task TriggerNow_WhileWaiting_WakesImmediately()
    {
        var service = new AutoFetchService();
        var waiting = service.WaitForNextTickAsync(s_longDelay, CancellationToken.None);
        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.False(waiting.IsCompleted);

        service.TriggerNow();

        await waiting.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ConsumePendingTrigger_KeepsRequestArrivingAfterConsumption()
    {
        var service = new AutoFetchService();
        service.TriggerNow();

        Assert.True(service.ConsumePendingTrigger());
        Assert.False(service.ConsumePendingTrigger());

        // 消費後（サイクル実行中、例外で終わる場合を含む）に届いた要求は破棄されず、次の待機をすぐ抜ける
        service.TriggerNow();
        await service.WaitForNextTickAsync(s_longDelay, CancellationToken.None)
            .WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.True(service.ConsumePendingTrigger());
    }

    [Fact]
    public async Task Wait_WithoutTrigger_ReturnsAfterDelay()
    {
        var service = new AutoFetchService();

        var started = DateTime.UtcNow;
        await service.WaitForNextTickAsync(TimeSpan.FromMilliseconds(200), CancellationToken.None)
            .WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.True(DateTime.UtcNow - started >= TimeSpan.FromMilliseconds(150));
    }

    [Fact]
    public async Task Wait_Cancelled_ReturnsWithoutThrowing()
    {
        var service = new AutoFetchService();
        using var cts = new CancellationTokenSource();
        var waiting = service.WaitForNextTickAsync(s_longDelay, cts.Token);

        await cts.CancelAsync();

        await waiting.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.True(waiting.IsCompletedSuccessfully);
    }
}
