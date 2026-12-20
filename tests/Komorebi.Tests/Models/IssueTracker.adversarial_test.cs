// nullable 移行未実施。1 ファイルずつ null 注釈を入れてこの 2 行を削除していく。
#nullable disable warnings
using Komorebi.Models;

namespace Komorebi.Tests.Models
{
    /// <summary>
    /// IssueTracker に対する嫌がらせテスト。
    /// ReDoS、正規表現インジェクション、URLテンプレートインジェクションを攻撃する。
    /// </summary>
    public class IssueTrackerAdversarialTests
    {
        // ===============================================================
        // 🗡️ 境界値・極端入力（Boundary Assault）
        // ===============================================================

        /// <adversarial category="boundary" severity="critical" />
        /// <summary>RegexStringにnull/空/空白を設定してもクラッシュしないこと</summary>
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("\t\n")]
        public void RegexString_NullOrWhitespace_SetsRegexNull(string? pattern)
        {
            var tracker = new IssueTracker();
            var ex = Record.Exception(() => tracker.RegexString = pattern);
            Assert.Null(ex);
            Assert.False(tracker.IsRegexValid);
        }

        // ===============================================================
        // 💀 リソース枯渇・DoS耐性（Resource Exhaustion）
        // ===============================================================

        /// <adversarial category="resource" severity="critical" />
        /// <summary>ReDoS脆弱な正規表現パターンがタイムアウトで安全に中断されること</summary>
        [Fact]
        public void RegexString_ReDoSPattern_TimesOutGracefully()
        {
            var tracker = new IssueTracker();

            // (a+)+ は古典的なReDoSパターン
            tracker.RegexString = @"(a+)+$";
            Assert.True(tracker.IsRegexValid);

            tracker.URLTemplate = "https://example.com/$1";
            var collector = new InlineElementCollector();
            var evil = new string('a', 30) + "!"; // ReDoSトリガー

            // タイムアウト設定済みのため、RegexMatchTimeoutExceptionが発生しても
            // Matches内でキャッチされ、クラッシュせずに完了する
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var ex = Record.Exception(() => tracker.Matches(collector, evil));
            sw.Stop();

            Assert.Null(ex);
            // タイムアウトは1秒に設定されているので、2秒以内に完了するはず
            Assert.True(sw.ElapsedMilliseconds < 3000,
                $"ReDoSパターンの処理に{sw.ElapsedMilliseconds}msかかった");
        }

        // ===============================================================
        // 🎭 型パンチ・プロトコル違反（Type Punching）
        // ===============================================================

        /// <adversarial category="type" severity="medium" />
        /// <summary>
        /// マッチしたグループ値に "$2" が含まれても、後続のプレースホルダーとして再展開されないこと。
        /// 上流は $1, $2... を順に Replace していたため "a$2-5" が "a5/5" になった。
        /// </summary>
        [Fact]
        public void Matches_GroupValueContainsPlaceholder_IsNotExpandedAgain()
        {
            var tracker = new IssueTracker
            {
                RegexString = @"(\S+)-(\d+)",
                URLTemplate = "$1/$2"
            };
            var collector = new InlineElementCollector();

            tracker.Matches(collector, "a$2-5");

            Assert.Equal(1, collector.Count);
            Assert.Equal("a$2/5", collector[0].Link);
        }

        // ===============================================================
        // 🌪️ 環境異常・カオステスト（Environmental Chaos）
        // ===============================================================

        /// <adversarial category="chaos" severity="high" />
        /// <summary>メッセージにCRLF/LFが混在する場合でもMultilineモードで全行の行頭にマッチすること</summary>
        [Fact]
        public void Matches_MixedLineEndings_MatchesAcrossLines()
        {
            var tracker = new IssueTracker
            {
                RegexString = @"^#(\d+)",
                URLTemplate = "https://example.com/issues/$1"
            };
            var collector = new InlineElementCollector();

            tracker.Matches(collector, "#1\r\n#2\n#3");

            Assert.Equal(3, collector.Count);
        }

        // ===============================================================
        // 🔀 状態遷移の矛盾（State Machine Abuse）
        // ===============================================================

        /// <adversarial category="state" severity="high" />
        /// <summary>RegexStringを変更した後のMatchesが新しいパターンを使用すること</summary>
        [Fact]
        public void Matches_AfterRegexChange_UsesNewPattern()
        {
            var tracker = new IssueTracker
            {
                RegexString = @"#(\d+)",
                URLTemplate = "https://example.com/$1"
            };

            // パターンを変更
            tracker.RegexString = @"ISSUE-(\d+)";

            var collector = new InlineElementCollector();
            tracker.Matches(collector, "#123 ISSUE-456");

            // 新しいパターンでマッチするはず（#123はマッチしない）
            Assert.Equal(1, collector.Count);
            Assert.Equal("https://example.com/456", collector[0].Link);
        }

    }
}
