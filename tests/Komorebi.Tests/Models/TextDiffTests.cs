// nullable 移行未実施。1 ファイルずつ null 注釈を入れてこの 2 行を削除していく。
#nullable disable warnings
using Komorebi.Models;

namespace Komorebi.Tests.Models
{
    public class TextDiffTests
    {
        #region TextDiff.MakeSelection

        [Fact]
        public void MakeSelection_AllNormalLines_NoChanges()
        {
            var diff = new TextDiff();
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Indicator, "@@ -1,3 +1,3 @@", 0, 0));
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Normal, "line1", 1, 1));
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Normal, "line2", 2, 2));
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Normal, "line3", 3, 3));

            var sel = diff.MakeSelection(1, 4, false, false);
            Assert.False(sel.HasChanges);
            Assert.Equal(0, sel.IgnoredAdds);
            Assert.Equal(0, sel.IgnoredDeletes);
        }

        [Fact]
        public void MakeSelection_WithAddedLine_Combined_HasChanges()
        {
            var diff = new TextDiff();
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Indicator, "@@ -1,1 +1,2 @@", 0, 0));
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Normal, "line1", 1, 1));
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Added, "new line", 0, 2));

            var sel = diff.MakeSelection(1, 3, true, false);
            Assert.True(sel.HasChanges);
        }

        [Fact]
        public void MakeSelection_WithDeletedLine_Combined_HasChanges()
        {
            var diff = new TextDiff();
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Indicator, "@@ -1,2 +1,1 @@", 0, 0));
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Normal, "line1", 1, 1));
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Deleted, "removed", 2, 0));

            var sel = diff.MakeSelection(1, 3, true, false);
            Assert.True(sel.HasChanges);
        }

        [Fact]
        public void MakeSelection_AddedLine_OldSide_NotCombined_NoChanges()
        {
            var diff = new TextDiff();
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Indicator, "@@ -1,1 +1,2 @@", 0, 0));
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Added, "new line", 0, 1));

            // isOldSide=true, isCombined=false: added lines don't count as changes on the old side
            var sel = diff.MakeSelection(1, 2, false, true);
            Assert.False(sel.HasChanges);
        }

        [Fact]
        public void MakeSelection_DeletedLine_NewSide_NotCombined_NoChanges()
        {
            var diff = new TextDiff();
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Indicator, "@@ -1,2 +1,1 @@", 0, 0));
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Deleted, "removed", 1, 0));

            // isOldSide=false, isCombined=false: deleted lines don't count as changes on the new side
            var sel = diff.MakeSelection(1, 2, false, false);
            Assert.False(sel.HasChanges);
        }

        [Fact]
        public void MakeSelection_AddedLine_NewSide_NotCombined_HasChanges()
        {
            var diff = new TextDiff();
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Indicator, "@@ -1,1 +1,2 @@", 0, 0));
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Added, "new line", 0, 1));

            // isOldSide=false, isCombined=false: added lines are changes on the new side
            var sel = diff.MakeSelection(1, 2, false, false);
            Assert.True(sel.HasChanges);
        }

        [Fact]
        public void MakeSelection_DeletedLine_OldSide_NotCombined_HasChanges()
        {
            var diff = new TextDiff();
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Indicator, "@@ -1,2 +1,1 @@", 0, 0));
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Deleted, "removed", 1, 0));

            // isOldSide=true, isCombined=false: deleted lines are changes on the old side
            var sel = diff.MakeSelection(1, 2, false, true);
            Assert.True(sel.HasChanges);
        }

        [Fact]
        public void MakeSelection_CountsIgnoredAddsAndDeletes_BeforeSelection()
        {
            var diff = new TextDiff();
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Indicator, "@@ -1,5 +1,5 @@", 0, 0));
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Added, "add1", 0, 1));
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Deleted, "del1", 1, 0));
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Added, "add2", 0, 2));
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Normal, "normal", 2, 3));

            // Select only line 5 (1-indexed) which is the Normal line
            var sel = diff.MakeSelection(5, 5, true, false);
            Assert.Equal(2, sel.IgnoredAdds);
            Assert.Equal(1, sel.IgnoredDeletes);
        }

        #endregion

        #region TextInlineChange.Compare - Identical Strings

        [Fact]
        public void Compare_IdenticalStrings_ReturnsEmpty()
        {
            var result = TextInlineChange.Compare("hello", "hello");
            Assert.Empty(result);
        }

        #endregion

        #region TextInlineChange.Compare - Completely Different

        [Fact]
        public void Compare_CompletelyDifferent_SingleWordEach_ReturnsSingleChange()
        {
            var result = TextInlineChange.Compare("abc", "xyz");
            Assert.NotEmpty(result);
            // The entire old text is deleted, entire new text is added
            var total = result.Sum(c => c.DeletedCount);
            Assert.Equal(3, total); // "abc" has length 3
            var totalAdded = result.Sum(c => c.AddedCount);
            Assert.Equal(3, totalAdded); // "xyz" has length 3
        }

        #endregion

        #region TextInlineChange.Compare - Simple Addition

        [Fact]
        public void Compare_EmptyOld_AllAdded()
        {
            var result = TextInlineChange.Compare("", "hello");
            Assert.NotEmpty(result);
            Assert.True(result[0].AddedCount > 0);
            Assert.Equal(0, result[0].DeletedCount);
            Assert.True(result.All(c => c.DeletedCount == 0));
            var totalAdded = result.Sum(c => c.AddedCount);
            Assert.Equal(5, totalAdded);
        }

        [Fact]
        public void Compare_EmptyNew_AllDeleted()
        {
            var result = TextInlineChange.Compare("hello", "");
            Assert.NotEmpty(result);
            Assert.True(result[0].DeletedCount > 0);
            Assert.Equal(0, result[0].AddedCount);
            Assert.True(result.All(c => c.AddedCount == 0));
            var totalDeleted = result.Sum(c => c.DeletedCount);
            Assert.Equal(5, totalDeleted);
        }

        #endregion

        #region TextInlineChange.Compare - Delimiter-Based Chunking

        [Fact]
        public void Compare_ChangeInsideBrackets()
        {
            // "func(old)" -> "func(new)"
            var result = TextInlineChange.Compare("func(old)", "func(new)");
            Assert.NotEmpty(result);
            // "old" deleted, "new" added; "func", "(", ")" unchanged
            var totalDeleted = result.Sum(c => c.DeletedCount);
            var totalAdded = result.Sum(c => c.AddedCount);
            Assert.Equal(3, totalDeleted); // "old"
            Assert.Equal(3, totalAdded);   // "new"
        }

        #endregion

        #region TextInlineChange.Compare - Position Correctness

        [Fact]
        public void Compare_DeletedStart_PositionIsCorrect()
        {
            // "abc def" -> "xyz def"
            // 'abc' starts at position 0
            var result = TextInlineChange.Compare("abc def", "xyz def");
            Assert.NotEmpty(result);
            var firstChange = result[0];
            Assert.Equal(0, firstChange.DeletedStart);
            Assert.Equal(3, firstChange.DeletedCount);
        }

        [Fact]
        public void Compare_ChangeAtEnd_CorrectPositions()
        {
            // "hello world" -> "hello earth"
            // "world" starts at position 6 in old, "earth" starts at position 6 in new
            var result = TextInlineChange.Compare("hello world", "hello earth");
            Assert.NotEmpty(result);
            var change = result[0];
            Assert.Equal(6, change.DeletedStart); // "world" position
            Assert.Equal(5, change.DeletedCount);
            Assert.Equal(6, change.AddedStart);   // "earth" position
            Assert.Equal(5, change.AddedCount);
        }

        #endregion

        #region TextInlineChange.Compare - Merging Adjacent Changes

        [Fact]
        public void Compare_AdjacentSmallChanges_AreMerged()
        {
            // When two changes are separated by a single character in both old and new,
            // they get merged (midSizeOld == 1 && midSizeNew == 1)
            // "a.b" -> "x.y" -- 'a' and 'b' are different, separated by '.' (1 chunk each side)
            var result = TextInlineChange.Compare("a.b", "x.y");
            // All three chunks (a, ., b) vs (x, ., y) -- the gap between 'a'->'x' and 'b'->'y' is '.' (1 chunk)
            // So they should be merged into a single change
            Assert.Single(result);
            Assert.Equal(3, result[0].DeletedCount); // "a.b" all 3 chars
            Assert.Equal(3, result[0].AddedCount);   // "x.y" all 3 chars
        }

        #endregion

        #region TextDiff.GenerateNewPatchFromSelection

        [Fact]
        public void GenerateNewPatchFromSelection_Forward_WritesCorrectPatch()
        {
            var diff = new TextDiff();
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Indicator, "@@ -0,0 +1,3 @@", 0, 0));
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Added, "line1", 0, 1));
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Added, "line2", 0, 2));
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Added, "line3", 0, 3));

            var change = new Change { Path = "test.txt" };
            var selection = new TextDiffSelection { StartLine = 2, EndLine = 4 };

            var tempFile = Path.GetTempFileName();
            try
            {
                diff.GenerateNewPatchFromSelection(change.Path, "", selection, false, tempFile);
                var content = File.ReadAllText(tempFile);

                Assert.Contains("diff --git a/test.txt b/test.txt", content);
                Assert.Contains("new file mode 100644", content);
                Assert.Contains("+line1", content);
                Assert.Contains("+line2", content);
                Assert.Contains("+line3", content);
            }
            finally
            {
                File.Delete(tempFile);
            }
        }

        [Fact]
        public void GenerateNewPatchFromSelection_Tracked_NoNewFileMode()
        {
            var diff = new TextDiff();
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Indicator, "@@ -0,0 +1,1 @@", 0, 0));
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Added, "line1", 0, 1));

            var change = new Change { Path = "test.txt" };
            var selection = new TextDiffSelection { StartLine = 1, EndLine = 2 };

            var tempFile = Path.GetTempFileName();
            try
            {
                diff.GenerateNewPatchFromSelection(change.Path, "abcdef12", selection, false, tempFile);
                var content = File.ReadAllText(tempFile);

                Assert.DoesNotContain("new file mode", content);
                Assert.Contains("index 00000000...abcdef12", content);
            }
            finally
            {
                File.Delete(tempFile);
            }
        }

        [Fact]
        public void GenerateNewPatchFromSelection_Revert_WritesRevertPatch()
        {
            var diff = new TextDiff();
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Indicator, "@@ -0,0 +1,3 @@", 0, 0));
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Added, "line1", 0, 1));
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Added, "line2", 0, 2));
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Added, "line3", 0, 3));

            var change = new Change { Path = "test.txt" };
            var selection = new TextDiffSelection { StartLine = 2, EndLine = 3 };

            var tempFile = Path.GetTempFileName();
            try
            {
                diff.GenerateNewPatchFromSelection(change.Path, "", selection, true, tempFile);
                var content = File.ReadAllText(tempFile);

                Assert.Contains("diff --git a/test.txt b/test.txt", content);
                Assert.Contains("--- a/test.txt", content);
                // In revert mode, selected lines are prefixed with '+', unselected added lines with ' '
                Assert.Contains("+line2", content);
            }
            finally
            {
                File.Delete(tempFile);
            }
        }

        [Fact]
        public void GenerateNewPatchFromSelection_SkipsNonAddedLines()
        {
            var diff = new TextDiff();
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Indicator, "@@ -0,0 +1,2 @@", 0, 0));
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Normal, "unchanged", 1, 1));
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Added, "added", 0, 2));

            var change = new Change { Path = "test.txt" };
            var selection = new TextDiffSelection { StartLine = 1, EndLine = 3 };

            var tempFile = Path.GetTempFileName();
            try
            {
                diff.GenerateNewPatchFromSelection(change.Path, "", selection, false, tempFile);
                var content = File.ReadAllText(tempFile);

                // Normal lines should be skipped in forward mode
                Assert.DoesNotContain("+unchanged", content);
                Assert.Contains("+added", content);
            }
            finally
            {
                File.Delete(tempFile);
            }
        }

        #endregion

        #region TextDiff.GeneratePatchFromSelection

        [Fact]
        public void GeneratePatchFromSelection_BasicPatch_HasCorrectHeaders()
        {
            var diff = new TextDiff();
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Indicator, "@@ -1,3 +1,3 @@", 0, 0));
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Normal, "line1", 1, 1));
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Deleted, "old", 2, 0));
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Added, "new", 0, 2));
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Normal, "line3", 3, 3));

            var change = new Change { Path = "test.txt" };
            var selection = new TextDiffSelection
            {
                StartLine = 1,
                EndLine = 5,
                IgnoredAdds = 0,
                IgnoredDeletes = 0
            };

            var tempFile = Path.GetTempFileName();
            try
            {
                diff.GeneratePatchFromSelection(change.Path, "abc123", selection, false, tempFile);
                var content = File.ReadAllText(tempFile);

                Assert.Contains("diff --git a/test.txt b/test.txt", content);
                Assert.Contains("index 00000000...abc123 100644", content);
                Assert.Contains("--- a/test.txt", content);
                Assert.Contains("+++ b/test.txt", content);
            }
            finally
            {
                File.Delete(tempFile);
            }
        }

        [Fact]
        public void GeneratePatchFromSelection_RenamedFile_UsesNewPathForBothSides()
        {
            // upstream 5a35c415: リネーム/コピーファイルでも両側とも変更後パスを使う
            // （旧挙動の `--- a/<OriginalPath>` だと git apply が reject するケースがあった）
            var diff = new TextDiff();
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Indicator, "@@ -1,1 +1,1 @@", 0, 0));
            diff.Lines.Add(new TextDiffLine(TextDiffLineType.Normal, "line1", 1, 1));

            var change = new Change { Path = "new_name.txt", OriginalPath = "old_name.txt" };
            var selection = new TextDiffSelection { StartLine = 1, EndLine = 2 };

            var tempFile = Path.GetTempFileName();
            try
            {
                diff.GeneratePatchFromSelection(change.Path, "abc123", selection, false, tempFile);
                var content = File.ReadAllText(tempFile);

                Assert.Contains("--- a/new_name.txt", content);
                Assert.Contains("+++ b/new_name.txt", content);
                Assert.DoesNotContain("old_name.txt", content);
            }
            finally
            {
                File.Delete(tempFile);
            }
        }

        #endregion

        #region TextInlineChange.Compare - Edge Cases

        [Fact]
        public void Compare_LongIdenticalPrefix_SmallDiffAtEnd()
        {
            // Use a space delimiter to separate prefix from diff part,
            // so the chunker creates separate chunks for the identical prefix and the diff
            var prefix = new string('x', 100);
            var result = TextInlineChange.Compare(prefix + " old", prefix + " new");
            Assert.NotEmpty(result);
            var totalDeleted = result.Sum(c => c.DeletedCount);
            var totalAdded = result.Sum(c => c.AddedCount);
            Assert.Equal(3, totalDeleted);
            Assert.Equal(3, totalAdded);
        }

        [Fact]
        public void Compare_LongIdenticalSuffix_SmallDiffAtStart()
        {
            var suffix = new string('y', 100);
            var result = TextInlineChange.Compare("old " + suffix, "new " + suffix);
            Assert.NotEmpty(result);
            var totalDeleted = result.Sum(c => c.DeletedCount);
            var totalAdded = result.Sum(c => c.AddedCount);
            Assert.Equal(3, totalDeleted);
            Assert.Equal(3, totalAdded);
        }

        [Fact]
        public void Compare_MultipleSpaces_AsSeparateChunks()
        {
            // Spaces are delimiters, each space is its own chunk
            var result = TextInlineChange.Compare("a  b", "a   b");
            Assert.NotEmpty(result);
            // One space added
            var totalAdded = result.Sum(c => c.AddedCount);
            Assert.Equal(1, totalAdded);
        }

        #endregion

    }
}
