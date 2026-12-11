using System;
using System.IO;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Komorebi.ViewModels;

/// <summary>バイナリを必要な範囲だけ読み込む表示モデル。</summary>
public class BinaryFileViewer : ObservableObject
{
    public string File { get; }

    public bool IsLoading
    {
        get => _isLoading;
        private set => SetProperty(ref _isLoading, value);
    }

    public Models.BinaryFile? Content
    {
        get => _content;
        private set => SetProperty(ref _content, value);
    }

    public BinaryFileViewer(string repo, string file, string? revision)
    {
        _repo = repo;
        File = file;
        _revision = revision;
    }

    public async Task LoadAsync()
    {
        if (_closed || _started)
            return;

        _started = true;
        string? temporary = null;
        try
        {
            var path = Path.Combine(_repo, File);
            if (_revision is not null)
            {
                temporary = Path.GetTempFileName();
                if (!await Commands.SaveRevisionFile.RunAsync(_repo, _revision, File, temporary))
                    return;
                path = temporary;
            }

            // 上流との差分: 読み込み中に閉じても一時ファイルとストリームを残さない。
            if (_closed)
                return;
            Content = new Models.BinaryFile(path, temporary is not null);
            temporary = null;
        }
        catch (Exception ex)
        {
            if (!_closed)
                App.RaiseException(_repo, ex.Message);
        }
        finally
        {
            // 一時ファイルの削除失敗（ロック中など）で IsLoading が true のまま残らないよう、先に確定させる。
            IsLoading = false;
            TryDeleteTemporary(temporary);
        }
    }

    /// <summary>所有権を BinaryFile へ移せなかった一時ファイルを削除する。失敗は無視する（次回の一時領域掃除に任せる）。</summary>
    internal static void TryDeleteTemporary(string? temporary)
    {
        if (temporary is null)
            return;

        try
        {
            System.IO.File.Delete(temporary);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Models.Logger.Log($"一時ファイルの削除に失敗: {temporary} - {ex.Message}", Models.LogLevel.Warning);
        }
    }

    public void Cleanup()
    {
        _closed = true;
        Content?.Dispose();
        Content = null;
    }

    private readonly string _repo;
    private readonly string? _revision;
    private bool _isLoading = true;
    private bool _started;
    private bool _closed;
    private Models.BinaryFile? _content;
}
