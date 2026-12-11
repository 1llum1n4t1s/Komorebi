// nullable 移行未実施。1 ファイルずつ null 注釈を入れてこの 2 行を削除していく。
#nullable disable warnings
using System;
using System.Collections.Generic;
using System.Globalization;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;

using AvaloniaEdit;
using AvaloniaEdit.Document;
using AvaloniaEdit.Editing;
using AvaloniaEdit.Rendering;
using AvaloniaEdit.TextMate;
using AvaloniaEdit.Utils;

namespace Komorebi.Views;

/// <summary>
/// BlameTextEditorクラス。
/// </summary>
public class BlameTextEditor : TextEditor
{
    /// <summary>
    /// CommitInfoMarginクラス。
    /// </summary>
    public class CommitInfoMargin : AbstractMargin
    {
        public CommitInfoMargin(BlameTextEditor editor)
        {
            _editor = editor;
            ClipToBounds = true;
        }

        public override void Render(DrawingContext context)
        {
            _shaHitBoxes.Clear();
            if (_editor.BlameData == null)
                return;

            var view = TextView;
            if (view is { VisualLinesValid: true })
            {
                var typeface = view.CreateTypeface();
                var width = Bounds.Width;
                var lineHeight = view.DefaultLineHeight;

                foreach (var line in view.VisualLines)
                {
                    if (line.IsDisposed || line.FirstDocumentLine == null || line.FirstDocumentLine.IsDeleted)
                        continue;

                    var lineNumber = line.FirstDocumentLine.LineNumber;
                    if (lineNumber > _editor.BlameData.LineInfos.Count)
                        break;

                    var info = _editor.BlameData.LineInfos[lineNumber - 1];
                    var x = 8.0;
                    var lineTop = line.GetTextLineVisualYPosition(line.TextLines[0], VisualYPosition.LineTop) - view.VerticalOffset;
                    var y = line.GetTextLineVisualYPosition(line.TextLines[0], VisualYPosition.LineMiddle) - view.VerticalOffset;

                    var forceDrawFirstVisualLine = lineTop < 0;
                    if (forceDrawFirstVisualLine)
                    {
                        // When there is enough space (the 2nd visual line is not a group leader),
                        // move the line to make sure it is not cropped
                        if (lineNumber < _editor.BlameData.LineInfos.Count)
                        {
                            var nextLineInfo = _editor.BlameData.LineInfos[lineNumber];
                            if (!nextLineInfo.IsFirstInGroup)
                                y = lineHeight * 0.5;
                        }
                    }

                    if (!info.IsFirstInGroup && !forceDrawFirstVisualLine)
                        continue;

                    var shaLink = new FormattedText(
                        info.CommitSHA,
                        CultureInfo.CurrentCulture,
                        FlowDirection.LeftToRight,
                        typeface,
                        _editor.FontSize,
                        Brushes.DarkOrange);
                    var shaLinkMiddle = y - shaLink.Height * 0.5;
                    context.DrawText(shaLink, new Point(x, shaLinkMiddle));
                    x += shaLink.Width + 8;

                    var author = new FormattedText(
                        info.Author,
                        CultureInfo.CurrentCulture,
                        FlowDirection.LeftToRight,
                        typeface,
                        _editor.FontSize,
                        _editor.Foreground);
                    var authorTop = y - author.Height * 0.5;
                    context.DrawText(author, new Point(x, authorTop));

                    var timeStr = Models.DateTimeFormat.Format(info.Timestamp, true);
                    var time = new FormattedText(
                        timeStr,
                        CultureInfo.CurrentCulture,
                        FlowDirection.LeftToRight,
                        typeface,
                        _editor.FontSize,
                        _editor.Foreground);
                    var timeTop = y - time.Height * 0.5;
                    context.DrawText(time, new Point(width - time.Width - 8, timeTop));

                    if (lineNumber > 1)
                        context.DrawLine(new Pen(_editor.BorderBrush, 1), new Point(0, lineTop), new Point(Bounds.Width, lineTop));

                    var hitBox = new HitBox(new Rect(8, y - lineHeight * 0.5, shaLink.Width, lineHeight), info);
                    _shaHitBoxes.Add(hitBox);
                }
            }
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            var view = TextView;
            var maxWidth = 0.0;
            if (view is { VisualLinesValid: true } && _editor.BlameData != null)
            {
                var typeface = view.CreateTypeface();
                var calculated = new HashSet<string>();
                foreach (var info in _editor.BlameData.LineInfos)
                {
                    if (!calculated.Add(info.CommitSHA))
                        continue;

                    var x = 0.0;
                    var shaLink = new FormattedText(
                        info.CommitSHA,
                        CultureInfo.CurrentCulture,
                        FlowDirection.LeftToRight,
                        typeface,
                        _editor.FontSize,
                        Brushes.DarkOrange);
                    x += shaLink.Width + 8;

                    var author = new FormattedText(
                        info.Author,
                        CultureInfo.CurrentCulture,
                        FlowDirection.LeftToRight,
                        typeface,
                        _editor.FontSize,
                        _editor.Foreground);
                    x += author.Width + 8;

                    var timeStr = Models.DateTimeFormat.Format(info.Timestamp, true);
                    var time = new FormattedText(
                        timeStr,
                        CultureInfo.CurrentCulture,
                        FlowDirection.LeftToRight,
                        typeface,
                        _editor.FontSize,
                        _editor.Foreground);
                    x += time.Width;

                    var required = x + 16;
                    if (maxWidth < required)
                        maxWidth = required;
                }
            }

            return new Size(maxWidth, 0);
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            base.OnPointerMoved(e);

            if (DataContext is not ViewModels.Blame blame)
                return;

            var pos = e.GetPosition(this);
            foreach (var box in _shaHitBoxes)
            {
                if (box.Rect.Contains(pos))
                {
                    Cursor = Cursor.Parse("Hand");
                    var msg = blame.GetCommitMessage(box.LineInfo.CommitSHA);
                    ToolTip.SetTip(this, msg);
                    return;
                }
            }

            Cursor = Cursor.Default;
            ToolTip.SetTip(this, null);
        }

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);
            if (e.Handled || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
                return;

            if (DataContext is not ViewModels.Blame blame)
                return;

            var pos = e.GetPosition(this);
            foreach (var box in _shaHitBoxes)
            {
                if (box.Rect.Contains(pos))
                {
                    var modifier = OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;
                    blame.NavigateToCommit(box.LineInfo.File, box.LineInfo.CommitSHA, e.KeyModifiers == modifier);
                    break;
                }
            }
        }

        private record HitBox(Rect Rect, Models.BlameLineInfo LineInfo);

        private readonly BlameTextEditor _editor = null;
        private List<HitBox> _shaHitBoxes = [];
    }

    public class VerticalSeparatorMargin : AbstractMargin
    {
        /// <summary>
        /// コンストラクタ。コンポーネントを初期化する。
        /// </summary>
        public VerticalSeparatorMargin(BlameTextEditor editor)
        {
            _editor = editor;
        }

        /// <summary>
        /// コントロールの描画処理を行う。
        /// </summary>
        public override void Render(DrawingContext context)
        {
            var pen = new Pen(_editor.BorderBrush);
            context.DrawLine(pen, new Point(0.5, 0), new Point(0.5, Bounds.Height));
        }

        /// <summary>
        /// コントロールの測定処理をオーバーライドする。
        /// </summary>
        protected override Size MeasureOverride(Size availableSize)
        {
            return new Size(1, 0);
        }

        /// <summary>親のBlameTextEditorへの参照。</summary>
        private readonly BlameTextEditor _editor = null;
    }

    /// <summary>
    /// LineBackgroundRendererクラス。
    /// </summary>
    public class LineBackgroundRenderer : IBackgroundRenderer
    {
        /// <summary>背景レイヤーに描画する。</summary>
        public KnownLayer Layer => KnownLayer.Background;

        /// <summary>
        /// コンストラクタ。コンポーネントを初期化する。
        /// </summary>
        public LineBackgroundRenderer(BlameTextEditor owner)
        {
            _owner = owner;
        }

        /// <summary>
        /// Drawの処理を行う。
        /// </summary>
        public void Draw(TextView textView, DrawingContext drawingContext)
        {
            if (!textView.VisualLinesValid)
                return;

            var w = textView.Bounds.Width;
            if (double.IsNaN(w) || double.IsInfinity(w) || w <= 0)
                return;

            var highlight = _owner._highlight;
            if (string.IsNullOrEmpty(highlight))
                return;

            var color = (Color)_owner.FindResource("SystemAccentColor")!;
            var brush = new SolidColorBrush(color, 0.2);
            var lines = _owner.BlameData.LineInfos;

            foreach (var line in textView.VisualLines)
            {
                if (line.IsDisposed || line.FirstDocumentLine is null || line.FirstDocumentLine.IsDeleted)
                    continue;

                var lineNumber = line.FirstDocumentLine.LineNumber;
                if (lineNumber > lines.Count)
                    break;

                var info = lines[lineNumber - 1];
                if (!info.CommitSHA.Equals(highlight, StringComparison.Ordinal))
                    continue;

                var startY = line.GetTextLineVisualYPosition(line.TextLines[0], VisualYPosition.LineTop) - textView.VerticalOffset;
                var endY = line.GetTextLineVisualYPosition(line.TextLines[^1], VisualYPosition.LineBottom) - textView.VerticalOffset;
                drawingContext.FillRectangle(brush, new Rect(0, startY, w, endY - startY));
            }
        }

        /// <summary>親のBlameTextEditorへの参照。</summary>
        private readonly BlameTextEditor _owner;
    }

    /// <summary>表示対象のファイルパスを保持するスタイルプロパティ。</summary>
    public static readonly StyledProperty<string> FileProperty =
        AvaloniaProperty.Register<BlameTextEditor, string>(nameof(File));

    /// <summary>表示対象のファイルパス。シンタックスハイライトの文法選択に使用。</summary>
    public string File
    {
        get => GetValue(FileProperty);
        set => SetValue(FileProperty, value);
    }

    /// <summary>Blameデータを保持するスタイル���ロパティ。</summary>
    public static readonly StyledProperty<Models.BlameData> BlameDataProperty =
        AvaloniaProperty.Register<BlameTextEditor, Models.BlameData>(nameof(BlameData));

    /// <summary>各行のblame情報（コミットSHA・著者・日時など）を含むデータ。</summary>
    public Models.BlameData BlameData
    {
        get => GetValue(BlameDataProperty);
        set => SetValue(BlameDataProperty, value);
    }

    /// <summary>タブ幅を保持するスタイ��プロパティ。</summary>
    public static readonly StyledProperty<int> TabWidthProperty =
        AvaloniaProperty.Register<BlameTextEditor, int>(nameof(TabWidth), 4);

    /// <summary>タブ文字のインデント幅。</summary>
    public int TabWidth
    {
        get => GetValue(TabWidthProperty);
        set => SetValue(TabWidthProperty, value);
    }

    /// <summary>スタイルキーをTextEditorに設定。</summary>
    protected override Type StyleKeyOverride => typeof(TextEditor);

    /// <summary>
    /// BlameTextEditorの処理を行う。
    /// </summary>
    public BlameTextEditor() : base(new TextArea(), new TextDocument())
    {
        IsReadOnly = true;
        ShowLineNumbers = false;
        WordWrap = false;

        Options.IndentationSize = TabWidth;
        Options.EnableHyperlinks = false;
        Options.EnableEmailHyperlinks = false;

        _textMate = Models.TextMateHelper.CreateForEditor(this);

        TextArea.LeftMargins.Add(new CommitInfoMargin(this) { Margin = new Thickness(8, 0) });
        TextArea.LeftMargins.Add(new VerticalSeparatorMargin(this));
        TextArea.LeftMargins.Add(new LineNumberMargin() { Margin = new Thickness(8, 0) });
        TextArea.LeftMargins.Add(new VerticalSeparatorMargin(this));
        TextArea.Caret.PositionChanged += OnTextAreaCaretPositionChanged;
        TextArea.TextView.BackgroundRenderers.Add(new LineBackgroundRenderer(this));
        TextArea.TextView.BackgroundRenderers.Add(new LineFlashRenderer(this, () => _flashLine));
        TextArea.TextView.ContextRequested += OnTextViewContextRequested;
        TextArea.TextView.VisualLinesChanged += OnTextViewVisualLinesChanged;
        TextArea.TextView.Margin = new Thickness(4, 0);
    }

    /// <summary>
    /// 指定した文書行を短時間ハイライトする。
    /// </summary>
    public void FlashLine(int line)
    {
        _flashLine = line;
        _flashUntil = Environment.TickCount64 + 800;
        TextArea.TextView.InvalidateLayer(KnownLayer.Background);

        DispatcherTimer.RunOnce(() =>
        {
            if (Environment.TickCount64 >= _flashUntil)
            {
                _flashLine = -1;
                TextArea.TextView.InvalidateLayer(KnownLayer.Background);
            }
        }, TimeSpan.FromMilliseconds(800));
    }

    /// <summary>
    /// コントロールがアンロードされた際の処理。
    /// </summary>
    protected override void OnUnloaded(RoutedEventArgs e)
    {
        base.OnUnloaded(e);

        TextArea.LeftMargins.Clear();
        TextArea.Caret.PositionChanged -= OnTextAreaCaretPositionChanged;
        TextArea.TextView.ContextRequested -= OnTextViewContextRequested;
        TextArea.TextView.VisualLinesChanged -= OnTextViewVisualLinesChanged;

        if (_textMate is not null)
        {
            _textMate.Dispose();
            _textMate = null;
        }
    }

    /// <summary>
    /// プロパティが変更された際の処理。
    /// </summary>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == FileProperty)
        {
            if (File is { Length: > 0 })
                Models.TextMateHelper.SetGrammarByFileName(_textMate, File);
        }
        if (change.Property == BlameDataProperty)
        {
            if (BlameData is { IsBinary: false } blame)
                Text = blame.Content;
            else
                Text = string.Empty;
        }
        else if (change.Property == TabWidthProperty)
        {
            Options.IndentationSize = TabWidth;
        }
        else if (change.Property.Name == nameof(ActualThemeVariant) && change.NewValue is not null)
        {
            Models.TextMateHelper.SetThemeByApp(_textMate);
        }
    }

    /// <summary>
    /// TextAreaCaretPositionChangedイベントのハンドラ。
    /// </summary>
    private void OnTextAreaCaretPositionChanged(object sender, EventArgs e)
    {
        if (!TextArea.IsFocused)
            return;

        var caret = TextArea.Caret;
        if (caret is null || caret.Line > BlameData.LineInfos.Count)
            return;

        _highlight = BlameData.LineInfos[caret.Line - 1].CommitSHA;
    }

    /// <summary>
    /// TextViewContextRequestedイベントのハンドラ。
    /// </summary>
    private void OnTextViewContextRequested(object sender, ContextRequestedEventArgs e)
    {
        var selected = SelectedText;
        if (string.IsNullOrEmpty(selected))
            return;

        var copy = new MenuItem();
        copy.Header = App.Text("Copy");
        copy.Icon = App.CreateMenuIcon("Icons.Copy");
        copy.Click += async (_, ev) =>
        {
            await App.CopyTextAsync(selected);
            ev.Handled = true;
        };

        var menu = new ContextMenu();
        menu.Items.Add(copy);
        menu.Open(TextArea.TextView);

        e.Handled = true;
    }

    /// <summary>
    /// TextViewVisualLinesChangedイベントのハンドラ。
    /// </summary>
    private void OnTextViewVisualLinesChanged(object sender, EventArgs e)
    {
        foreach (var margin in TextArea.LeftMargins)
        {
            if (margin is CommitInfoMargin commitInfo)
            {
                commitInfo.InvalidateMeasure();
                break;
            }
        }
    }

    /// <summary>TextMateによるシンタックスハイライト設定。</summary>
    private TextMate.Installation _textMate = null;

    /// <summary>現在ハイライト中のコミットSHA。キャレット行のblame情報から取得。</summary>
    private string _highlight = string.Empty;

    /// <summary>ハイライト中の文書行（無効時は -1）。</summary>
    private int _flashLine = -1;

    /// <summary>ハイライトを消す時刻（TickCount64）。</summary>
    private long _flashUntil;
}

/// <summary>
/// Blame（各行の変更者表示）ビューのコードビハインド。
/// </summary>
public partial class Blame : ChromelessWindow
{
    /// <summary>Blame ウィンドウは最大化したまま使われるケースが多いため、スクリーン構成変化に追従する。</summary>
    protected override bool TrackScreenChanges => true;

    /// <summary>
    /// Ctrl+G（macOS は Cmd+G）で「指定行へ移動」バーを開閉する。
    /// </summary>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        var modifier = OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;
        if (e.Key == Key.G &&
            e.KeyModifiers == modifier &&
            Editor.BlameData is { IsBinary: false } data)
        {
            if (GotoLineBar.IsVisible)
                GotoLineBar.Close();
            else
                GotoLineBar.Open(data.LineInfos.Count);

            e.Handled = true;
        }
    }

    private void OnGotoLinePreview(object sender, int line)
    {
        Editor.TextArea.Caret.Line = line;
        Editor.ScrollToLine(line);
        Editor.FlashLine(line);
    }

    private void OnGotoLineClosed(object sender, EventArgs e)
    {
        GotoLineBar.Close();
        Editor.TextArea.Focus();
    }

    /// <summary>
    /// コンストラクタ。コンポーネントを初期化する。
    /// </summary>
    public Blame()
    {
        InitializeComponent();

        // サイズは constructor 段階で設定して構わない（Screens を参照しないため）。upstream issue #2100 対応
        // 位置の復元は OnOpened で実施する（Avalonia 11 では Screens が constructor 時点で null）。
        // 初期位置は App.ShowWindow が Show() 前に「アクティブスクリーン中央」をセットしてくれるため、
        // 保存座標が無効／スクリーン外の場合はそれがそのままフォールバックになる。
        //
        // 注意: PositionChanged の購読は OnOpened の位置復元完了後に行う。
        // constructor で購読してしまうと、App.ShowWindow が Show() 前に行う
        // centering が PositionChanged を発火し、OnPositionChanged が centered 座標を
        // LayoutInfo に保存してしまう（＝本来復元したかった前回の位置が上書きされる）バグがある
        // （gemini PR #17 レビュー対応）。
        var layout = ViewModels.Preferences.Instance.Layout;
        Width = layout.BlameWidth;
        Height = layout.BlameHeight;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Avalonia 11 では <see cref="WindowBase.Screens"/> が constructor 時点で null の場合があるため、
    /// ウィンドウ位置の復元は OnOpened で実施する（coderabbit PR #17 レビュー対応）。
    /// 復元失敗時のフォールバック（CenterOwner）は constructor 側で事前指定済み。
    /// </remarks>
    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);

        var layout = ViewModels.Preferences.Instance.Layout;

        // 先に Normal 状態で位置を復元してから、WindowState を Maximized に遷移させる
        // （逆順だと Position 設定時に最大化が解除されるプラットフォーム対策、gemini PR #17 レビュー対応）。
        // 位置復元失敗時は App.ShowWindow が Show() 前に適用した「アクティブスクリーン中央」がそのまま残る。
        TryRestoreWindowPosition(
            layout.BlamePositionX,
            layout.BlamePositionY,
            layout.BlameWidth,
            layout.BlameHeight);

        // 前回の最大化状態を復元する（Normal 位置は上で設定済みなので Restore 時の戻り先もそれになる）
        var state = layout.BlameWindowState;
        if (state == WindowState.Maximized || state == WindowState.FullScreen)
            WindowState = WindowState.Maximized;

        // 位置の初期復元が完了した後に PositionChanged を購読する（gemini PR #17 レビュー対応）。
        PositionChanged += OnPositionChanged;
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == WindowStateProperty)
        {
            var state = (WindowState)change.NewValue!;
            // Minimized を保存してしまうと次回起動時に最小化で復元されて困るのでフィルタする
            if (state != WindowState.Minimized)
                ViewModels.Preferences.Instance.Layout.BlameWindowState = state;
        }
    }

    /// <inheritdoc/>
    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);

        if (WindowState == WindowState.Normal)
        {
            var layout = ViewModels.Preferences.Instance.Layout;
            layout.BlameWidth = Width;
            layout.BlameHeight = Height;
        }
    }

    /// <summary>
    /// ウィンドウ位置変更時のハンドラ。通常状態の場合のみ位置を保存する。
    /// </summary>
    private void OnPositionChanged(object sender, PixelPointEventArgs e)
    {
        if (WindowState == WindowState.Normal)
        {
            var layout = ViewModels.Preferences.Instance.Layout;
            layout.BlamePositionX = Position.X;
            layout.BlamePositionY = Position.Y;
        }
    }

    /// <summary>
    /// ウィンドウが閉じられた後の処理。
    /// </summary>
    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
    }

    /// <summary>
    /// ポインターが離された際のイベント処理。
    /// </summary>
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);

        if (!e.Handled && DataContext is ViewModels.Blame blame)
        {
            if (e.InitialPressMouseButton == MouseButton.XButton1)
            {
                blame.Back();
                e.Handled = true;
            }
            else if (e.InitialPressMouseButton == MouseButton.XButton2)
            {
                blame.Forward();
                e.Handled = true;
            }
        }
    }
}
