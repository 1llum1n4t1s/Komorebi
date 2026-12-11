using Komorebi.ViewModels;

namespace Komorebi.Tests.ViewModels;

public class BinaryFileViewerTests
{
    [Fact]
    public void TryDeleteTemporary_LockedFile_DoesNotThrow()
    {
        var path = Path.Combine(Path.GetTempPath(), $"komorebi-binviewer-{Guid.NewGuid():N}.tmp");
        File.WriteAllText(path, "x");
        try
        {
            // Windows では開いたままのファイルは削除できず IOException になる（以前は IsLoading 更新より前に伝播した）
            using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                var ex = Record.Exception(() => BinaryFileViewer.TryDeleteTemporary(path));
                Assert.Null(ex);
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void TryDeleteTemporary_NullOrMissing_IsNoOp()
    {
        BinaryFileViewer.TryDeleteTemporary(null);
        BinaryFileViewer.TryDeleteTemporary(Path.Combine(Path.GetTempPath(), $"komorebi-missing-{Guid.NewGuid():N}.tmp"));
    }

    [Fact]
    public async Task LoadAsync_RevisionExtractionFails_StopsLoading()
    {
        var missingRepo = Path.Combine(Path.GetTempPath(), $"komorebi-no-repo-{Guid.NewGuid():N}");
        var viewer = new BinaryFileViewer(missingRepo, "a.bin", "0000000000000000000000000000000000000000");

        await viewer.LoadAsync();

        Assert.False(viewer.IsLoading);
        Assert.Null(viewer.Content);
    }
}
