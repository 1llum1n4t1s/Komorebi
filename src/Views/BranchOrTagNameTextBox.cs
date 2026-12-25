// nullable 移行未実施。1 ファイルずつ null 注釈を入れてこの 2 行を削除していく。
#nullable disable warnings
using System;
using System.Text;

using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;

namespace Komorebi.Views;

/// <summary>
/// ブランチ名またはタグ名入力用のバリデーション付きテキストボックス。
/// </summary>
public class BranchOrTagNameTextBox : TextBox
{
    protected override Type StyleKeyOverride => typeof(TextBox);

    /// <summary>
    /// コントロールが読み込まれた際の処理。
    /// </summary>
    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        PastingFromClipboard += OnPastingFromClipboard;
    }

    /// <summary>
    /// コントロールがアンロードされた際の処理。
    /// </summary>
    protected override void OnUnloaded(RoutedEventArgs e)
    {
        PastingFromClipboard -= OnPastingFromClipboard;
        base.OnUnloaded(e);
    }

    /// <summary>
    /// TextInputイベントのハンドラ。
    /// </summary>
    protected override void OnTextInput(TextInputEventArgs e)
    {
        if (string.IsNullOrEmpty(e.Text))
            return;

        var builder = new StringBuilder(e.Text.Length);
        var chars = e.Text.ToCharArray();
        foreach (var ch in chars)
        {
            if (char.IsWhiteSpace(ch))
                builder.Append('-');
            else
                builder.Append(ch);
        }

        e.Text = builder.ToString();
        base.OnTextInput(e);
    }

    /// <summary>
    /// PastingFromClipboardイベントのハンドラ。
    /// </summary>
    private async void OnPastingFromClipboard(object sender, RoutedEventArgs e)
    {
        e.Handled = true;

        try
        {
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard is not null)
            {
                // 前後の空白は貼り付けの混入なので、'-' に置き換える前に落とす。
                var text = (await clipboard.TryGetTextAsync())?.Trim();
                if (!string.IsNullOrEmpty(text))
                    OnTextInput(new TextInputEventArgs() { Text = text });
            }
        }
        catch
        {
            // Ignore exceptions
        }
    }
}
