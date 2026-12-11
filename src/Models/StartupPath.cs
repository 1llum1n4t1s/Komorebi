using System.IO;

namespace Komorebi.Models;

/// <summary>起動引数・IPC で渡されるリポジトリパスの正規化。</summary>
public static class StartupPath
{
    /// <summary>
    /// 起動引数のパスを正規化する。前後の空白・引用符を除き、区切りをスラッシュにそろえ、
    /// 末尾のスラッシュを除去（ルートは維持）したうえで、相対パスは絶対パスへ解決する。
    /// 通常起動と、既存インスタンスへ転送する二重起動で同じ規則を使う
    /// （相対パスのまま渡った bare リポジトリが相対 Id のノードとして保存されるのを防ぐ）。
    /// </summary>
    /// <param name="arg">起動引数のパス。null・空は空文字列を返す。</param>
    public static string Normalize(string arg)
    {
        if (string.IsNullOrWhiteSpace(arg))
            return string.Empty;

        var path = arg.Trim().Trim('\"').Trim().Replace('\\', '/');
        if (path.Length == 0)
            return string.Empty;

        // "/" や "C:/" のルートは末尾のスラッシュが意味を持つため除去しない
        var trimmed = path.TrimEnd('/');
        if (trimmed.Length > 0 && !trimmed.EndsWith(':'))
            path = trimmed;

        // 相対パスの絶対パス化結果（Windows ではバックスラッシュ）もスラッシュ区切りにそろえる
        if (!Path.IsPathFullyQualified(path))
            path = Path.GetFullPath(path).Replace('\\', '/');

        return path;
    }
}
