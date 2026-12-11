using Komorebi.Models;

namespace Komorebi.Tests.Models;

/// <summary>
/// Commit クラスの敵対的テスト（第2弾）。
/// 既存の CommitTests.cs でカバーされていないギャップを狙う。
/// @adversarial @boundary @state @chaos
/// </summary>
public class CommitAdversarialV2Tests
{
    #region ParseDecorators - プレフィックス長より短い文字列

    /// <summary>
    /// @adversarial @boundary
    /// "tag: refs/tags/" は15文字。ちょうどプレフィックスだけで名前部分が空になるケース。
    /// </summary>
    [Fact]
    public void ParseDecorators_TagPrefixOnly_NoName_CreatesEmptyNameDecorator()
    {
        var commit = new Commit();
        commit.ParseDecorators("tag: refs/tags/");

        // StartsWith は true になり、d[15..] で空文字列が名前になる
        Assert.Single(commit.Decorators);
        Assert.Equal(DecoratorType.Tag, commit.Decorators[0].Type);
        Assert.Equal("", commit.Decorators[0].Name);
    }

    #endregion

    #region ParseDecorators - 特殊文字を含むブランチ名

    /// <summary>
    /// @adversarial @chaos
    /// 空のカンマ区切りエントリ（連続カンマ）。
    /// </summary>
    [Fact]
    public void ParseDecorators_ConsecutiveCommas_IgnoresEmptyEntries()
    {
        var commit = new Commit();
        commit.ParseDecorators("refs/heads/main,,,,tag: refs/tags/v1.0");

        // StringSplitOptions.RemoveEmptyEntries により空エントリは除去される
        Assert.Equal(2, commit.Decorators.Count);
    }

    #endregion

}
