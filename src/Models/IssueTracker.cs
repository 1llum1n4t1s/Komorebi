// nullable 移行未実施。1 ファイルずつ null 注釈を入れてこの 2 行を削除していく。
#nullable disable warnings
using System;
using System.Text;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Komorebi.Models;

/// <summary>
/// 課題トラッカーの設定を表すクラス。
/// コミットメッセージ中の課題番号パターンをリンクに変換する。
/// </summary>
public class IssueTracker : ObservableObject
{
    /// <summary>
    /// この課題トラッカー設定が共有設定かどうか。
    /// </summary>
    public bool IsShared
    {
        get => _isShared;
        set => SetProperty(ref _isShared, value);
    }

    /// <summary>
    /// 課題トラッカーの名前。
    /// </summary>
    public string Name
    {
        get => _name;
        set => SetProperty(ref _name, value);
    }

    /// <summary>
    /// 課題番号を検出する正規表現パターン文字列。
    /// 設定時に正規表現のコンパイルを試みる。
    /// </summary>
    public string RegexString
    {
        get => _regexString;
        set
        {
            if (SetProperty(ref _regexString, value))
            {
                if (string.IsNullOrWhiteSpace(_regexString))
                {
                    _regex = null;
                }
                else
                {
                    try
                    {
                        // 正規表現をコンパイル（複数行モード、ReDoS対策にタイムアウト設定）
                        _regex = new Regex(_regexString, RegexOptions.Multiline, TimeSpan.FromSeconds(1));
                    }
                    catch
                    {
                        // 無効な正規表現の場合はnullに設定
                        _regex = null;
                    }
                }
            }

            // 正規表現の有効性の変更を通知
            OnPropertyChanged(nameof(IsRegexValid));
        }
    }

    /// <summary>
    /// 正規表現が有効かどうかを判定する。
    /// </summary>
    public bool IsRegexValid
    {
        get => _regex is not null;
    }

    /// <summary>
    /// 課題URLのテンプレート。$1, $2等のプレースホルダーが正規表現のグループに置換される。
    /// </summary>
    public string URLTemplate
    {
        get => _urlTemplate;
        set => SetProperty(ref _urlTemplate, value);
    }

    /// <summary>
    /// メッセージ中の課題番号パターンを検索し、リンク要素として追加する。
    /// </summary>
    /// <param name="outs">検出されたインライン要素を追加するコレクタ。</param>
    /// <param name="message">検索対象のメッセージ文字列。</param>
    public void Matches(InlineElementCollector outs, string message)
    {
        // 正規表現またはURLテンプレートが未設定の場合はスキップ
        if (_regex is null || string.IsNullOrEmpty(_urlTemplate))
            return;

        try
        {
            // メッセージ中のすべてのマッチを検索
            var matches = _regex.Matches(message);
            foreach (Match match in matches)
            {
                var start = match.Index;
                var len = match.Length;

                // 既存の要素と重複する場合はスキップ
                if (outs.Intersect(start, len) is not null)
                    continue;

                // URLテンプレートのプレースホルダーをマッチグループで置換
                var link = ExpandTemplate(_urlTemplate, match.Groups);

                // リンク要素として追加
                outs.Add(new InlineElement(InlineElementType.Link, start, len, link));
            }
        }
        catch (RegexMatchTimeoutException)
        {
            // ReDoS対策：タイムアウト時は静かに中断
        }
    }

    /// <summary>
    /// テンプレート中の $N（N は 1 以上のグループ番号）を、1 パスでグループ値に展開する。
    /// 上流（SourceGit）は $1, $2... を順に Replace していたため、グループ値に "$2" などが含まれると
    /// 後続の置換で再展開された。Komorebi では展開済みの値を再走査しない（上流との差分）。
    /// 従来どおり、$10 は番号の短い方から試す（グループ 1 が成功していれば $1 + "0"）。
    /// 成功していないグループ・存在しない番号・$ の後が数字でない箇所は、そのまま残す。
    /// </summary>
    private static string ExpandTemplate(string template, GroupCollection groups)
    {
        if (template.IndexOf('$') < 0)
            return template;

        var sb = new StringBuilder(template.Length);
        var i = 0;
        while (i < template.Length)
        {
            var ch = template[i];
            if (ch != '$' || i + 1 >= template.Length || template[i + 1] < '1' || template[i + 1] > '9')
            {
                sb.Append(ch);
                i++;
                continue;
            }

            // 先頭が 1-9 の数字列を短い方から伸ばし、最初に成功したグループへ置換する
            var number = 0;
            var end = i + 1;
            var replaced = false;
            while (end < template.Length && template[end] >= '0' && template[end] <= '9')
            {
                number = number * 10 + (template[end] - '0');
                end++;

                // 以降は番号が大きくなるだけなので打ち切る
                if (number >= groups.Count)
                    break;

                var group = groups[number];
                if (group.Success)
                {
                    sb.Append(group.Value);
                    i = end;
                    replaced = true;
                    break;
                }
            }

            if (!replaced)
            {
                sb.Append(ch);
                i++;
            }
        }

        return sb.ToString();
    }

    private bool _isShared;
    private string _name;
    private string _regexString;
    private string _urlTemplate;
    private Regex _regex = null;
}
