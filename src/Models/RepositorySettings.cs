using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

using Avalonia.Collections;

namespace Komorebi.Models;

/// <summary>
/// リポジトリ固有の設定を保持するクラス。
/// gitの共通ディレクトリ内の「komorebi.settings」ファイルにシリアライズされる。
/// </summary>
public class RepositorySettings
{
    /// <summary>デフォルトのリモート名</summary>
    public string DefaultRemote
    {
        get;
        set;
    } = string.Empty;

    /// <summary>優先するマージモード</summary>
    public int PreferredMergeMode
    {
        get;
        set;
    } = 0;

    /// <summary>Conventional Commitsのタイプ上書き設定</summary>
    public string ConventionalTypesOverride
    {
        get;
        set;
    } = string.Empty;

    /// <summary>サブモジュール自動更新時に --recursive を付与するかどうか</summary>
    public bool EnableRecursiveWhenAutoUpdatingSubmodules
    {
        get;
        set;
    } = true;

    /// <summary>サブモジュール自動更新前に確認するかどうか</summary>
    public bool AskBeforeAutoUpdatingSubmodules
    {
        get;
        set;
    } = false;

    /// <summary>優先するOpenAIサービス名</summary>
    public string PreferredOpenAIService
    {
        get;
        set;
    } = "---";

    /// <summary>コミットメッセージテンプレートのリスト</summary>
    public AvaloniaList<CommitTemplate> CommitTemplates
    {
        get;
        set;
    } = [];

    /// <summary>最近使用したコミットメッセージの履歴（最大10件）</summary>
    public AvaloniaList<string> CommitMessages
    {
        get;
        set;
    } = [];

    /// <summary>カスタムアクションのリスト</summary>
    public AvaloniaList<CustomAction> CustomActions
    {
        get;
        set;
    } = [];

    /// <summary>
    /// 指定されたgit共通ディレクトリからリポジトリ設定を取得する（キャッシュ付き）。
    /// worktree とメインリポジトリは同じ komorebi.settings を共有するため、取得のたびに参照を数え、
    /// 対応する <see cref="Evict"/> が全て呼ばれるまで同じインスタンスを返し続ける。
    /// </summary>
    /// <param name="gitCommonDir">gitの共通ディレクトリパス</param>
    /// <returns>リポジトリ設定インスタンス</returns>
    public static RepositorySettings Get(string gitCommonDir)
    {
        var fileInfo = new FileInfo(Path.Combine(gitCommonDir, "komorebi.settings"));
        var fullpath = fileInfo.FullName;

        lock (s_cacheLock)
        {
            if (s_cache.TryGetValue(fullpath, out var cached))
            {
                cached._refCount++;
                return cached;
            }

            var created = Load(fullpath);
            created._refCount = 1;
            s_cache.Add(fullpath, created);
            return created;
        }
    }

    /// <summary>設定ファイルを読み込み、読込時点の内容でハッシュを確定させたインスタンスを作る（キャッシュには入れない）</summary>
    private static RepositorySettings Load(string fullpath)
    {
        RepositorySettings? setting;
        if (!File.Exists(fullpath))
        {
            setting = new();
        }
        else
        {
            try
            {
                using var stream = File.OpenRead(fullpath);
                setting = JsonSerializer.Deserialize(stream, JsonCodeGen.Default.RepositorySettings);
            }
            catch (Exception ex)
            {
                // 壊れた設定は既定値で続行する（保存形式・フォールバックは従来どおり）。原因調査のため警告を残す。
                Logger.Log($"リポジトリ設定の読み込みに失敗したため既定値を使用: {fullpath} - {ex.Message}", LogLevel.Warning);
                setting = new();
            }
        }

        // JsonSerializer.Deserialize は JSON が "null" や空の場合に例外を投げず null を返す。
        // その場合は新規インスタンスにフォールバックする。
        setting ??= new();

        // Serialize setting again to make sure there are no unnecessary whitespaces.
        // 読込時点の内容でハッシュを確定させる。以前は Task.Run で後から計算していたため、
        // 読込直後に呼び出し側が設定を変更するとその変更がハッシュに含まれ、SaveAsync が保存を飛ばしていた。
        var formatted = JsonSerializer.Serialize(setting, JsonCodeGen.Default.RepositorySettings);
        setting._orgHash = HashContent(formatted);

        setting._file = fullpath;
        return setting;
    }

    /// <summary>
    /// <see cref="Get"/> で得た参照を1つ手放す。同じ設定ファイルを共有する参照（worktree とメインリポジトリの
    /// 別タブなど）が残っていればキャッシュは維持し、最後の参照が手放されたときだけキャッシュから除去する。
    /// 無条件に除去すると、開いたままの他タブとは別インスタンスが並び、片方の古い内容で他方の変更を上書きしてしまう。
    /// Repository.Close() から呼ばれ、プロセス寿命で成長し続けるキャッシュを抑制する。
    /// Get() と同じロジックで fullpath を算出するため、キー不一致のリスクはない。
    /// </summary>
    /// <param name="gitCommonDir">gitの共通ディレクトリパス（Get() に渡したものと同じ）</param>
    public static void Evict(string gitCommonDir)
    {
        if (string.IsNullOrEmpty(gitCommonDir))
            return;
        var fullpath = new FileInfo(Path.Combine(gitCommonDir, "komorebi.settings")).FullName;

        lock (s_cacheLock)
        {
            if (s_cache.TryGetValue(fullpath, out var cached) && --cached._refCount <= 0)
                s_cache.Remove(fullpath);
        }
    }

    /// <summary>
    /// 設定をファイルに非同期で保存する。内容が変更されていない場合は保存をスキップする。
    /// 保存に失敗した場合は例外を呼び出し元へ伝える（<c>_orgHash</c> は更新しないため、再度の保存で再試行できる）。
    /// </summary>
    public async Task SaveAsync()
    {
        var content = JsonSerializer.Serialize(this, JsonCodeGen.Default.RepositorySettings);
        var hash = HashContent(content);
        if (!hash.Equals(_orgHash, StringComparison.Ordinal))
        {
            // upstream 50367b7e: tmp に書いてから rename で置換し、書き込み途中の例外・プロセスのクラッシュで
            // 設定ファイルが途中までの内容に置き換わって全設定がロストするのを防ぐ。
            // fsync はしないため電源断・OS クラッシュ時の永続性までは保証しない（AtomicTextFile 参照）。
            // tmp 名は Guid 付き（並行保存時の衝突回避）で、失敗時は AtomicTextFile が tmp を削除する
            // （upstream は失敗時に tmp が残る。Komorebi 独自の後始末）。
            // 書き込み失敗（読み取り専用・ディスク満杯・ロック等）は握りつぶさず呼び出し元へ伝える。
            // 唯一の呼び出し元 RepositoryConfigure.SaveAsync が Alert と HasSaveError で利用者へ知らせ、ダイアログを閉じない。
            await AtomicTextFile.WriteAllTextAsync(_file, content);
            _orgHash = hash;
        }
    }

    /// <summary>
    /// コミットメッセージ履歴に追加する。既存の場合は先頭に移動し、最大10件を保持する。
    /// </summary>
    /// <param name="message">追加するコミットメッセージ</param>
    public void PushCommitMessage(string message)
    {
        message = message.Trim().ReplaceLineEndings("\n");
        var existIdx = CommitMessages.IndexOf(message);
        if (existIdx == 0)
            return;

        if (existIdx > 0)
        {
            CommitMessages.Move(existIdx, 0);
            return;
        }

        if (CommitMessages.Count > 9)
            CommitMessages.RemoveRange(9, CommitMessages.Count - 9);

        CommitMessages.Insert(0, message);
    }

    /// <summary>新しいカスタムアクションを作成してリストに追加する</summary>
    public CustomAction AddNewCustomAction()
    {
        var act = new CustomAction() { Name = "Unnamed Action" };
        CustomActions.Add(act);
        return act;
    }

    /// <summary>指定されたカスタムアクションをリストから削除する</summary>
    public void RemoveCustomAction(CustomAction act)
    {
        if (act is not null)
            CustomActions.Remove(act);
    }

    /// <summary>カスタムアクションをリスト内で1つ上に移動する</summary>
    public void MoveCustomActionUp(CustomAction act)
    {
        var idx = CustomActions.IndexOf(act);
        if (idx > 0)
            CustomActions.Move(idx - 1, idx);
    }

    /// <summary>カスタムアクションをリスト内で1つ下に移動する</summary>
    public void MoveCustomActionDown(CustomAction act)
    {
        var idx = CustomActions.IndexOf(act);
        if (idx < CustomActions.Count - 1)
            CustomActions.Move(idx + 1, idx);
    }

    /// <summary>文字列のMD5ハッシュを計算して16進文字列で返す</summary>
    private static string HashContent(string source)
    {
        // Encoding.Default はOS・カルチャ依存（日本語Windowsでは CP932 = Shift-JIS）で、
        // UTF-8 の JSON 文字列を正しく byte 化できず、非ASCII文字を含む設定で毎回ハッシュ不一致となり
        // komorebi.settings が無駄に上書き保存される不具合を防ぐため、UTF-8 を明示する。
        var hash = MD5.HashData(Encoding.UTF8.GetBytes(source));
        // Convert.ToHexStringLower で中間文字列の割り当てなしに小文字16進化する
        return Convert.ToHexStringLower(hash);
    }

    /// <summary>設定ファイルのキャッシュ（フルパス→設定インスタンス）。アクセスは s_cacheLock で直列化する</summary>
    private static readonly Dictionary<string, RepositorySettings> s_cache = [];
    /// <summary>s_cache と各インスタンスの _refCount を保護するロック</summary>
    private static readonly object s_cacheLock = new();
    /// <summary>この設定インスタンスを共有している参照数（Get で加算、Evict で減算。s_cacheLock 内でのみ変更する）</summary>
    private int _refCount;
    /// <summary>設定ファイルのフルパス</summary>
    private string _file = string.Empty;
    /// <summary>最後に保存した内容のMD5ハッシュ（変更検出用）</summary>
    private string _orgHash = string.Empty;
}
