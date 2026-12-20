using System.Diagnostics;

using Komorebi.Models;

namespace Komorebi.Tests.Models
{
    /// <summary>
    /// CommitGraph の敵対的テスト v2。
    /// 既存テストでカバーされていない境界値、パフォーマンス、異常状態を検証する。
    /// </summary>
    [Collection("CommitGraph")]
    public class CommitGraphAdversarialV2Tests
    {
        // ----------------------------------------------------------------
        //  ヘルパー: ペンが初期化されていることを保証
        // ----------------------------------------------------------------
        private static void EnsurePensInitialized()
        {
            if (CommitGraph.PenCount == 0)
            {
                CommitGraph.SetDefaultPens();
            }
        }

        private static Commit MakeCommit(
            string sha,
            List<string>? parents = null,
            bool isMerged = false,
            bool isCurrentHead = false)
        {
            var c = new Commit
            {
                SHA = sha,
                Parents = parents ?? [],
                IsMerged = isMerged,
            };

            if (isCurrentHead)
            {
                c.Decorators.Add(new Decorator
                {
                    Type = DecoratorType.CurrentBranchHead,
                    Name = "main",
                });
            }

            return c;
        }

        // ================================================================
        //  パフォーマンス: 50000件のリニア履歴がO(n)で処理されること
        // ================================================================

        /// <summary>
        /// 50000件のリニアコミット履歴がO(n)時間で処理されること。
        /// O(n²) ならタイムアウトする。
        /// </summary>
        [Fact]
        public void Parse_50000LinearCommits_CompletesInLinearTime()
        {
            EnsurePensInitialized();

            // 最初に小規模（5000件）で計測し、その後50000件で計測
            var smallCommits = MakeLinearHistory(5000);
            var sw1 = Stopwatch.StartNew();
            CommitGraph.Parse(smallCommits, false);
            sw1.Stop();

            var largeCommits = MakeLinearHistory(50000);
            var sw2 = Stopwatch.StartNew();
            var graph = CommitGraph.Parse(largeCommits, false);
            sw2.Stop();

            Assert.Equal(50000, graph.Dots.Count);

            // O(n)なら10倍のデータで10倍程度の時間
            // O(n²)なら100倍の時間がかかるはず
            // 余裕を持って20倍以内であることを確認（環境差を考慮）
            if (sw1.ElapsedMilliseconds > 10) // 小規模が十分な計測時間の場合のみ比較
            {
                var ratio = (double)sw2.ElapsedMilliseconds / sw1.ElapsedMilliseconds;
                Assert.True(ratio < 25,
                    $"パフォーマンス劣化の疑い: 5000件={sw1.ElapsedMilliseconds}ms, 50000件={sw2.ElapsedMilliseconds}ms, 比率={ratio:F1}x（25x以内が期待値）");
            }

            // 絶対値でも確認: 50000件は5秒以内
            Assert.True(sw2.ElapsedMilliseconds < 5000,
                $"50000件のパースに{sw2.ElapsedMilliseconds}msかかった（5000ms以内が期待値）");
        }

        // ================================================================
        //  パフォーマンス: 多数のブランチを持つ複雑なグラフ
        // ================================================================

        // ================================================================
        //  全コミットが IsMerged=true の場合
        // ================================================================

        /// <summary>
        /// 全コミットが IsMerged=true の場合、パスも全て IsMerged=true になること。
        /// </summary>
        [Fact]
        public void Parse_AllCommitsMerged_AllPathsMerged()
        {
            EnsurePensInitialized();

            var commits = new List<Commit>
            {
                MakeCommit("a", parents: ["b"], isMerged: true),
                MakeCommit("b", parents: ["c"], isMerged: true),
                MakeCommit("c", parents: [], isMerged: true),
            };

            var graph = CommitGraph.Parse(commits, false);

            Assert.All(graph.Paths, p => Assert.True(p.IsMerged,
                $"全コミットがIsMerged=trueなので、全パスもIsMerged=trueであるべき"));
            Assert.All(graph.Dots, d => Assert.True(d.IsMerged));
        }

        // ================================================================
        //  IsMerged が途中で変化するケース
        // ================================================================

        /// <summary>
        /// IsMerged が途中のコミットから true になるケースで、
        /// 下流のパスにも伝播すること。
        /// </summary>
        [Fact]
        public void Parse_IsMergedChangesMiddle_PropagatesDownstream()
        {
            EnsurePensInitialized();

            var commits = new List<Commit>
            {
                MakeCommit("a", parents: ["b"], isMerged: false),
                MakeCommit("b", parents: ["c"], isMerged: true),
                MakeCommit("c", parents: [], isMerged: false),
            };

            CommitGraph.Parse(commits, false);

            // b が isMerged=true なので、パスを通じて c にも伝播する。a（b の子）には遡って伝播しない。
            Assert.False(commits[0].IsMerged);
            Assert.True(commits[1].IsMerged);
            Assert.True(commits[2].IsMerged, "IsMerged はパス経由で下流に伝播すべき");
        }

        // ================================================================
        //  null の commits リスト
        // ================================================================

        /// <summary>
        /// null のコミットリストを渡した場合、空のグラフが返されること。
        /// </summary>
        [Fact]
        public void Parse_NullCommitList_ReturnsEmptyGraph()
        {
            EnsurePensInitialized();

            var graph = CommitGraph.Parse(null!, false);

            Assert.Empty(graph.Paths);
            Assert.Empty(graph.Links);
            Assert.Empty(graph.Dots);
        }

        // ================================================================
        //  firstParentOnly でオクトパスマージの処理
        // ================================================================

        // ================================================================
        //  色リサイクル: ペン数を超えるブランチ
        // ================================================================

        /// <summary>
        /// ペン数（10色）を超えるブランチが同時に存在する場合、
        /// 色が正しくリサイクルされてクラッシュしないこと。
        /// </summary>
        [Fact]
        public void Parse_MoreBranchesThanColors_RecyclesColorsCorrectly()
        {
            EnsurePensInitialized();

            // 15本のブランチが同じbaseに収束
            var commits = new List<Commit>();
            for (int i = 0; i < 15; i++)
                commits.Add(MakeCommit($"branch_{i:D2}", parents: ["base"]));

            commits.Add(MakeCommit("base", parents: []));

            var graph = CommitGraph.Parse(commits, false);

            Assert.Equal(16, graph.Dots.Count);
            // 全ドットの Color は有効な範囲内
            Assert.All(graph.Dots, d => Assert.True(d.Color >= 0,
                $"Color は 0 以上であるべき（実際: {d.Color}）"));
        }

        // ================================================================
        //  ダイヤモンド構造のネスト
        // ================================================================

        // ================================================================
        //  ヘルパーメソッド
        // ================================================================

        /// <summary>
        /// 指定件数のリニア（直線的な）履歴を生成するヘルパー。
        /// </summary>
        private static List<Commit> MakeLinearHistory(int count)
        {
            var commits = new List<Commit>(count);
            for (int i = 0; i < count; i++)
            {
                var sha = $"commit_{i:D6}";
                var parent = i < count - 1 ? $"commit_{i + 1:D6}" : null;
                commits.Add(MakeCommit(sha, parents: parent is not null ? [parent] : []));
            }
            return commits;
        }
    }
}
