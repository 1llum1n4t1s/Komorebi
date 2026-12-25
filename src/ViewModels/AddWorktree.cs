// nullable 移行未実施。1 ファイルずつ null 注釈を入れてこの 2 行を削除していく。
#nullable disable warnings
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Threading.Tasks;

namespace Komorebi.ViewModels;

/// <summary>
/// ワークツリー追加ダイアログのViewModel。
/// git worktree addコマンドで新しいワークツリーを作成する。
/// </summary>
public class AddWorktree : Popup
{
    /// <summary>
    /// ワークツリーのパス。必須入力でパスの妥当性チェック付き。
    /// </summary>
    [Required(ErrorMessageResourceType = typeof(ValidationMessages), ErrorMessageResourceName = nameof(ValidationMessages.WorktreePathRequired))]
    [CustomValidation(typeof(AddWorktree), nameof(ValidateWorktreePath))]
    public string Path
    {
        get => _path;
        set => SetProperty(ref _path, value, true);
    }

    /// <summary>
    /// 新しいブランチを作成するかどうかのフラグ。
    /// 切り替え時に選択ブランチをリセットする。
    /// </summary>
    public bool CreateNewBranch
    {
        get => _createNewBranch;
        set
        {
            if (SetProperty(ref _createNewBranch, value, true))
            {
                // 新規ブランチ作成時は選択をクリア、既存ブランチ使用時は先頭を選択する
                if (value)
                    SelectedBranch = string.Empty;
                else
                {
                    SelectedLocalBranch = LocalBranches.Count > 0 ? LocalBranches[0] : null;
                    SelectedBranch = SelectedLocalBranch?.Name ?? string.Empty;
                }
            }
        }
    }

    /// <summary>
    /// ローカルブランチ名のリスト。
    /// </summary>
    public List<Models.Branch> LocalBranches
    {
        get;
        private set;
    }

    /// <summary>
    /// 選択されたブランチ名。
    /// </summary>
    [CustomValidation(typeof(AddWorktree), nameof(ValidateBranchName))]
    public string SelectedBranch
    {
        get => _selectedBranch;
        set
        {
            if (SetProperty(ref _selectedBranch, value, true))
                AutoSelectTrackingBranch();
        }
    }

    /// <summary>
    /// トラッキングブランチを設定するかどうかのフラグ。
    /// 有効にするとトラッキングブランチを自動選択する。
    /// </summary>
    public Models.Branch SelectedLocalBranch
    {
        get => _selectedLocalBranch;
        set
        {
            if (SetProperty(ref _selectedLocalBranch, value))
                SelectedBranch = value?.Name ?? string.Empty;
        }
    }

    public bool SetTrackingBranch
    {
        get => _setTrackingBranch;
        set
        {
            if (SetProperty(ref _setTrackingBranch, value))
                // トラッキングブランチの自動選択を実行する
                AutoSelectTrackingBranch();
        }
    }

    /// <summary>
    /// リモートブランチのリスト。
    /// </summary>
    public List<Models.Branch> RemoteBranches
    {
        get;
        private set;
    }

    /// <summary>
    /// 選択されたトラッキングブランチ。
    /// </summary>
    public Models.Branch SelectedTrackingBranch
    {
        get => _selectedTrackingBranch;
        set => SetProperty(ref _selectedTrackingBranch, value);
    }

    /// <summary>
    /// コンストラクタ。リポジトリのブランチ一覧からローカル・リモートを分類して初期化する。
    /// </summary>
    /// <param name="repo">対象のリポジトリViewModel</param>
    public AddWorktree(Repository repo)
    {
        _repo = repo;

        // ブランチ一覧をローカルとリモートに振り分ける
        LocalBranches = [];
        RemoteBranches = [];
        foreach (var branch in repo.Branches)
        {
            if (branch.IsLocal)
            {
                if (!branch.IsCurrent && !branch.HasWorktree)
                    LocalBranches.Add(branch);
            }
            else
                RemoteBranches.Add(branch);
        }
    }

    /// <summary>選択ブランチを別のワークツリーとして開く既定値を設定する。</summary>
    public AddWorktree(Repository repo, Models.Branch branch) : this(repo)
    {
        var parent = System.IO.Path.GetFullPath(System.IO.Path.Combine(repo.FullPath, ".."));
        var isWorktree = repo.GitDir.Replace('\\', '/').Contains("/worktrees/", StringComparison.Ordinal) &&
            File.Exists(System.IO.Path.Combine(repo.GitDir, "commondir"));
        var folder = isWorktree ? parent : System.IO.Path.Combine(parent, $"{System.IO.Path.GetFileName(repo.FullPath)}-worktrees");
        Path = System.IO.Path.Combine(folder, branch.Name.Replace('/', '-').Replace('\\', '-'));
        CreateNewBranch = !branch.IsLocal;
        if (branch.IsLocal)
            SelectedLocalBranch = branch;
        else
        {
            SelectedBranch = branch.Name;
            SetTrackingBranch = true;
            SelectedTrackingBranch = branch;
        }
    }

    /// <summary>
    /// ワークツリーパスが空でなく、指定ディレクトリが空であることを検証する。
    /// </summary>
    /// <param name="path">検証するパス</param>
    /// <param name="ctx">バリデーションコンテキスト</param>
    /// <returns>バリデーション結果</returns>
    public static ValidationResult ValidateWorktreePath(string path, ValidationContext ctx)
    {
        if (ctx.ObjectInstance is not AddWorktree creator)
            return new ValidationResult(ValidationMessages.ContextInvalid);

        if (string.IsNullOrEmpty(path))
            return new ValidationResult(ValidationMessages.WorktreePathRequired);

        // 相対パスの場合はリポジトリのルートと結合してフルパスにする
        var fullPath = System.IO.Path.IsPathRooted(path) ? path : System.IO.Path.Combine(creator._repo.FullPath, path);
        var info = new DirectoryInfo(fullPath);
        if (info.Exists)
        {
            // ディレクトリが空でないか確認する
            var files = info.GetFiles();
            if (files.Length > 0)
                return new ValidationResult(ValidationMessages.PathNotEmpty);

            var folders = info.GetDirectories();
            if (folders.Length > 0)
                return new ValidationResult(ValidationMessages.PathNotEmpty);
        }

        return ValidationResult.Success;
    }

    /// <summary>
    /// 新規ブランチ名を検証する。空なら Git にパス由来の名前を選択させる。
    /// </summary>
    public static ValidationResult ValidateBranchName(string name, ValidationContext ctx)
    {
        if (ctx.ObjectInstance is AddWorktree { CreateNewBranch: true } &&
            !string.IsNullOrEmpty(name) && !Models.RefName.IsValidBranchName(name))
            return new ValidationResult(ValidationMessages.BranchNameInvalid);

        return ValidationResult.Success;
    }

    protected override void TrimInputs()
    {
        Path = TrimPath(Path);
        SelectedBranch = SelectedBranch?.Trim();
    }

    /// <summary>
    /// 確定処理。git worktree addコマンドでワークツリーを追加する。
    /// </summary>
    /// <returns>成功した場合はtrue</returns>
    public override async Task<bool> Sure()
    {
        using var lockWatcher = _repo.LockWatcher();
        ProgressDescription = App.Text("Progress.AddingWorktree");

        // ブランチ名とトラッキングブランチを取得する
        var branchName = _selectedBranch;
        var tracking = (_setTrackingBranch && _selectedTrackingBranch != null) ? _selectedTrackingBranch.FriendlyName : string.Empty;
        var log = _repo.CreateLog("Add Worktree");

        Use(log);

        // git worktree addコマンドを実行する
        using var cancellation = BeginCancellableOperation();
        var command = new Commands.Worktree(_repo.FullPath) { CancellationToken = cancellation.Token };
        var succ = await command.Use(log).AddAsync(_path, branchName, _createNewBranch, tracking);

        log.Complete();
        return succ;
    }

    /// <summary>
    /// トラッキングブランチを自動的に選択する。
    /// 選択ブランチ名またはパス名に一致するリモートブランチを検索する。
    /// </summary>
    private void AutoSelectTrackingBranch()
    {
        if (!_setTrackingBranch || RemoteBranches.Count == 0)
            return;

        // ブランチ名またはパスのファイル名部分で一致するリモートブランチを探す
        var name = string.IsNullOrEmpty(_selectedBranch) ? System.IO.Path.GetFileName(_path.TrimEnd('/', '\\')) : _selectedBranch;
        var remoteBranch = RemoteBranches.Find(b => b.Name.Equals(name, StringComparison.Ordinal));
        remoteBranch ??= RemoteBranches.Find(b => b.Name.EndsWith("/" + name, StringComparison.Ordinal));
        if (remoteBranch == null)
            remoteBranch = RemoteBranches[0];

        SelectedTrackingBranch = remoteBranch;
    }

    /// <summary>対象リポジトリへの参照</summary>
    private Repository _repo = null;
    /// <summary>ワークツリーのパス</summary>
    private string _path = string.Empty;
    /// <summary>新規ブランチを作成するかどうか</summary>
    private bool _createNewBranch = true;
    /// <summary>選択されたブランチ名</summary>
    private Models.Branch _selectedLocalBranch;
    private string _selectedBranch = string.Empty;
    /// <summary>トラッキングブランチを設定するかどうか</summary>
    private bool _setTrackingBranch = false;
    /// <summary>選択されたトラッキングブランチ</summary>
    private Models.Branch _selectedTrackingBranch = null;
}
