using Komorebi.Models;

namespace Komorebi.Tests.Models
{
    public class StatisticsReportTests
    {
        #region Helpers

        private static User MakeUser(string name, string email)
        {
            return User.FindOrAdd($"{name}±{email}");
        }

        #endregion

        #region AddCommit - Total Count

        [Fact]
        public void AddCommit_All_UsesLocalCalendarMonthForAllAuthorsAndSelection()
        {
            var statistics = new Statistics();
            var january = new DateTime(2025, 1, 1, 0, 15, 0, DateTimeKind.Local);
            var february = new DateTime(2025, 2, 28, 23, 45, 0, DateTimeKind.Local);
            statistics.AddCommit("Alice±calendar-alice@example.invalid", new DateTimeOffset(january).ToUnixTimeSeconds());
            statistics.AddCommit("Bob±calendar-bob@example.invalid", new DateTimeOffset(january).ToUnixTimeSeconds());
            statistics.AddCommit("Alice±calendar-alice@example.invalid", new DateTimeOffset(february).ToUnixTimeSeconds());
            statistics.Complete();

            var report = statistics.All;
            var points = report.Series[0].Values!.Cast<LiveChartsCore.Defaults.DateTimePoint>().OrderBy(x => x.DateTime).ToArray();
            Assert.Equal(3, report.Total);
            Assert.Equal(2, points.Length);
            Assert.Equal(new DateTime(2025, 1, 1), points[0].DateTime);
            Assert.Equal(new DateTime(2025, 2, 1), points[1].DateTime);
            Assert.All(points, point => Assert.Equal(DateTimeKind.Unspecified, point.DateTime.Kind));
            Assert.Equal(2d, points[0].Value);
            Assert.Equal(1d, points[1].Value);

            report.SelectedAuthor = report.Authors.Single(x => x.User.Email == "calendar-alice@example.invalid");
            var selected = report.Series[1].Values!.Cast<LiveChartsCore.Defaults.DateTimePoint>().OrderBy(x => x.DateTime).ToArray();
            Assert.Equal(points.Select(x => x.DateTime), selected.Select(x => x.DateTime));
            Assert.All(selected, point => Assert.Equal(1d, point.Value));
            report.SelectedAuthor = null!;
            Assert.Single(report.Series);
        }

        #endregion

        #region Complete - Authors Sorted by Count

        [Fact]
        public void Complete_SortsAuthorsByCountDescending()
        {
            var start = DateTime.Now.Date;
            var report = new StatisticsReport(StatisticsMode.ThisWeek, start);

            var alice = MakeUser("Alice", "alice-stats@example.com");
            var bob = MakeUser("Bob", "bob-stats@example.com");
            var carol = MakeUser("Carol", "carol-stats@example.com");

            // Bob: 3 commits, Alice: 1 commit, Carol: 2 commits
            report.AddCommit(start, bob);
            report.AddCommit(start, bob);
            report.AddCommit(start, bob);
            report.AddCommit(start, alice);
            report.AddCommit(start, carol);
            report.AddCommit(start, carol);

            report.Complete();

            Assert.Equal(3, report.Authors.Count);
            Assert.Equal("Bob", report.Authors[0].User.Name);
            Assert.Equal(3, report.Authors[0].Count);
            Assert.Equal("Carol", report.Authors[1].User.Name);
            Assert.Equal(2, report.Authors[1].Count);
            Assert.Equal("Alice", report.Authors[2].User.Name);
            Assert.Equal(1, report.Authors[2].Count);
        }

        #endregion

        #region AddCommit - Date Normalization

        [Fact]
        public void AddCommit_ThisWeek_NormalizesToDate()
        {
            var start = new DateTime(2025, 6, 16); // Monday
            var report = new StatisticsReport(StatisticsMode.ThisWeek, start);
            var user = MakeUser("Test", "test-norm-week@example.com");

            // Different times on same day should aggregate
            report.AddCommit(new DateTime(2025, 6, 16, 10, 0, 0), user);
            report.AddCommit(new DateTime(2025, 6, 16, 14, 30, 0), user);

            report.Complete();

            Assert.Equal(2, report.Total);
            // Both commits should be counted (both same day)
            Assert.Single(report.Authors);
            Assert.Equal(2, report.Authors[0].Count);
        }

        #endregion
    }

    public class StatisticsTests
    {
        #region AddCommit - Routing to Sub-Reports

        [Fact]
        public void AddCommit_RecentTimestamp_AppearsInAllReports()
        {
            var stats = new Statistics();
            var now = DateTime.Now;
            var timestamp = new DateTimeOffset(now).ToUnixTimeSeconds();

            // Use a unique author string with ± separator
            stats.AddCommit($"TestUser±test-all-reports@example.com", timestamp);
            stats.Complete();

            // A commit from "now" should appear in all three reports
            Assert.Equal(1, stats.All.Total);
            Assert.Equal(1, stats.Month.Total);
            Assert.Equal(1, stats.Week.Total);
        }

        [Fact]
        public void AddCommit_OldTimestamp_OnlyInAll()
        {
            var stats = new Statistics();
            // Use a timestamp from 2 years ago
            var oldDate = DateTime.Now.AddYears(-2);
            var timestamp = new DateTimeOffset(oldDate).ToUnixTimeSeconds();

            stats.AddCommit($"OldUser±old-user@example.com", timestamp);
            stats.Complete();

            Assert.Equal(1, stats.All.Total);
            Assert.Equal(0, stats.Month.Total);
            Assert.Equal(0, stats.Week.Total);
        }

        #endregion

        #region AddCommit - Author Parsing

        [Fact]
        public void AddCommit_SameEmailDifferentCase_TreatedAsSameUser()
        {
            var stats = new Statistics();
            var now = DateTime.Now;
            var timestamp = new DateTimeOffset(now).ToUnixTimeSeconds();

            // The Statistics.AddCommit normalizes email to lower case
            stats.AddCommit($"Alice±Alice@Example.COM", timestamp);
            stats.AddCommit($"Alice±alice@example.com", timestamp);
            stats.Complete();

            // Should be treated as one author
            Assert.Single(stats.All.Authors);
            Assert.Equal(2, stats.All.Authors[0].Count);
        }

        #endregion
    }
}
