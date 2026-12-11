using Komorebi.Commands;
using Komorebi.Models;

namespace Komorebi.Tests.Commands
{
    public class QueryLocalChangesTests
    {
        // 本番経路（git status --porcelain -z → ParseOutput）のステータス表。
        // 状態の組ごとに代表を1つずつ置く（ワークツリーのみ・インデックスのみ・両方・コンフリクト・未追跡）。
        [Theory]
        [InlineData(" M", ChangeState.None, ChangeState.Modified, ConflictReason.None)]
        [InlineData(" D", ChangeState.None, ChangeState.Deleted, ConflictReason.None)]
        [InlineData("M ", ChangeState.Modified, ChangeState.None, ConflictReason.None)]
        [InlineData("A ", ChangeState.Added, ChangeState.None, ConflictReason.None)]
        [InlineData("MM", ChangeState.Modified, ChangeState.Modified, ConflictReason.None)]
        [InlineData("AD", ChangeState.Added, ChangeState.Deleted, ConflictReason.None)]
        [InlineData("??", ChangeState.None, ChangeState.Untracked, ConflictReason.None)]
        [InlineData("DD", ChangeState.None, ChangeState.Conflicted, ConflictReason.BothDeleted)]
        [InlineData("AU", ChangeState.None, ChangeState.Conflicted, ConflictReason.AddedByUs)]
        [InlineData("UD", ChangeState.None, ChangeState.Conflicted, ConflictReason.DeletedByThem)]
        [InlineData("UA", ChangeState.None, ChangeState.Conflicted, ConflictReason.AddedByThem)]
        [InlineData("DU", ChangeState.None, ChangeState.Conflicted, ConflictReason.DeletedByUs)]
        [InlineData("AA", ChangeState.None, ChangeState.Conflicted, ConflictReason.BothAdded)]
        [InlineData("UU", ChangeState.None, ChangeState.Conflicted, ConflictReason.BothModified)]
        public void ParseOutput_MapsStatusToChangeState(string status, ChangeState index, ChangeState workTree, ConflictReason reason)
        {
            var change = Assert.Single(QueryLocalChanges.ParseOutput($"{status} src/file.cs\0"));

            Assert.Equal(index, change.Index);
            Assert.Equal(workTree, change.WorkTree);
            Assert.Equal(reason, change.ConflictReason);
            Assert.Equal("src/file.cs", change.Path);
        }

        [Theory]
        [InlineData("")]
        [InlineData("M")]
        [InlineData("XY file.cs\0")]
        [InlineData("M\tfile.cs\0")]
        public void ParseOutput_IgnoresMalformedRecords(string output)
        {
            Assert.Empty(QueryLocalChanges.ParseOutput(output));
        }

        [Fact]
        public void ParseOutput_PreservesSpecialCharacters()
        {
            var changes = QueryLocalChanges.ParseOutput(" M line\nbreak\tfile.txt\0?? quote\"file.txt\0");

            Assert.Collection(
                changes,
                change => Assert.Equal("line\nbreak\tfile.txt", change.Path),
                change => Assert.Equal("quote\"file.txt", change.Path));
        }

        [Fact]
        public void ParseOutput_RenameUsesDestinationThenOriginal()
        {
            var change = Assert.Single(QueryLocalChanges.ParseOutput("R  new\nname.txt\0old\tname.txt\0"));

            Assert.Equal(ChangeState.Renamed, change.Index);
            Assert.Equal("new\nname.txt", change.Path);
            Assert.Equal("old\tname.txt", change.OriginalPath);
        }
    }
}
