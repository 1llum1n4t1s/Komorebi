// nullable 移行未実施。1 ファイルずつ null 注釈を入れてこの 2 行を削除していく。
#nullable disable warnings
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;

namespace Komorebi.ViewModels;

/// <summary>
/// Git Flowブランチの開始（start）操作を行うダイアログのViewModel。
/// 新しいfeature/release/hotfixブランチを作成する。
/// </summary>
public class GitFlowStart : Popup
{
    /// <summary>
    /// Git Flowブランチの種類（feature/release/hotfix）。
    /// </summary>
    public Models.GitFlowBranchType Type
    {
        get;
        private set;
    }

    /// <summary>
    /// ブランチ名のプレフィックス（例: "feature/"）。
    /// </summary>
    public List<Models.Branch> LocalBranches { get; } = [];

    public Models.Branch StartPoint
    {
        get => _startPoint;
        set => SetProperty(ref _startPoint, value);
    }

    public string Prefix
    {
        get;
        private set;
    }

    /// <summary>
    /// 新規ブランチの名前（プレフィックスを除いた部分）。バリデーション付き。
    /// </summary>
    [Required(ErrorMessageResourceType = typeof(ValidationMessages), ErrorMessageResourceName = nameof(ValidationMessages.NameRequired))]
    [CustomValidation(typeof(GitFlowStart), nameof(ValidateBranchName))]
    public string Name
    {
        get => _name;
        set => SetProperty(ref _name, value, true);
    }

    /// <summary>
    /// コンストラクタ。リポジトリとブランチ種別を指定して初期化する。
    /// </summary>
    public GitFlowStart(Repository repo, Models.GitFlowBranchType type)
    {
        _repo = repo;

        Type = type;
        Prefix = _repo.GitFlow.GetPrefix(type);
        foreach (var branch in repo.Branches)
        {
            if (branch.IsLocal && !branch.IsDetachedHead)
                LocalBranches.Add(branch);
        }
        var defaultName = type == Models.GitFlowBranchType.Hotfix ? repo.GitFlow.Master : repo.GitFlow.Develop;
        StartPoint = LocalBranches.Find(branch => branch.Name.Equals(defaultName, StringComparison.Ordinal));
    }

    /// <summary>
    /// ブランチ名の重複チェックを行うバリデーションメソッド。
    /// 同名のブランチが既に存在する場合はエラーを返す。
    /// </summary>
    public static ValidationResult ValidateBranchName(string name, ValidationContext ctx)
    {
        if (ctx.ObjectInstance is GitFlowStart starter)
        {
            if (!Models.RefName.IsValidBranchName($"{starter.Prefix}{name}"))
                return new ValidationResult(ValidationMessages.BranchNameInvalid);

            // プレフィックス付きのフルネームで既存ブランチと比較
            var check = $"{starter.Prefix}{name}";
            foreach (var b in starter._repo.Branches)
            {
                if (b.FriendlyName == check)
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
    /// 確認ボタン押下時の処理。Git Flowのstartコマンドを実行する。
    /// </summary>
    public override async Task<bool> Sure()
    {
        using var lockWatcher = _repo.LockWatcher();
        ProgressDescription = App.Text("Progress.GitFlowStart", $"{Prefix}{_name}");

        var log = _repo.CreateLog("GitFlow - Start");
        Use(log);

        var succ = await Commands.GitFlow.StartAsync(_repo.FullPath, Type, _name, log, _startPoint);
        log.Complete();
        return succ;
    }

    private readonly Repository _repo;
    private Models.Branch _startPoint;
    private string _name = null;
}
