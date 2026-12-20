// nullable 移行未実施。1 ファイルずつ null 注釈を入れてこの 2 行を削除していく。
#nullable disable warnings
using Komorebi.Models;

namespace Komorebi.Tests.Models
{
    /// <summary>
    /// Remoteクラスに対するadversarialテスト。
    /// URI生成の例外、ブランチ名の特殊文字、正規表現の境界を攻撃する。
    /// </summary>
    public class RemoteAdversarialTests
    {
        // ================================================================
        // 🗡️ 境界値・極端入力（Boundary Assault）
        // ================================================================

        /// <summary>
        /// @adversarial @category boundary @severity high
        /// TryGetVisitURL で不正なHTTP URLがUriFormatExceptionを漏らさないこと
        /// </summary>
        [Theory]
        [InlineData("http://")]
        [InlineData("https://[invalid-ipv6/repo")]
        public void TryGetVisitURL_MalformedHttpUrl_ReturnsFalseWithoutException(string badUrl)
        {
            var remote = new Remote { URL = badUrl };
            var result = remote.TryGetVisitURL(out var url);
            Assert.False(result);
            Assert.Null(url);
        }

        /// <summary>
        /// @adversarial @category boundary @severity medium
        /// IsSSH にパストラバーサルを含むURLを渡した場合
        /// </summary>
        [Theory]
        [InlineData("git@github.com:../../../etc/passwd")]
        [InlineData("ssh://git@host/../../../etc/passwd")]
        public void IsSSH_PathTraversal_ReturnsFalse(string url)
        {
            // パス部の先頭は英数字・~・% に限られる（REG_SSH1 / REG_SSH2）ため、"../" で始まるパスは
            // SSH URL として認めない。例外を投げずに false を返すことを確認する。
            Assert.False(Remote.IsSSH(url));
        }

        // ================================================================
        // 🎭 型パンチ・プロトコル違反（Type Punching）
        // ================================================================

        /// <summary>
        /// @adversarial @category type @severity high
        /// TryGetCreatePullRequestURL でブランチ名にURL特殊文字を含む場合
        /// URLエンコードが正しく適用されること
        /// </summary>
        [Theory]
        [InlineData("feature/test", "feature%2ftest")]
        [InlineData("fix #123", "fix+%23123")]
        [InlineData("release&deploy", "release%26deploy")]
        [InlineData("test?param=1", "test%3fparam%3d1")]
        public void TryGetCreatePullRequestURL_SpecialCharsInBranch_AreUrlEncoded(
            string branch, string expectedEncoded)
        {
            var remote = new Remote
            {
                URL = "https://github.com/user/repo.git"
            };
            var result = remote.TryGetCreatePullRequestURL(out var url, branch);

            Assert.True(result);
            Assert.Contains(expectedEncoded, url, System.StringComparison.OrdinalIgnoreCase);
        }

        // ================================================================
        // 🌪️ 環境異常・カオステスト（Environmental Chaos）
        // ================================================================

        /// <summary>
        /// @adversarial @category chaos @severity medium
        /// TryGetVisitURL でポート付きHTTP URLが正しく処理されること
        /// </summary>
        [Theory]
        [InlineData("https://gitlab.local:8443/group/project.git", "https://gitlab.local:8443/group/project")]
        [InlineData("http://gitea.local:3000/user/repo", "http://gitea.local:3000/user/repo")]
        public void TryGetVisitURL_HttpWithCustomPort_IncludesPort(string input, string expected)
        {
            var remote = new Remote { URL = input };
            Assert.True(remote.TryGetVisitURL(out var url));
            Assert.Equal(expected, url);
        }
    }
}
