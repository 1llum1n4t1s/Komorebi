using Komorebi.Commands;

namespace Komorebi.Tests.Commands;

/// <summary>
/// リモートブランチの存在確認。ls-remote のパターンは ref の末尾へパス要素単位で一致するため、
/// タグ foo や x/foo があるだけで foo を「存在する」と誤判定していた欠陥の回帰テスト。
/// </summary>
public class RemoteBranchExistenceTests
{
    private const string Sha = "0123456789abcdef0123456789abcdef01234567";

    private static string Line(string refName) => $"{Sha}\t{refName}";

    [Fact]
    public void ParseRemoteHeads_EmptyOutput_ReturnsEmpty()
    {
        Assert.Empty(Remote.ParseRemoteHeads(string.Empty));
        Assert.Empty(Remote.ParseRemoteHeads("\n\n"));
    }

    [Fact]
    public void ParseRemoteHeads_ExistingBranch_IsExactMatch()
    {
        var heads = Remote.ParseRemoteHeads(Line("refs/heads/foo") + "\n");

        Assert.Contains(Remote.ToHeadRef("foo"), heads);
    }

    [Fact]
    public void ParseRemoteHeads_TagAndPrefixedBranch_DoNotMatchPlainName()
    {
        // tag foo と branch x/foo だけがあるリモート（git ls-remote origin foo の出力と同じ）
        var output = string.Join('\n', Line("refs/heads/x/foo"), Line("refs/tags/foo"));

        var heads = Remote.ParseRemoteHeads(output);

        Assert.DoesNotContain(Remote.ToHeadRef("foo"), heads);
        Assert.Contains(Remote.ToHeadRef("x/foo"), heads);
        Assert.DoesNotContain("refs/tags/foo", heads);
    }

    [Fact]
    public void ParseRemoteHeads_DoesNotMatchBranchPrefixOrCase()
    {
        var heads = Remote.ParseRemoteHeads(Line("refs/heads/feature/foo-bar") + "\n" + Line("refs/heads/Foo"));

        Assert.DoesNotContain(Remote.ToHeadRef("foo"), heads);
        Assert.DoesNotContain(Remote.ToHeadRef("feature/foo"), heads);
        Assert.Contains(Remote.ToHeadRef("Foo"), heads);
    }

    [Fact]
    public void ParseRemoteHeads_CrLfAndBlankLines_AreTolerated()
    {
        var output = Line("refs/heads/main") + "\r\n\r\n" + Line("refs/heads/dev") + "\r\n";

        var heads = Remote.ParseRemoteHeads(output);

        Assert.Equal(2, heads.Count);
        Assert.Contains("refs/heads/main", heads);
        Assert.Contains("refs/heads/dev", heads);
    }

    [Fact]
    public void ParseRemoteHeads_EachRemoteOutputIsIndependent()
    {
        // リモートごとに別の ls-remote 出力を解析する（別リモートのブランチは混ざらない）
        var origin = Remote.ParseRemoteHeads(Line("refs/heads/a"));
        var upstream = Remote.ParseRemoteHeads(Line("refs/heads/b"));

        Assert.Contains(Remote.ToHeadRef("a"), origin);
        Assert.DoesNotContain(Remote.ToHeadRef("b"), origin);
        Assert.Contains(Remote.ToHeadRef("b"), upstream);
        Assert.DoesNotContain(Remote.ToHeadRef("a"), upstream);
    }

    [Fact]
    public async Task HasBranchAsync_RealRemote_IgnoresTagAndPrefixedBranch()
    {
        using var origin = new GitFixture();
        origin.Commit("a.txt", "a", "first");
        origin.Git("branch", "x/foo");
        origin.Git("tag", "foo");

        using var local = new GitFixture();
        local.Git("remote", "add", "origin", origin.Root);

        Assert.False(await new Remote(local.Root).HasBranchAsync("origin", "foo"));
        Assert.True(await new Remote(local.Root).HasBranchAsync("origin", "x/foo"));
        Assert.True(await new Remote(local.Root).HasBranchAsync("origin", "main"));
        Assert.False(await new Remote(local.Root).HasBranchAsync("origin", "missing"));
    }

    [Fact]
    public async Task GetRemoteHeadsAsync_RealRemote_ListsOnlyBranches()
    {
        using var origin = new GitFixture();
        origin.Commit("a.txt", "a", "first");
        origin.Git("branch", "x/foo");
        origin.Git("tag", "foo");

        using var local = new GitFixture();
        local.Git("remote", "add", "origin", origin.Root);

        var heads = await new Remote(local.Root).GetRemoteHeadsAsync("origin");

        Assert.Equal(2, heads.Count);
        Assert.Contains("refs/heads/main", heads);
        Assert.Contains("refs/heads/x/foo", heads);
    }

    [Fact]
    public async Task GetRemoteHeadsAsync_UnreachableRemote_ReturnsEmpty()
    {
        // ls-remote の失敗は従来の HasBranchAsync と同じく「存在しない」扱い（呼び出し側は追跡参照の削除へ進む）
        using var local = new GitFixture();
        local.Git("remote", "add", "origin", Path.Combine(local.Root, "no-such-remote"));

        var heads = await new Remote(local.Root).GetRemoteHeadsAsync("origin");

        Assert.Empty(heads);
        Assert.False(await new Remote(local.Root).HasBranchAsync("origin", "main"));
    }
}
