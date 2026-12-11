// nullable 移行未実施。1 ファイルずつ null 注釈を入れてこの 2 行を削除していく。
#nullable disable warnings
using System;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;

using AvaloniaEdit;
using AvaloniaEdit.Rendering;

namespace Komorebi.Views;

/// <summary>
/// テキストエディターの「指定行へ移動」入力バー（上流 8e20b646）。
/// 入力中は有効な行番号ごとに <see cref="Preview"/> を通知し、Enter / Esc で閉じる。
/// </summary>
public partial class GotoLineBar : UserControl
{
    /// <summary>
    /// コンストラクタ。コンポーネントを初期化する。
    /// </summary>
    public GotoLineBar()
    {
        InitializeComponent();
    }

    /// <summary>入力中に有効な行番号が得られるたびに発生する（ライブプレビュー用）。</summary>
    public event EventHandler<int> Preview;

    /// <summary>Enter / Esc で閉じられたときに発生する。</summary>
    public event EventHandler Closed;

    /// <summary>
    /// バーを開いて入力欄にフォーカスする。
    /// </summary>
    /// <param name="maxLine">移動できる最大の行番号。</param>
    public void Open(int maxLine)
    {
        _maxLine = maxLine;
        TxtLine.PlaceholderText = App.Text("GotoLine.Range", 1, maxLine);
        TxtLine.Text = string.Empty;
        IsVisible = true;
        Dispatcher.UIThread.Post(() => TxtLine.Focus(), DispatcherPriority.Input);
    }

    /// <summary>
    /// バーを閉じる。
    /// </summary>
    public void Close()
    {
        IsVisible = false;
    }

    private void OnInputTextChanged(object sender, TextChangedEventArgs e)
    {
        if (int.TryParse(TxtLine.Text, out var line) && line >= 1)
            Preview?.Invoke(this, Math.Min(line, _maxLine));
    }

    private void OnInputKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter || e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
            Closed?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OnInputLostFocus(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private int _maxLine = 0;
}

/// <summary>
/// 移動先の行を一瞬ハイライトする背景レンダラー。
/// </summary>
public class LineFlashRenderer : IBackgroundRenderer
{
    /// <inheritdoc/>
    public KnownLayer Layer => KnownLayer.Background;

    /// <summary>
    /// コンストラクタ。
    /// </summary>
    /// <param name="owner">対象のエディター（テーマ色の取得に使う）。</param>
    /// <param name="getFlashLine">ハイライトする行番号（1 始まり、無効時は 0 以下）を返す関数。</param>
    public LineFlashRenderer(TextEditor owner, Func<int> getFlashLine)
    {
        _owner = owner;
        _getFlashLine = getFlashLine;
    }

    /// <inheritdoc/>
    public void Draw(TextView textView, DrawingContext drawingContext)
    {
        var flash = _getFlashLine();
        if (flash <= 0 || !textView.VisualLinesValid)
            return;

        var width = textView.Bounds.Width;
        if (double.IsNaN(width) || double.IsInfinity(width) || width <= 0)
            return;

        var color = _owner.FindResource("SystemAccentColor") is Color accent ? accent : Colors.DodgerBlue;
        var brush = new SolidColorBrush(color, 0.35);

        foreach (var line in textView.VisualLines)
        {
            if (line.IsDisposed || line.FirstDocumentLine is null || line.FirstDocumentLine.IsDeleted)
                continue;

            if (line.FirstDocumentLine.LineNumber != flash)
                continue;

            var startY = line.GetTextLineVisualYPosition(line.TextLines[0], VisualYPosition.LineTop) - textView.VerticalOffset;
            var endY = line.GetTextLineVisualYPosition(line.TextLines[^1], VisualYPosition.LineBottom) - textView.VerticalOffset;
            drawingContext.FillRectangle(brush, new Rect(0, startY, width, endY - startY));
        }
    }

    private readonly TextEditor _owner;
    private readonly Func<int> _getFlashLine;
}
