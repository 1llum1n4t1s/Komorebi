using System;
using System.Collections.Generic;

namespace Komorebi.Models;

/// <summary>
/// 選択ダイアログで指定された実在パスを覚え、前後の空白を含む名前を trim で別物にしないようにする。
/// </summary>
public sealed class PickedPaths
{
    private readonly HashSet<string> _values = new(StringComparer.Ordinal);

    public string? Keep(string? path)
    {
        if (path is not null)
            _values.Add(path);
        return path;
    }

    public string? Trim(string? value) => value is null || _values.Contains(value) ? value : value.Trim();
}
