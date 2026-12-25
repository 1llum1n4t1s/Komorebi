// nullable 移行未実施。1 ファイルずつ null 注釈を入れてこの 2 行を削除していく。
#nullable disable warnings
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;

namespace Komorebi.ViewModels;

/// <summary>
/// LFSのカスタム追跡パターンを追加するダイアログのViewModel。
/// </summary>
public class LFSTrackCustomPattern : Popup
{
    /// <summary>追跡パターン（例: "*.psd", "Assets/**"）。必須入力。</summary>
    [Required(ErrorMessageResourceType = typeof(ValidationMessages), ErrorMessageResourceName = nameof(ValidationMessages.LFSPatternRequired))]
    public string Pattern
    {
        get => _pattern;
        set => SetProperty(ref _pattern, value, true);
    }

    /// <summary>パターンをファイル名として扱うかどうか（--filenameオプション）。</summary>
    public bool IsFilename
    {
        get;
        set;
    } = false;

    /// <summary>コンストラクタ。対象リポジトリを設定する。</summary>
    public LFSTrackCustomPattern(Repository repo)
    {
        _repo = repo;
    }

    protected override void TrimInputs()
    {
        Pattern = Pattern?.Trim();
    }

    /// <summary>確認ボタン押下時の処理。LFS trackコマンドを実行する。</summary>
    public override async Task<bool> Sure()
    {
        using var lockWatcher = _repo.LockWatcher();
        ProgressDescription = App.Text("Progress.LFSTrack");

        var log = _repo.CreateLog("LFS Add Custom Pattern");
        Use(log);

        var succ = await new Commands.LFS(_repo.FullPath)
            .Use(log)
            .TrackAsync(_pattern, IsFilename);

        log.Complete();
        return succ;
    }

    private readonly Repository _repo = null;
    private string _pattern = string.Empty;
}
