using Komorebi.Models;

namespace Komorebi.Tests.Models;

public class StartupPathTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\"\"")]
    public void Normalize_EmptyInput_ReturnsEmpty(string? input)
    {
        Assert.Equal(string.Empty, StartupPath.Normalize(input!));
    }

    [Fact]
    public void Normalize_RelativePath_BecomesAbsolute()
    {
        // 相対パスの bare リポジトリが相対 Id のノードとして保存されないよう、絶対パスへ解決する
        var normalized = StartupPath.Normalize("some-relative/repo.git/");

        Assert.True(Path.IsPathFullyQualified(normalized));
        Assert.Equal(Path.GetFullPath("some-relative/repo.git"), Path.GetFullPath(normalized));
        Assert.False(normalized.EndsWith('/'));
        Assert.DoesNotContain('\\', normalized);
    }

    [Fact]
    public void Normalize_QuotedAndBackslashedPath_IsCleaned()
    {
        var root = Path.GetFullPath(Path.GetTempPath()).TrimEnd('\\', '/');
        var normalized = StartupPath.Normalize($"  \"{root}{Path.DirectorySeparatorChar}repo{Path.DirectorySeparatorChar}\"  ");

        Assert.DoesNotContain('"', normalized);
        Assert.DoesNotContain('\\', normalized);
        Assert.False(normalized.EndsWith('/'));
        Assert.EndsWith("/repo", normalized);
    }

    [Fact]
    public void Normalize_RootIsKept()
    {
        var root = Path.GetPathRoot(Path.GetTempPath())!.Replace('\\', '/');

        Assert.Equal(root, StartupPath.Normalize(root));
    }
}
