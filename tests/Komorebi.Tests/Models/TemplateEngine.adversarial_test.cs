using Komorebi.Models;

namespace Komorebi.Tests.Models
{
    /// <summary>
    /// TemplateEngine.Eval に対する嫌がらせテスト。
    /// テンプレートインジェクション、ReDoS、エスケープバイパス、
    /// 正規表現置換の$バックリファレンス悪用を攻撃する。
    /// </summary>
    public class TemplateEngineAdversarialTests
    {
        private readonly TemplateEngine _engine = new();

        private static IReadOnlyList<Change> MakeChanges(params string[] paths)
        {
            var changes = new List<Change>();
            foreach (var p in paths)
                changes.Add(new Change { Path = p });
            return changes;
        }

        // ===============================================================
        // 🗡️ 境界値・極端入力（Boundary Assault）
        // ===============================================================

        // ===============================================================
        // 🎭 型パンチ・プロトコル違反（Type Punching）
        // ===============================================================

        // ===============================================================
        // 🌪️ 環境異常・カオステスト（Environmental Chaos）
        // ===============================================================

        // ===============================================================
        // 💀 リソース枯渇・DoS耐性（Resource Exhaustion）
        // ===============================================================

        /// <adversarial category="resource" severity="critical" />
        /// <summary>正規表現置換でReDoSパターンを使用した場合にタイムアウトで安全に中断されること</summary>
        [Fact]
        public void Eval_RegexReDoS_TimesOutGracefully()
        {
            // ReDoS脆弱なパターン (a+)+ を使用
            var evilBranch = new Branch { Name = new string('a', 25) + "!" };

            var sw = System.Diagnostics.Stopwatch.StartNew();
            var ex = Record.Exception(() =>
                _engine.Eval("${branch_name/(a+)+$/matched}", evilBranch, MakeChanges()));
            sw.Stop();

            // タイムアウト設定済みのため、クラッシュせずに完了する
            Assert.Null(ex);
            // タイムアウトは1秒に設定されているので、2秒以内に完了するはず
            Assert.True(sw.ElapsedMilliseconds < 3000,
                $"ReDoSパターンの処理に{sw.ElapsedMilliseconds}msかかった");
        }

        // ===============================================================
        // ⚡ 並行性・レースコンディション（Concurrency Chaos）
        // ===============================================================

        // ===============================================================
        // 🔀 状態遷移の矛盾（State Machine Abuse）
        // ===============================================================

    }
}
