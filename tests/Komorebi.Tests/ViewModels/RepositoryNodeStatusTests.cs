using Komorebi.Tests.Commands;
using Komorebi.ViewModels;

namespace Komorebi.Tests.ViewModels;

/// <summary>RepositoryNode の状態確認（グループの平坦化・並列実行・クールダウン）。</summary>
public class RepositoryNodeStatusTests
{
    private static RepositoryNode Repo(string path, string name) =>
        new() { Id = path, Name = name, IsRepository = true };

    [Fact]
    public async Task UpdateStatusAsync_Roots_FlattensGroupsAndUpdatesEveryRepository()
    {
        using var fixture = new GitFixture();
        fixture.Commit("a.txt", "a", "first");

        var nested = Repo(fixture.Root, "nested");
        var top = Repo(fixture.Root, "top");
        var missing = Repo(Path.Combine(fixture.Root, "no-such-repo"), "missing");
        var inner = new RepositoryNode { Id = "group-inner", Name = "inner", IsRepository = false };
        inner.SubNodes.Add(nested);
        var outer = new RepositoryNode { Id = "group-outer", Name = "outer", IsRepository = false };
        outer.SubNodes.Add(inner);
        outer.SubNodes.Add(missing);
        // グループにも以前の状態が残っていても、更新で空になる
        outer.Status = new Komorebi.Models.RepositoryStatus();

        await RepositoryNode.UpdateStatusAsync([outer, top], force: true, token: null);

        Assert.Null(outer.Status);
        Assert.Null(inner.Status);
        Assert.NotNull(nested.Status);
        Assert.NotNull(top.Status);
        Assert.Null(missing.Status);
    }

    [Fact]
    public async Task UpdateStatusAsync_WithoutForce_SkipsRepositoriesCheckedWithinCooldown()
    {
        using var fixture = new GitFixture();
        fixture.Commit("a.txt", "a", "first");
        var node = Repo(fixture.Root, "repo");

        await RepositoryNode.UpdateStatusAsync([node], force: false, token: null);
        var first = node.Status;
        Assert.NotNull(first);

        // 10 秒以内の再確認はスキップされるので、同じ状態オブジェクトのまま
        await RepositoryNode.UpdateStatusAsync([node], force: false, token: null);
        Assert.Same(first, node.Status);

        // 強制更新は新しい状態を取得する
        await RepositoryNode.UpdateStatusAsync([node], force: true, token: null);
        Assert.NotSame(first, node.Status);
    }

    [Fact]
    public async Task UpdateStatusAsync_AlreadyCancelled_DoesNotTouchAnyNode()
    {
        using var fixture = new GitFixture();
        fixture.Commit("a.txt", "a", "first");
        var node = Repo(fixture.Root, "repo");
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await RepositoryNode.UpdateStatusAsync([node], force: true, token: cancellation.Token);

        Assert.Null(node.Status);
    }
}
