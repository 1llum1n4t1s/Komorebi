// nullable 移行未実施。1 ファイルずつ null 注釈を入れてこの 2 行を削除していく。
#nullable disable warnings
using System;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;

namespace Komorebi.ViewModels;

/// <summary>
/// ブランチ名を変更するダイアログのViewModel。
/// 新しいブランチ名のバリデーション（必須入力、形式チェック、重複チェック）を行う。
/// </summary>
public class RenameBranch : Popup
{
    /// <summary>
    /// リネーム対象のブランチ。
    /// </summary>
    public Models.Branch Target
    {
        get;
    }

    /// <summary>
    /// 新しいブランチ名（必須、正規表現による形式チェック、重複チェック付き）。
    /// </summary>
    [Required(ErrorMessageResourceType = typeof(ValidationMessages), ErrorMessageResourceName = nameof(ValidationMessages.BranchNameRequired))]
    [CustomValidation(typeof(RenameBranch), nameof(ValidateBranchName))]
    public string Name
    {
        get => _name;
        set => SetProperty(ref _name, value, true);
    }

    /// <summary>
    /// リポジトリとリネーム対象のブランチを指定してダイアログを初期化する。
    /// 現在のブランチ名をデフォルト値として設定する。
    /// </summary>
    public RenameBranch(Repository repo, Models.Branch target)
    {
        _repo = repo;
        _name = target.Name;
        Target = target;
    }

    /// <summary>
    /// ブランチ名の重複をバリデーションする。
    /// 同名のローカルブランチが既に存在する場合はエラーを返す。
    /// </summary>
    public static ValidationResult ValidateBranchName(string name, ValidationContext ctx)
    {
        if (ctx.ObjectInstance is RenameBranch rename)
        {
            if (!Models.RefName.IsValidBranchName(name))
                return new ValidationResult(ValidationMessages.BranchNameInvalid);

            // 同名のローカルブランチが存在するかチェック（自分自身は除外）
            foreach (var b in rename._repo.Branches)
            {
                if (b.IsLocal && b != rename.Target && b.Name.Equals(name, StringComparison.Ordinal))
                    return new ValidationResult(ValidationMessages.BranchExists);
            }
        }

        return ValidationResult.Success;
    }

    protected override void TrimInputs()
    {
        Name = Name?.Trim();
    }

    /// <summary>
    /// ブランチのリネームを実行する。
    /// 名前が変更されていない場合は何もせず成功を返す。
    /// リネーム後はUIフィルタの更新とブランチ一覧の再読み込みを行う。
    /// </summary>
    public override async Task<bool> Sure()
    {
        // 名前が変更されていない場合は即座に成功
        if (Target.Name.Equals(_name, StringComparison.Ordinal))
            return true;

        ProgressDescription = App.Text("Progress.RenamingBranch", Target.Name);

        var log = _repo.CreateLog($"Rename Branch '{Target.Name}'");
        Use(log);

        var isCurrent = Target.IsCurrent;
        var oldName = Target.FullName;

        // Watcher ロックは git コマンド実行範囲に限定し、MarkBranchesDirtyManually は
        // ロック解除後に呼ぶ。ロック中に呼ぶと、ロック解除後に届く FS イベントが Refresh をキャンセルする。
        bool succ;
        using (_repo.LockWatcher())
        {
            // git branch -m コマンドでリネーム実行
            succ = await new Commands.Branch(_repo.FullPath, Target.Name)
                .Use(log)
                .RenameAsync(_name);

            // リネーム成功時はUIフィルタのブランチ名を更新
            if (succ)
            {
                _repo.UIStates.RenameBranchFilter(Target.FullName, _name);

                // 上流 0bf494f9: ピン留め中のブランチは改名後の ref 名へ付け替える。
                var pinned = _repo.UIStates.PinnedBranches;
                var pinnedIdx = pinned.IndexOf(Target.FullName);
                if (pinnedIdx >= 0)
                    pinned[pinnedIdx] = $"refs/heads/{_name}";
            }
        }

        log.Complete();
        // ブランチ一覧の再読み込みをトリガー
        _repo.MarkBranchesDirtyManually();

        // 現在のブランチをリネームした場合は更新完了を待機
        if (isCurrent)
        {
            ProgressDescription = App.Text("Progress.WaitingBranchUpdate");
            await Task.Delay(400);
        }

        return succ;
    }

    /// <summary>対象リポジトリ</summary>
    private readonly Repository _repo;
    /// <summary>新しいブランチ名</summary>
    private string _name;
}
