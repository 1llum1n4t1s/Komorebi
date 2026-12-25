using System.Linq;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Komorebi.Views;

/// <summary>
/// 利用者が編集した入力欄の前後空白を、確定時（フォーカス移動・Enter・ウィンドウを閉じる操作）に取り除く。
/// </summary>
/// <remarks>
/// 既定では単一行の欄が対象。パスワード・複数行・コミットメッセージなどは除外する。
/// <c>IsEnabled</c> で欄ごとに無効化（False）または強制（True）できる。
/// 編集していない既存値は、前後に空白を持つ実在の名前を別物にしないため触らない。
/// </remarks>
public static class TextBoxTrim
{
    public static readonly AttachedProperty<bool?> IsEnabledProperty =
        AvaloniaProperty.RegisterAttached<TextBox, bool?>("IsEnabled", typeof(TextBoxTrim));

    private static readonly AttachedProperty<string?> s_originalTextProperty =
        AvaloniaProperty.RegisterAttached<TextBox, string?>("OriginalText", typeof(TextBoxTrim));

    private static bool s_registered;

    public static bool? GetIsEnabled(TextBox box) => box.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(TextBox box, bool? value) => box.SetValue(IsEnabledProperty, value);

    public static void Register()
    {
        if (s_registered)
            return;
        s_registered = true;

        InputElement.GotFocusEvent.AddClassHandler<TextBox>((box, e) =>
        {
            if (ReferenceEquals(e.Source, box))
                BeginEdit(box);
        }, handledEventsToo: true);

        InputElement.LostFocusEvent.AddClassHandler<TextBox>((box, e) =>
        {
            if (ReferenceEquals(e.Source, box))
                EndEdit(box);
        }, handledEventsToo: true);

        InputElement.KeyDownEvent.AddClassHandler<TextBox>((box, e) =>
        {
            // 改行を入力する欄では確定にしない（末尾の改行が消えるため）。
            if (e.Key == Key.Enter && !box.AcceptsReturn)
                Commit(box);
        }, RoutingStrategies.Tunnel, handledEventsToo: true);

        TextBox.PastingFromClipboardEvent.AddClassHandler<TextBox>(BeginMenuEdit, handledEventsToo: true);
        TextBox.CuttingToClipboardEvent.AddClassHandler<TextBox>(BeginMenuEdit, handledEventsToo: true);
    }

    // 未フォーカスの欄をコンテキストメニューから編集しても GotFocus が来ないので、変更前の値を先に覚える。
    private static void BeginMenuEdit(TextBox box, RoutedEventArgs e)
    {
        BeginEdit(box);
        if (!box.IsFocused)
            box.Focus();
    }

    /// <summary>
    /// 編集中の欄をすべて確定する。フォーカスが外れないまま実行・終了する経路で使う。
    /// ウィンドウ切替の後に別の場所へ移った欄も含む。
    /// </summary>
    public static void CommitPending(TopLevel topLevel)
    {
        foreach (var box in topLevel.GetVisualDescendants().OfType<TextBox>().ToList())
            Commit(box);
    }

    private static void EndEdit(TextBox box)
    {
        // コンテキストメニュー（貼り付けなど）を開いただけなら、まだ入力の途中。
        // メニューの実体はスタイルで全欄が共有するので、開いた対象がこの欄かも見る。
        var topLevel = TopLevel.GetTopLevel(box);
        if (box.ContextFlyout is PopupFlyoutBase { IsOpen: true } flyout)
        {
            // 別の欄で開いたメニューは、ここで Text を書き換えると閉じてしまうので、閉じてから整える。
            if (flyout.Target != box)
                FinishAfterClosed(flyout, box, topLevel);
            return;
        }

        if (topLevel?.FocusManager?.GetFocusedElement() is Visual next &&
            next != box && TopLevel.GetTopLevel(next) == topLevel)
        {
            Finish(box);
            return;
        }

        // ウィンドウを切り替えただけでも LostFocus が来る。IsActive が確定してから判断する。
        Dispatcher.UIThread.Post(() =>
        {
            if (!box.IsFocused && topLevel is not WindowBase { IsActive: false })
                Finish(box);
        });
    }

    private static void FinishAfterClosed(PopupFlyoutBase flyout, TextBox box, TopLevel? topLevel)
    {
        void OnClosed(object? sender, System.EventArgs e)
        {
            flyout.Closed -= OnClosed;
            if (!box.IsFocused && topLevel is not WindowBase { IsActive: false })
                Finish(box);
        }

        flyout.Closed += OnClosed;
    }

    private static void Finish(TextBox box)
    {
        Commit(box);
        box.ClearValue(s_originalTextProperty);
    }

    internal static void BeginEdit(TextBox box)
    {
        if (box.GetValue(s_originalTextProperty) is null)
            box.SetValue(s_originalTextProperty, box.Text ?? string.Empty);
    }

    internal static void Commit(TextBox box)
    {
        var original = box.GetValue(s_originalTextProperty);
        var text = box.Text ?? string.Empty;
        if (original is null || text == original || !IsTarget(box))
            return;

        var trimmed = text.Trim();
        if (trimmed != text)
            box.SetCurrentValue(TextBox.TextProperty, trimmed);
    }

    private static bool IsTarget(TextBox box)
    {
        if (box.IsReadOnly)
            return false;

        return GetIsEnabled(box) ?? (!box.AcceptsReturn &&
            box.PasswordChar == default &&
            box is not (CommitMessageTextBox or RepositoryCommandPaletteTextBox or BinaryFileAddressTextBox));
    }
}
