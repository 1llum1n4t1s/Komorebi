using Komorebi.Models;

namespace Komorebi.Tests.Models
{
    /// <summary>
    /// Commit.ParseDecorators / ParseParents / GetFriendlyName に対する嫌がらせテスト。
    /// 短い入力の早期リターン、未知プレフィックス、IsMerged の状態遷移を攻撃する。
    /// </summary>
    public class CommitAdversarialTests
    {
        // ===============================================================
        // 🗡️ 境界値・極端入力（Boundary Assault）
        // ===============================================================

        /// <adversarial category="boundary" severity="critical" />
        /// <summary>空文字列ではデコレーターが作られないこと</summary>
        [Fact]
        public void ParseDecorators_EmptyString_ReturnsEmpty()
        {
            var commit = new Commit();
            commit.ParseDecorators("");
            Assert.Empty(commit.Decorators);
        }

        // ===============================================================
        // 🎭 型パンチ・プロトコル違反（Type Punching）
        // ===============================================================

        /// <adversarial category="type" severity="high" />
        /// <summary>認識されないプレフィックスのデコレーションは無視されること</summary>
        [Theory]
        [InlineData("unknown/prefix/branch")]
        [InlineData("STASH: refs/stash")]
        public void ParseDecorators_UnknownPrefix_Ignored(string data)
        {
            var commit = new Commit();
            commit.ParseDecorators(data);
            Assert.Empty(commit.Decorators);
        }
    }
}
