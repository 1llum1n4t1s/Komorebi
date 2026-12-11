// nullable 移行未実施。1 ファイルずつ null 注釈を入れてこの 2 行を削除していく。
#nullable disable warnings
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

using AvaloniaEdit;
using AvaloniaEdit.Document;
using AvaloniaEdit.Editing;
using AvaloniaEdit.Rendering;
using AvaloniaEdit.TextMate;
using AvaloniaEdit.Utils;

namespace Komorebi.Views;

/// <summary>
/// ThemedTextDiffPresenterクラス。
/// </summary>
public class ThemedTextDiffPresenter : TextEditor
{
    /// <summary>
    /// VerticalSeparatorMarginクラス。
    /// </summary>
    public class VerticalSeparatorMargin : AbstractMargin
    {
        /// <summary>
        /// コントロールの描画処理を行う。
        /// </summary>
        public override void Render(DrawingContext context)
        {
            var presenter = this.FindAncestorOfType<ThemedTextDiffPresenter>();
            if (presenter is not null)
            {
                var pen = new Pen(presenter.LineBrush);
                context.DrawLine(pen, new Point(0.5, 0), new Point(0.5, Bounds.Height));
            }
        }

        /// <summary>
        /// コントロールの測定処理をオーバーライドする。
        /// </summary>
        protected override Size MeasureOverride(Size availableSize)
        {
            return new Size(1, 0);
        }
    }

    /// <summary>
    /// LineNumberMarginクラス。
    /// </summary>
    public class LineNumberMargin : AbstractMargin
    {
        /// <summary>
        /// コンストラクタ。コンポーネントを初期化する。
        /// </summary>
        public LineNumberMargin(bool usePresenter, bool isOld)
        {
            _usePresenter = usePresenter;
            _isOld = isOld;

            Margin = new Thickness(8, 0);
            ClipToBounds = true;
        }

        /// <summary>
        /// コントロールの描画処理を行う。
        /// </summary>
        public override void Render(DrawingContext context)
        {
            var presenter = this.FindAncestorOfType<ThemedTextDiffPresenter>();
            if (presenter is null)
                return;

            var isOld = _isOld;
            if (_usePresenter)
                isOld = presenter.IsOld;

            var lines = presenter.GetLines();
            var view = TextView;
            if (view is { VisualLinesValid: true })
            {
                var typeface = view.CreateTypeface();
                foreach (var line in view.VisualLines)
                {
                    if (line.IsDisposed || line.FirstDocumentLine is null || line.FirstDocumentLine.IsDeleted)
                        continue;

                    var index = line.FirstDocumentLine.LineNumber;
                    if (index > lines.Count)
                        break;

                    var info = lines[index - 1];
                    var lineNumber = isOld ? info.OldLine : info.NewLine;
                    if (string.IsNullOrEmpty(lineNumber))
                        continue;

                    var y = line.GetTextLineVisualYPosition(line.TextLines[0], VisualYPosition.LineMiddle) - view.VerticalOffset;
                    var txt = new FormattedText(
                        lineNumber,
                        CultureInfo.CurrentCulture,
                        FlowDirection.LeftToRight,
                        typeface,
                        presenter.FontSize,
                        presenter.Foreground);
                    context.DrawText(txt, new Point(Bounds.Width - txt.Width, y - (txt.Height * 0.5)));
                }
            }
        }

        /// <summary>
        /// LineNumberMargin の幅を MaxLineNumber に応じて動的計算する（upstream 8713e586 #2276）。
        /// FontSize 変更時にも正しく追従するように MeasureOverride で毎回計算する。
        /// </summary>
        protected override Size MeasureOverride(Size availableSize)
        {
            if (DataContext is not ViewModels.TextDiffContext ctx)
                return new Size(0, 0);

            var typeface = new Typeface(TextArea.FontFamily);
            var test = new FormattedText(
                $"{ctx.Data.MaxLineNumber}",
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                typeface,
                TextArea.FontSize,
                Brushes.White);

            return new Size(test.Width, 0);
        }

        /// <summary>プレゼンターのIsOldプロパティを参照するかどうか。</summary>
        private readonly bool _usePresenter;
        /// <summary>旧側の行番号を表示するかどうか。</summary>
        private readonly bool _isOld;
    }

    /// <summary>
    /// LineModifyTypeMarginクラス。
    /// </summary>
    public class LineModifyTypeMargin : AbstractMargin
    {
        /// <summary>
        /// コンストラクタ。コンポーネントを初期化する。
        /// </summary>
        public LineModifyTypeMargin()
        {
            Margin = new Thickness(1, 0);
            ClipToBounds = true;
        }

        /// <summary>
        /// コントロールの描画処理を行う。
        /// </summary>
        public override void Render(DrawingContext context)
        {
            var presenter = this.FindAncestorOfType<ThemedTextDiffPresenter>();
            if (presenter is null)
                return;

            var lines = presenter.GetLines();
            var view = TextView;
            if (view is { VisualLinesValid: true })
            {
                var typeface = view.CreateTypeface();
                foreach (var line in view.VisualLines)
                {
                    if (line.IsDisposed || line.FirstDocumentLine is null || line.FirstDocumentLine.IsDeleted)
                        continue;

                    var index = line.FirstDocumentLine.LineNumber;
                    if (index > lines.Count)
                        break;

                    var info = lines[index - 1];
                    var y = line.GetTextLineVisualYPosition(line.TextLines[0], VisualYPosition.LineMiddle) - view.VerticalOffset;
                    FormattedText indicator = null;
                    if (info.Type == Models.TextDiffLineType.Added)
                    {
                        indicator = new FormattedText(
                            "+",
                            CultureInfo.CurrentCulture,
                            FlowDirection.LeftToRight,
                            typeface,
                            presenter.FontSize,
                            Brushes.Green);
                    }
                    else if (info.Type == Models.TextDiffLineType.Deleted)
                    {
                        indicator = new FormattedText(
                            "-",
                            CultureInfo.CurrentCulture,
                            FlowDirection.LeftToRight,
                            typeface,
                            presenter.FontSize,
                            Brushes.Red);
                    }

                    if (indicator is not null)
                        context.DrawText(indicator, new Point(0, y - (indicator.Height * 0.5)));
                }
            }
        }

        /// <summary>
        /// コントロールの測定処理をオーバーライドする。
        /// </summary>
        protected override Size MeasureOverride(Size availableSize)
        {
            var presenter = this.FindAncestorOfType<ThemedTextDiffPresenter>();
            if (presenter is null)
                return new Size(0, 0);

            var typeface = TextView.CreateTypeface();
            var test = new FormattedText(
                "-",
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                typeface,
                presenter.FontSize,
                Brushes.White);
            return new Size(test.Width, 0);
        }

        /// <summary>
        /// データコンテキストが変更された際の処理。
        /// </summary>
        protected override void OnDataContextChanged(EventArgs e)
        {
            base.OnDataContextChanged(e);
            InvalidateVisual();
        }
    }

    /// <summary>
    /// LineBackgroundRendererクラス。
    /// </summary>
    public class LineBackgroundRenderer : IBackgroundRenderer
    {
        public KnownLayer Layer => KnownLayer.Background;

        /// <summary>
        /// コンストラクタ。コンポーネントを初期化する。
        /// </summary>
        public LineBackgroundRenderer(ThemedTextDiffPresenter presenter)
        {
            _presenter = presenter;
        }

        /// <summary>
        /// Drawの処理を行う。
        /// </summary>
        public void Draw(TextView textView, DrawingContext drawingContext)
        {
            if (_presenter.Document is null || !textView.VisualLinesValid)
                return;

            var changeBlock = _presenter.BlockNavigation.GetCurrentBlock();

            // Draw はスクロール・キャレット点滅・選択変更のたびに呼ばれるホットパスのため、
            // Pen の毎フレーム生成を避けてブラシが変わったときのみ再構築する (GC 圧削減、upstream 未対応)
            if (!ReferenceEquals(_changeBlockBorderBrush, _presenter.BlockBorderHighlightBrush))
            {
                _changeBlockBorderBrush = _presenter.BlockBorderHighlightBrush;
                _changeBlockBorder = new Pen(_changeBlockBorderBrush);
            }
            var changeBlockBorder = _changeBlockBorder;

            var lines = _presenter.GetLines();
            var width = textView.Bounds.Width;
            var pixelHeight = PixelSnapHelpers.GetPixelSize(textView).Height;
            foreach (var line in textView.VisualLines)
            {
                if (line.IsDisposed || line.FirstDocumentLine is null || line.FirstDocumentLine.IsDeleted)
                    continue;

                var index = line.FirstDocumentLine.LineNumber;
                if (index > lines.Count)
                    break;

                var info = lines[index - 1];

                var startY = line.GetTextLineVisualYPosition(line.TextLines[0], VisualYPosition.LineTop) - textView.VerticalOffset;
                var endY = line.GetTextLineVisualYPosition(line.TextLines[^1], VisualYPosition.LineBottom) - textView.VerticalOffset;

                var bg = GetBrushByLineType(info.Type);
                if (bg is not null)
                {
                    drawingContext.DrawRectangle(bg, null, new Rect(0, startY, width, endY - startY));

                    if (info.Highlights.Count > 0)
                    {
                        var highlightBG = info.Type == Models.TextDiffLineType.Added ? _presenter.AddedHighlightBrush : _presenter.DeletedHighlightBrush;
                        var processingIdxStart = 0;
                        var processingIdxEnd = 0;
                        var nextHighlight = 0;

                        foreach (var tl in line.TextLines)
                        {
                            processingIdxEnd += tl.Length;

                            var y = line.GetTextLineVisualYPosition(tl, VisualYPosition.LineTop) - textView.VerticalOffset;
                            var h = line.GetTextLineVisualYPosition(tl, VisualYPosition.LineBottom) - textView.VerticalOffset - y;

                            while (nextHighlight < info.Highlights.Count)
                            {
                                var highlight = info.Highlights[nextHighlight];
                                if (highlight.Start >= processingIdxEnd)
                                    break;

                                var start = line.GetVisualColumn(highlight.Start < processingIdxStart ? processingIdxStart : highlight.Start);
                                var end = line.GetVisualColumn(highlight.End >= processingIdxEnd ? processingIdxEnd : highlight.End + 1);

                                var x = line.GetTextLineVisualXPosition(tl, start) - textView.HorizontalOffset;
                                var w = line.GetTextLineVisualXPosition(tl, end) - textView.HorizontalOffset - x;
                                var rect = new Rect(x, y, w, h);
                                drawingContext.DrawRectangle(highlightBG, null, rect);

                                if (highlight.End >= processingIdxEnd)
                                    break;

                                nextHighlight++;
                            }

                            processingIdxStart = processingIdxEnd;
                        }
                    }
                }

                if (info.NoNewLineEndOfFile)
                {
                    var lastTextLine = line.TextLines[^1];
                    var radius = (lastTextLine.Height - 4) * 0.5;
                    var pen = s_noNewLineIndicatorPen;
                    var indicatorX = lastTextLine.WidthIncludingTrailingWhitespace - textView.HorizontalOffset + radius + 4;
                    var indicatorY = line.GetTextLineVisualYPosition(lastTextLine, VisualYPosition.TextMiddle) - textView.VerticalOffset + 0.5;
                    drawingContext.DrawEllipse(null, pen, new Point(indicatorX, indicatorY), radius, radius);
                    drawingContext.DrawLine(pen, new Point(indicatorX - radius + 3, indicatorY), new Point(indicatorX + radius - 3, indicatorY));
                }
                else if (_presenter.ShowHiddenSymbols &&
                    info.Type is Models.TextDiffLineType.Normal or Models.TextDiffLineType.Added or Models.TextDiffLineType.Deleted)
                {
                    var lastTextLine = line.TextLines[^1];
                    var indicatorX = lastTextLine.WidthIncludingTrailingWhitespace - textView.HorizontalOffset + 2;
                    var indicatorY = line.GetTextLineVisualYPosition(lastTextLine, VisualYPosition.TextMiddle) - textView.VerticalOffset;
                    var ending = info.RawContent.Length > 0 && info.RawContent[^1] == '\r' ? "\\r\\n" : "\\n";
                    var indicator = new FormattedText(ending, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                        textView.CreateTypeface(), _presenter.FontSize, _presenter.LineBrush);
                    drawingContext.DrawText(indicator, new Point(indicatorX, indicatorY - indicator.Height * 0.5));
                }

                if (changeBlock is null)
                    continue;

                if (index == changeBlock.Start)
                {
                    var alignedY = PixelSnapHelpers.PixelAlign(startY, pixelHeight);
                    drawingContext.DrawLine(changeBlockBorder, new Point(0, alignedY), new Point(width, alignedY));
                }

                if (index == changeBlock.End)
                {
                    var alignedY = PixelSnapHelpers.PixelAlign(endY, pixelHeight);
                    drawingContext.DrawLine(changeBlockBorder, new Point(0, alignedY), new Point(width, alignedY));
                }
            }
        }

        /// <summary>
        /// GetBrushByLineTypeの処理を行う。
        /// </summary>
        private IBrush GetBrushByLineType(Models.TextDiffLineType type)
        {
            return type switch
            {
                Models.TextDiffLineType.None => _presenter.EmptyContentBackground,
                Models.TextDiffLineType.Added => _presenter.AddedContentBackground,
                Models.TextDiffLineType.Deleted => _presenter.DeletedContentBackground,
                _ => null,
            };
        }

        /// <summary>描画対象のテキストDiffプレゼンター。</summary>
        private readonly ThemedTextDiffPresenter _presenter;
        /// <summary>変更ブロック境界線ペンのキャッシュ (Draw ごとの再生成を避ける)。</summary>
        private Pen _changeBlockBorder;
        /// <summary>キャッシュ済みペンが参照しているブラシ (テーマ変更検知用)。</summary>
        private IBrush _changeBlockBorderBrush;
        /// <summary>「ファイル末尾に改行なし」インジケーター用の共有ペン (不変ブラシのため static)。</summary>
        private static readonly Pen s_noNewLineIndicatorPen = new(Brushes.Red, 2);
    }

    /// <summary>
    /// LineStyleTransformerクラス。
    /// </summary>
    public class LineStyleTransformer(ThemedTextDiffPresenter presenter) : DocumentColorizingTransformer
    {
        /// <summary>
        /// ColorizeLineの処理を行う。
        /// </summary>
        protected override void ColorizeLine(DocumentLine line)
        {
            var lines = presenter.GetLines();
            var idx = line.LineNumber;
            if (idx > lines.Count)
                return;

            var info = lines[idx - 1];
            if (info.Type == Models.TextDiffLineType.Indicator)
            {
                ChangeLinePart(line.Offset, line.EndOffset, v =>
                {
                    v.TextRunProperties.SetForegroundBrush(presenter.IndicatorForeground);
                    v.TextRunProperties.SetTypeface(new Typeface(presenter.FontFamily, FontStyle.Italic));
                });
            }
        }
    }

    public static readonly StyledProperty<string> FileNameProperty =
        AvaloniaProperty.Register<ThemedTextDiffPresenter, string>(nameof(FileName), string.Empty);

    public string FileName
    {
        get => GetValue(FileNameProperty);
        set => SetValue(FileNameProperty, value);
    }

    public static readonly StyledProperty<bool> IsOldProperty =
        AvaloniaProperty.Register<ThemedTextDiffPresenter, bool>(nameof(IsOld));

    public bool IsOld
    {
        get => GetValue(IsOldProperty);
        set => SetValue(IsOldProperty, value);
    }

    public static readonly StyledProperty<IBrush> LineBrushProperty =
        AvaloniaProperty.Register<ThemedTextDiffPresenter, IBrush>(nameof(LineBrush), new SolidColorBrush(Colors.DarkGray));

    public IBrush LineBrush
    {
        get => GetValue(LineBrushProperty);
        set => SetValue(LineBrushProperty, value);
    }

    public static readonly StyledProperty<IBrush> EmptyContentBackgroundProperty =
        AvaloniaProperty.Register<ThemedTextDiffPresenter, IBrush>(nameof(EmptyContentBackground), new SolidColorBrush(Color.FromArgb(60, 0, 0, 0)));

    public IBrush EmptyContentBackground
    {
        get => GetValue(EmptyContentBackgroundProperty);
        set => SetValue(EmptyContentBackgroundProperty, value);
    }

    public static readonly StyledProperty<IBrush> AddedContentBackgroundProperty =
        AvaloniaProperty.Register<ThemedTextDiffPresenter, IBrush>(nameof(AddedContentBackground), new SolidColorBrush(Color.FromArgb(60, 0, 255, 0)));

    public IBrush AddedContentBackground
    {
        get => GetValue(AddedContentBackgroundProperty);
        set => SetValue(AddedContentBackgroundProperty, value);
    }

    public static readonly StyledProperty<IBrush> DeletedContentBackgroundProperty =
        AvaloniaProperty.Register<ThemedTextDiffPresenter, IBrush>(nameof(DeletedContentBackground), new SolidColorBrush(Color.FromArgb(60, 255, 0, 0)));

    public IBrush DeletedContentBackground
    {
        get => GetValue(DeletedContentBackgroundProperty);
        set => SetValue(DeletedContentBackgroundProperty, value);
    }

    public static readonly StyledProperty<IBrush> AddedHighlightBrushProperty =
        AvaloniaProperty.Register<ThemedTextDiffPresenter, IBrush>(nameof(AddedHighlightBrush), new SolidColorBrush(Color.FromArgb(90, 0, 255, 0)));

    public IBrush AddedHighlightBrush
    {
        get => GetValue(AddedHighlightBrushProperty);
        set => SetValue(AddedHighlightBrushProperty, value);
    }

    public static readonly StyledProperty<IBrush> DeletedHighlightBrushProperty =
        AvaloniaProperty.Register<ThemedTextDiffPresenter, IBrush>(nameof(DeletedHighlightBrush), new SolidColorBrush(Color.FromArgb(80, 255, 0, 0)));

    public IBrush DeletedHighlightBrush
    {
        get => GetValue(DeletedHighlightBrushProperty);
        set => SetValue(DeletedHighlightBrushProperty, value);
    }

    public static readonly StyledProperty<IBrush> IndicatorForegroundProperty =
        AvaloniaProperty.Register<ThemedTextDiffPresenter, IBrush>(nameof(IndicatorForeground), Brushes.Gray);

    public IBrush IndicatorForeground
    {
        get => GetValue(IndicatorForegroundProperty);
        set => SetValue(IndicatorForegroundProperty, value);
    }

    public static readonly StyledProperty<IBrush> BlockBorderHighlightBrushProperty =
        AvaloniaProperty.Register<ThemedTextDiffPresenter, IBrush>(nameof(BlockBorderHighlightBrush), Brushes.Gray);

    public IBrush BlockBorderHighlightBrush
    {
        get => GetValue(BlockBorderHighlightBrushProperty);
        set => SetValue(BlockBorderHighlightBrushProperty, value);
    }

    public static readonly StyledProperty<bool> UseSyntaxHighlightingProperty =
        AvaloniaProperty.Register<ThemedTextDiffPresenter, bool>(nameof(UseSyntaxHighlighting));

    public bool UseSyntaxHighlighting
    {
        get => GetValue(UseSyntaxHighlightingProperty);
        set => SetValue(UseSyntaxHighlightingProperty, value);
    }

    public static readonly StyledProperty<bool> ShowHiddenSymbolsProperty =
        AvaloniaProperty.Register<ThemedTextDiffPresenter, bool>(nameof(ShowHiddenSymbols));

    public bool ShowHiddenSymbols
    {
        get => GetValue(ShowHiddenSymbolsProperty);
        set => SetValue(ShowHiddenSymbolsProperty, value);
    }

    public static readonly StyledProperty<int> TabWidthProperty =
        AvaloniaProperty.Register<ThemedTextDiffPresenter, int>(nameof(TabWidth), 4);

    public int TabWidth
    {
        get => GetValue(TabWidthProperty);
        set => SetValue(TabWidthProperty, value);
    }

    public static readonly StyledProperty<ViewModels.TextDiffSelectedChunk> SelectedChunkProperty =
        AvaloniaProperty.Register<ThemedTextDiffPresenter, ViewModels.TextDiffSelectedChunk>(nameof(SelectedChunk));

    public ViewModels.TextDiffSelectedChunk SelectedChunk
    {
        get => GetValue(SelectedChunkProperty);
        set => SetValue(SelectedChunkProperty, value);
    }

    public static readonly StyledProperty<ViewModels.BlockNavigation> BlockNavigationProperty =
        AvaloniaProperty.Register<ThemedTextDiffPresenter, ViewModels.BlockNavigation>(nameof(BlockNavigation));

    public ViewModels.BlockNavigation BlockNavigation
    {
        get => GetValue(BlockNavigationProperty);
        set => SetValue(BlockNavigationProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(TextEditor);

    /// <summary>
    /// ThemedTextDiffPresenterの処理を行う。
    /// </summary>
    public ThemedTextDiffPresenter(TextArea area, TextDocument doc) : base(area, doc)
    {
        IsReadOnly = true;
        ShowLineNumbers = false;
        BorderThickness = new Thickness(0);

        Options.IndentationSize = TabWidth;
        Options.EnableHyperlinks = false;
        Options.EnableEmailHyperlinks = false;
        Options.ShowEndOfLine = false;
        Options.AllowScrollBelowDocument = false;

        _lineStyleTransformer = new LineStyleTransformer(this);

        TextArea.TextView.Margin = new Thickness(2, 0);
        TextArea.TextView.BackgroundRenderers.Add(new LineBackgroundRenderer(this));
        TextArea.TextView.BackgroundRenderers.Add(new LineFlashRenderer(this, () => _flashLine));
        TextArea.TextView.LineTransformers.Add(_lineStyleTransformer);
    }

    /// <summary>
    /// 新側の最大行番号を返す（行が無ければ 0）。
    /// </summary>
    public int GetMaxNewLineNumber()
    {
        var lines = GetLines();
        for (var i = lines.Count - 1; i >= 0; i--)
        {
            if (lines[i].NewLineNumber > 0)
                return lines[i].NewLineNumber;
        }
        return 0;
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
    /// 新側の行番号に最も近い行へ移動してハイライトする。
    /// </summary>
    public void GotoNewLine(int newLine)
    {
        var lines = GetLines();
        var target = -1;
        for (var i = 0; i < lines.Count; i++)
        {
            var n = lines[i].NewLineNumber;
            if (n == 0)
                continue;
            if (n >= newLine)
            {
                target = i + 1; // 文書行は 1 始まり
                break;
            }
        }
        if (target < 0)
            target = lines.Count;
        if (target <= 0)
            return;

        TextArea.Caret.Line = target;
        ScrollToLine(target);
        FlashLine(target);
    }

    /// <summary>
    /// GotoChangeの処理を行う。
    /// </summary>
    public void GotoChange(ViewModels.BlockNavigationDirection direction)
    {
        if (DataContext is not ViewModels.TextDiffContext)
            return;

        var block = BlockNavigation.Goto(direction);
        if (block is not null)
        {
            TextArea.Caret.Line = block.Start;
            ScrollToLine(block.Start);
        }
    }

    /// <summary>
    /// コントロールの描画処理を行う。
    /// </summary>
    public override void Render(DrawingContext context)
    {
        base.Render(context);

        var chunk = SelectedChunk;
        if (chunk is null || (!chunk.Combined && chunk.IsOldSide != IsOld))
            return;

        var extentHeight = ExtentHeight;
        var width = extentHeight > Bounds.Height ? Bounds.Width - 12 : Bounds.Width;
        var color = (Color)this.FindResource("SystemAccentColor")!;
        var brush = new SolidColorBrush(color, 0.1);
        var pen = new Pen(color.ToUInt32());
        var rect = new Rect(0, chunk.Y, width, chunk.Height);
        var aligned = PixelSnapHelpers.PixelAlign(rect, PixelSnapHelpers.GetPixelSize(this));

        context.DrawRectangle(brush, null, aligned);
        context.DrawLine(pen, aligned.TopLeft, aligned.TopRight);
        context.DrawLine(pen, aligned.BottomLeft, aligned.BottomRight);
    }

    /// <summary>
    /// コントロールが読み込まれた際の処理。
    /// </summary>
    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);

        TextArea.Caret.PositionChanged += OnTextAreaCaretPositionChanged;
        TextArea.TextView.ContextRequested += OnTextViewContextRequested;
        TextArea.TextView.PointerEntered += OnTextViewPointerChanged;
        TextArea.TextView.PointerMoved += OnTextViewPointerChanged;
        TextArea.TextView.PointerWheelChanged += OnTextViewPointerWheelChanged;
        TextArea.TextView.VisualLinesChanged += OnTextViewVisualLinesChanged;

        TextArea.AddHandler(KeyDownEvent, OnTextAreaKeyDown, RoutingStrategies.Tunnel);

        UpdateTextMate();
        OnTextViewVisualLinesChanged(null, null);
    }

    /// <summary>
    /// コントロールがアンロードされた際の処理。
    /// </summary>
    protected override void OnUnloaded(RoutedEventArgs e)
    {
        base.OnUnloaded(e);

        TextArea.RemoveHandler(KeyDownEvent, OnTextAreaKeyDown);

        TextArea.Caret.PositionChanged -= OnTextAreaCaretPositionChanged;
        TextArea.TextView.ContextRequested -= OnTextViewContextRequested;
        TextArea.TextView.PointerEntered -= OnTextViewPointerChanged;
        TextArea.TextView.PointerMoved -= OnTextViewPointerChanged;
        TextArea.TextView.PointerWheelChanged -= OnTextViewPointerWheelChanged;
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

        if (change.Property == UseSyntaxHighlightingProperty)
        {
            UpdateTextMate();
        }
        else if (change.Property == ShowHiddenSymbolsProperty)
        {
            var val = ShowHiddenSymbols;
            Options.ShowTabs = val;
            Options.ShowSpaces = val;
        }
        else if (change.Property == TabWidthProperty)
        {
            Options.IndentationSize = TabWidth;
        }
        else if (change.Property == FileNameProperty)
        {
            Models.TextMateHelper.SetGrammarByFileName(_textMate, FileName);
        }
        else if (change.Property.Name == nameof(ActualThemeVariant) && change.NewValue is not null)
        {
            Models.TextMateHelper.SetThemeByApp(_textMate);
        }
        else if (change.Property == SelectedChunkProperty)
        {
            InvalidateVisual();
        }
        else if (change.Property == BlockNavigationProperty)
        {
            TextArea?.TextView?.Redraw();
        }
    }

    /// <summary>
    /// データコンテキストが変更された際の処理。
    /// </summary>
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        // upstream 8713e586 (#2276): LineNumberMargin の幅計算は MeasureOverride に移動したため、
        // ここでの事前計算は不要。
        if (DataContext is not ViewModels.TextDiffContext ctx)
            return;
        if (ctx.IsSideBySide() && !IsOld)
            return;

        var line = ctx.BlockNavigation.GetCurrentBlock()?.Start ?? 0;
        if (line == 0)
            return;

        Dispatcher.UIThread.Post(() =>
        {
            if (ReferenceEquals(DataContext, ctx))
                ScrollToLine(line);
        }, DispatcherPriority.Background);
    }

    /// <summary>
    /// UpdateSelectedChunkの処理を行う。
    /// </summary>
    protected virtual void UpdateSelectedChunk(double y)
    {
    }

    /// <summary>
    /// TextAreaKeyDownイベントのハンドラ。
    /// </summary>
    private async void OnTextAreaKeyDown(object sender, KeyEventArgs e)
    {
        if (e.KeyModifiers.Equals(OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control))
        {
            if (e.Key is Key.C or Key.Insert)
            {
                e.Handled = true;

                if (CanCopyText())
                    await CopyWithoutIndicatorsAsync();
            }
        }

        if (!e.Handled)
            base.OnKeyDown(e);
    }

    /// <summary>
    /// TextAreaCaretPositionChangedイベントのハンドラ。
    /// </summary>
    private void OnTextAreaCaretPositionChanged(object sender, EventArgs e)
    {
        BlockNavigation.UpdateByCaretPosition(TextArea?.Caret?.Line ?? 0);
    }

    /// <summary>
    /// TextViewContextRequestedイベントのハンドラ。
    /// </summary>
    private void OnTextViewContextRequested(object sender, ContextRequestedEventArgs e)
    {
        if (!CanCopyText())
            return;

        var copy = new MenuItem();
        copy.Header = App.Text("Copy");
        copy.Icon = App.CreateMenuIcon("Icons.Copy");
        copy.Click += async (_, ev) =>
        {
            await CopyWithoutIndicatorsAsync();
            ev.Handled = true;
        };

        var copyAsPatch = new MenuItem();
        copyAsPatch.Header = App.Text("CopyAsPatch");
        copyAsPatch.Icon = App.CreateMenuIcon("Icons.Copy");
        copyAsPatch.Click += async (_, ev) =>
        {
            await CopyAsPatchAsync();
            ev.Handled = true;
        };

        var menu = new ContextMenu();
        menu.Items.Add(copy);
        menu.Items.Add(copyAsPatch);
        menu.Open(TextArea.TextView);

        e.Handled = true;
    }

    /// <summary>
    /// TextViewPointerChangedイベントのハンドラ。
    /// </summary>
    private void OnTextViewPointerChanged(object sender, PointerEventArgs e)
    {
        if (DataContext is not ViewModels.TextDiffContext { Option: { WorkingCopyChange: { } } })
            return;

        if (sender is not TextView view)
            return;

        var selection = TextArea.Selection;
        if (selection is null || selection.IsEmpty)
        {
            if (_lastSelectStart != _lastSelectEnd)
            {
                _lastSelectStart = TextLocation.Empty;
                _lastSelectEnd = TextLocation.Empty;
            }

            var chunk = SelectedChunk;
            if (chunk is not null)
            {
                var rect = new Rect(0, chunk.Y, Bounds.Width, chunk.Height);
                if (rect.Contains(e.GetPosition(this)))
                    return;
            }

            UpdateSelectedChunk(e.GetPosition(view).Y + view.VerticalOffset);
            return;
        }

        var start = selection.StartPosition.Location;
        var end = selection.EndPosition.Location;
        if (_lastSelectStart != start || _lastSelectEnd != end)
        {
            _lastSelectStart = start;
            _lastSelectEnd = end;
            UpdateSelectedChunk(e.GetPosition(view).Y + view.VerticalOffset);
            return;
        }

        if (SelectedChunk is null)
            UpdateSelectedChunk(e.GetPosition(view).Y + view.VerticalOffset);
    }

    /// <summary>
    /// TextViewPointerWheelChangedイベントのハンドラ。
    /// </summary>
    private void OnTextViewPointerWheelChanged(object sender, PointerWheelEventArgs e)
    {
        if (DataContext is not ViewModels.TextDiffContext { Option: { WorkingCopyChange: { } } })
            return;

        if (sender is not TextView view)
            return;

        var y = e.GetPosition(view).Y + view.VerticalOffset;
        Dispatcher.UIThread.Post(() => UpdateSelectedChunk(y));
    }

    /// <summary>
    /// TextViewVisualLinesChangedイベントのハンドラ。
    /// </summary>
    private void OnTextViewVisualLinesChanged(object sender, EventArgs e)
    {
        if (DataContext is not ViewModels.TextDiffContext ctx)
            return;

        // upstream 8713e586 (#2276): FontSize 変更時にも全 LeftMargins のレイアウトが再計算されるよう invalidate する
        foreach (var margin in TextArea.LeftMargins)
            margin.InvalidateMeasure();

        if (ctx.IsSideBySide() && !IsOld)
            return;

        if (!TextArea.TextView.VisualLinesValid)
        {
            ctx.DisplayRange = null;
            return;
        }

        var lines = GetLines();
        var start = int.MaxValue;
        var count = 0;
        foreach (var line in TextArea.TextView.VisualLines)
        {
            if (line.IsDisposed || line.FirstDocumentLine is null || line.FirstDocumentLine.IsDeleted)
                continue;

            var index = line.FirstDocumentLine.LineNumber - 1;
            if (index >= lines.Count)
                continue;

            count++;
            if (start > index)
                start = index;
        }

        ctx.DisplayRange = new ViewModels.TextLineRange(start, start + count);
    }

    /// <summary>
    /// TrySetChunkの処理を行う。
    /// </summary>
    protected void TrySetChunk(ViewModels.TextDiffSelectedChunk chunk)
    {
        if (ViewModels.TextDiffSelectedChunk.IsChanged(SelectedChunk, chunk))
            SetCurrentValue(SelectedChunkProperty, chunk);
    }

    /// <summary>
    /// Listの処理を行う。
    /// </summary>
    private List<Models.TextDiffLine> GetLines()
    {
        if (DataContext is ViewModels.CombinedTextDiff combined)
            return combined.Data.Lines;

        if (DataContext is ViewModels.TwoSideTextDiff twoSides)
            return IsOld ? twoSides.Old : twoSides.New;

        return [];
    }

    /// <summary>
    /// UpdateTextMateの処理を行う。
    /// </summary>
    private void UpdateTextMate()
    {
        if (UseSyntaxHighlighting)
        {
            if (_textMate is null)
            {
                TextArea.TextView.LineTransformers.Remove(_lineStyleTransformer);
                _textMate = Models.TextMateHelper.CreateForEditor(this);
                TextArea.TextView.LineTransformers.Add(_lineStyleTransformer);
                Models.TextMateHelper.SetGrammarByFileName(_textMate, FileName);
            }
        }
        else
        {
            if (_textMate is not null)
            {
                _textMate.Dispose();
                _textMate = null;

                TextArea.TextView.Redraw();
            }
        }
    }

    private bool CanCopyText()
    {
        var selection = TextArea.Selection;
        if (selection.IsEmpty)
            return false;

        var startPosition = selection.StartPosition;
        var endPosition = selection.EndPosition;
        if (startPosition.Line == endPosition.Line)
        {
            var lines = GetLines();
            var idx = startPosition.Line - 1;
            if (idx >= lines.Count)
                return false;

            var line = lines[idx];
            return line.Type != Models.TextDiffLineType.Indicator && line.Type != Models.TextDiffLineType.None;
        }

        return true;
    }

    /// <summary>
    /// CopyWithoutIndicatorsAsyncの処理を行う。
    /// </summary>
    private async Task CopyWithoutIndicatorsAsync()
    {
        var selection = TextArea.Selection;
        var startPosition = selection.StartPosition;
        var endPosition = selection.EndPosition;

        if (startPosition.Location > endPosition.Location)
            (startPosition, endPosition) = (endPosition, startPosition);

        var startIdx = startPosition.Line - 1;
        var endIdx = endPosition.Line - 1;

        if (startIdx == endIdx)
        {
            await App.CopyTextAsync(SelectedText);
            return;
        }

        var lines = GetLines();
        var builder = new StringBuilder();
        for (var i = startIdx; i <= endIdx && i <= lines.Count - 1; i++)
        {
            var line = lines[i];
            if (line.Type is Models.TextDiffLineType.Indicator or Models.TextDiffLineType.None)
                continue;

            // The first selected line (partial selection)
            if (i == startIdx && startPosition.Column > 1)
            {
                builder.Append(line.Content.AsSpan(startPosition.Column - 1)).Append('\n');
                continue;
            }

            // The selection range is larger than original source.
            if (i == lines.Count - 1 && i < endIdx)
            {
                builder.Append(line.Content).Append('\n');
                break;
            }

            // For the last line (selection range is within original source)
            if (i == endIdx)
            {
                if (endPosition.Column - 1 < line.Content.Length)
                    builder.Append(line.Content.AsSpan(0, endPosition.Column - 1));
                else
                    builder.Append(line.Content);

                break;
            }

            // Other lines.
            builder.Append(line.Content).Append('\n');
        }

        await App.CopyTextAsync(builder.ToString());
    }

    /// <summary>
    /// 選択行をパッチ（unified diff）形式でクリップボードにコピーする。
    /// </summary>
    private async Task CopyAsPatchAsync()
    {
        if (DataContext is not ViewModels.TextDiffContext { Data: { } diff, Option: { } option } ctx)
            return;

        var selection = TextArea.Selection;
        var startPosition = selection.StartPosition;
        var endPosition = selection.EndPosition;

        if (startPosition.Location > endPosition.Location)
            (startPosition, endPosition) = (endPosition, startPosition);

        var maxIdx = GetLines().Count - 1;
        var startIdx = Math.Min(startPosition.Line - 1, maxIdx);
        var endIdx = Math.Min(endPosition.Line - 1, maxIdx);
        var isCombined = true;
        if (ctx is ViewModels.TwoSideTextDiff twoSides)
        {
            isCombined = false;
            twoSides.GetCombinedRangeForSingleSide(ref startIdx, ref endIdx, IsOld);
        }

        // upstream の PatchGenerator は未移植のため、既存の選択範囲パッチ生成 API で代替する
        var patchSelection = diff.MakeSelection(startIdx + 1, endIdx + 1, isCombined, IsOld);
        if (!patchSelection.HasChanges)
        {
            App.RaiseException(string.Empty, App.Text("Error.SelectChangedLines"));
            return;
        }

        using var temp = new TempFileScope();
        if (option.WorkingCopyChange is { WorkTree: Models.ChangeState.Untracked })
            // 未追跡ファイルは new file mode + /dev/null ヘッダー付きの新規パッチとして生成する
            // (既存ファイル形式だと適用先にファイルが無く git apply が失敗する)
            diff.GenerateNewPatchFromSelection(option.Path, null, patchSelection, false, temp.Path);
        else if (isCombined)
            diff.GeneratePatchFromSelection(option.Path, string.Empty, patchSelection, false, temp.Path);
        else
            diff.GeneratePatchFromSelectionSingleSide(option.Path, string.Empty, patchSelection, false, IsOld, temp.Path);

        var patchText = await File.ReadAllTextAsync(temp.Path);
        await App.CopyTextAsync(patchText);
    }

    /// <summary>TextMateシンタックスハイライト用インスタンス。</summary>
    private TextMate.Installation _textMate;
    /// <summary>前回の選択範囲の開始位置。</summary>
    private TextLocation _lastSelectStart = TextLocation.Empty;
    /// <summary>前回の選択範囲の終了位置。</summary>
    private TextLocation _lastSelectEnd = TextLocation.Empty;
    /// <summary>行スタイル変換用トランスフォーマー。</summary>
    private LineStyleTransformer _lineStyleTransformer;
    /// <summary>ハイライト中の文書行（無効時は -1）。</summary>
    private int _flashLine = -1;
    /// <summary>ハイライトを消す時刻（TickCount64）。</summary>
    private long _flashUntil;
}

/// <summary>
/// CombinedTextDiffPresenterクラス。
/// </summary>
public class CombinedTextDiffPresenter : ThemedTextDiffPresenter
{
    /// <summary>
    /// コンストラクタ。コンポーネントを初期化する。
    /// </summary>
    public CombinedTextDiffPresenter() : base(new TextArea(), new TextDocument())
    {
        TextArea.LeftMargins.Add(new LineNumberMargin(false, true));
        TextArea.LeftMargins.Add(new VerticalSeparatorMargin());
        TextArea.LeftMargins.Add(new LineNumberMargin(false, false));
        TextArea.LeftMargins.Add(new VerticalSeparatorMargin());
        TextArea.LeftMargins.Add(new LineModifyTypeMargin());
    }

    /// <summary>
    /// コントロールが読み込まれた際の処理。
    /// </summary>
    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);

        ApplyTemplate();

        _scrollViewer = this.FindDescendantOfType<ScrollViewer>();
        if (_scrollViewer is not null)
        {
            // upstream は ReflectionBinding("ScrollOffset") の TwoWay バインドだが、Native AOT で IL3050 になる。
            // VM → View は PropertySync、View → VM は OnTextViewScrollChanged で明示的に行う。
            RebindScrollOffset();
            _scrollViewer.ScrollChanged += OnTextViewScrollChanged;
        }
    }

    /// <summary>
    /// コントロールがアンロードされた際の処理。
    /// </summary>
    protected override void OnUnloaded(RoutedEventArgs e)
    {
        if (_scrollViewer is not null)
            _scrollViewer.ScrollChanged -= OnTextViewScrollChanged;

        _scrollOffsetSync?.Dispose();
        _scrollOffsetSync = null;

        base.OnUnloaded(e);
    }

    /// <summary>
    /// VM の ScrollOffset → ScrollViewer.Offset の同期を張り直す。
    /// DataContext が差し替わる (ContentControl による View 再利用) ケースに対応するため、
    /// Loaded と DataContext 変更の両方から呼ぶ。
    /// </summary>
    private void RebindScrollOffset()
    {
        _scrollOffsetSync?.Dispose();
        _scrollOffsetSync = null;

        if (_scrollViewer is not null && DataContext is ViewModels.CombinedTextDiff ctx)
        {
            _scrollOffsetSync = PropertySync.OneWay(
                _scrollViewer, ScrollViewer.OffsetProperty,
                ctx, nameof(ViewModels.TextDiffContext.ScrollOffset),
                static c => c.ScrollOffset);
        }
    }

    /// <summary>
    /// データコンテキストが変更された際の処理。
    /// </summary>
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        // View 再利用で DataContext が差し替わったら ScrollOffset 同期も張り直す。
        RebindScrollOffset();

        if (DataContext is ViewModels.CombinedTextDiff { Data: { } diff })
        {
            var builder = new StringBuilder();
            foreach (var line in diff.Lines)
            {
                if (line.Content.Length > 1000)
                {
                    builder.Append(line.Content.AsSpan(0, 1000));
                    builder.Append($"...({line.Content.Length - 1000} characters trimmed)");
                }
                else
                {
                    builder.Append(line.Content);
                }

                builder.Append('\n');
            }

            Text = builder.ToString();

            // upstream 37bd1fbd: ファイル全体の追加・削除では片側の行番号が常に空になるため、
            // 存在する側の行番号列（と区切り線）だけを表示する。View 再利用時も毎回設定し直す。
            // LeftMargins の並びはコンストラクターで追加した [旧行番号, 区切り, 新行番号, 区切り, 変更種別]。
            var oldLineNumberVisible = !diff.IsNewOrDeletedFile || diff.IsDeletedFile;
            var newLineNumberVisible = !diff.IsNewOrDeletedFile || diff.IsNewFile;
            TextArea.LeftMargins[0].IsVisible = oldLineNumberVisible;
            TextArea.LeftMargins[1].IsVisible = oldLineNumberVisible;
            TextArea.LeftMargins[2].IsVisible = newLineNumberVisible;
            TextArea.LeftMargins[3].IsVisible = newLineNumberVisible;
        }
        else
        {
            Text = string.Empty;
        }

    }

    /// <summary>
    /// UpdateSelectedChunkの処理を行う。
    /// </summary>
    protected override void UpdateSelectedChunk(double y)
    {
        if (DataContext is not ViewModels.CombinedTextDiff { Data: { } diff } combined)
            return;

        var view = TextArea.TextView;
        if (!view.VisualLinesValid)
            return;

        var selection = TextArea.Selection;
        if (!selection.IsEmpty)
        {
            var startIdx = Math.Min(selection.StartPosition.Line - 1, diff.Lines.Count - 1);
            var endIdx = Math.Min(selection.EndPosition.Line - 1, diff.Lines.Count - 1);

            if (startIdx > endIdx)
                (startIdx, endIdx) = (endIdx, startIdx);

            var hasChanges = false;
            for (var i = startIdx; i <= endIdx; i++)
            {
                var line = diff.Lines[i];
                if (line.Type == Models.TextDiffLineType.Added || line.Type == Models.TextDiffLineType.Deleted)
                {
                    hasChanges = true;
                    break;
                }
            }

            if (!hasChanges)
            {
                TrySetChunk(null);
                return;
            }

            var firstLineIdx = view.VisualLines[0].FirstDocumentLine.LineNumber - 1;
            var lastLineIdx = view.VisualLines[^1].FirstDocumentLine.LineNumber - 1;
            if (endIdx < firstLineIdx || startIdx > lastLineIdx)
            {
                TrySetChunk(null);
                return;
            }

            var startLine = view.GetVisualLine(startIdx + 1);
            var endLine = view.GetVisualLine(endIdx + 1);

            var rectStartY = startLine is not null ?
                startLine.GetTextLineVisualYPosition(startLine.TextLines[0], VisualYPosition.LineTop) - view.VerticalOffset :
                0;
            var rectEndY = endLine is not null ?
                endLine.GetTextLineVisualYPosition(endLine.TextLines[^1], VisualYPosition.LineBottom) - view.VerticalOffset :
                view.Bounds.Height;

            TrySetChunk(new(rectStartY, rectEndY - rectStartY, startIdx, endIdx, true, false));
        }
        else
        {
            var lineIdx = -1;
            foreach (var line in view.VisualLines)
            {
                if (line.IsDisposed || line.FirstDocumentLine is null || line.FirstDocumentLine.IsDeleted)
                    continue;

                var index = line.FirstDocumentLine.LineNumber;
                if (index > diff.Lines.Count)
                    break;

                var endY = line.GetTextLineVisualYPosition(line.TextLines[^1], VisualYPosition.LineBottom);
                if (endY > y)
                {
                    lineIdx = index - 1;
                    break;
                }
            }

            if (lineIdx == -1)
            {
                TrySetChunk(null);
                return;
            }

            var (startIdx, endIdx) = combined.FindRangeByIndex(diff.Lines, lineIdx);
            if (startIdx == -1)
            {
                TrySetChunk(null);
                return;
            }

            var startLine = view.GetVisualLine(startIdx + 1);
            var endLine = view.GetVisualLine(endIdx + 1);

            var rectStartY = startLine is not null ?
                startLine.GetTextLineVisualYPosition(startLine.TextLines[0], VisualYPosition.LineTop) - view.VerticalOffset :
                0;
            var rectEndY = endLine is not null ?
                endLine.GetTextLineVisualYPosition(endLine.TextLines[^1], VisualYPosition.LineBottom) - view.VerticalOffset :
                view.Bounds.Height;

            TrySetChunk(new(rectStartY, rectEndY - rectStartY, startIdx, endIdx, true, false));
        }
    }

    /// <summary>
    /// TextViewScrollChangedイベントのハンドラ。
    /// </summary>
    private void OnTextViewScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        // upstream の TwoWay バインド相当の View → VM 方向。同値のときは書き戻さず、
        // VM → View 同期との往復ループを防ぐ。
        if (_scrollViewer is not null &&
            DataContext is ViewModels.CombinedTextDiff ctx &&
            !ctx.ScrollOffset.NearlyEquals(_scrollViewer.Offset))
        {
            ctx.ScrollOffset = _scrollViewer.Offset;
        }

        if (!TextArea.TextView.IsPointerOver)
            TrySetChunk(null);
    }

    /// <summary>テキストビューのスクロールビューア参照（Combined用）。</summary>
    private ScrollViewer _scrollViewer;

    /// <summary>ScrollOffset 同期の購読ハンドル。</summary>
    private IDisposable _scrollOffsetSync;
}

/// <summary>
/// SingleSideTextDiffPresenterクラス。
/// </summary>
public class SingleSideTextDiffPresenter : ThemedTextDiffPresenter
{
    /// <summary>
    /// コンストラクタ。コンポーネントを初期化する。
    /// </summary>
    public SingleSideTextDiffPresenter() : base(new TextArea(), new TextDocument())
    {
        TextArea.LeftMargins.Add(new LineNumberMargin(true, false));
        TextArea.LeftMargins.Add(new VerticalSeparatorMargin());
        TextArea.LeftMargins.Add(new LineModifyTypeMargin());
    }

    /// <summary>
    /// プロパティが変更された際の処理。
    /// </summary>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == BlockNavigationProperty)
        {
            if (change.OldValue is ViewModels.BlockNavigation oldValue)
                oldValue.PropertyChanged -= OnBlockNavigationPropertyChanged;
            if (change.NewValue is ViewModels.BlockNavigation newValue)
                newValue.PropertyChanged += OnBlockNavigationPropertyChanged;
        }
    }

    /// <summary>
    /// コントロールが読み込まれた際の処理。
    /// </summary>
    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);

        ApplyTemplate();

        _scrollViewer = this.FindDescendantOfType<ScrollViewer>();
        if (_scrollViewer is not null)
        {
            _scrollViewer.ScrollChanged += OnTextViewScrollChanged;
            // upstream は ReflectionBinding("ScrollOffset") の OneWay バインドだが、Native AOT で IL3050 になる。
            // View → VM 方向は OnTextViewScrollChanged が担当しているので、ここは VM → View のみ同期する。
            RebindScrollOffset();
        }
    }

    /// <summary>
    /// コントロールがアンロードされた際の処理。
    /// </summary>
    protected override void OnUnloaded(RoutedEventArgs e)
    {
        if (_scrollViewer is not null)
        {
            _scrollViewer.ScrollChanged -= OnTextViewScrollChanged;
            _scrollViewer = null;
        }

        _scrollOffsetSync?.Dispose();
        _scrollOffsetSync = null;

        base.OnUnloaded(e);
    }

    /// <summary>
    /// VM の ScrollOffset → ScrollViewer.Offset の同期を張り直す。
    /// View 再利用で DataContext が差し替わるケースに対応するため Loaded と DataContext 変更の両方から呼ぶ。
    /// </summary>
    private void RebindScrollOffset()
    {
        _scrollOffsetSync?.Dispose();
        _scrollOffsetSync = null;

        if (_scrollViewer is not null && DataContext is ViewModels.TwoSideTextDiff diff)
        {
            _scrollOffsetSync = PropertySync.OneWay(
                _scrollViewer, ScrollViewer.OffsetProperty,
                diff, nameof(ViewModels.TextDiffContext.ScrollOffset),
                static d => d.ScrollOffset);
        }
    }

    /// <summary>
    /// データコンテキストが変更された際の処理。
    /// </summary>
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        // View 再利用で DataContext が差し替わったら ScrollOffset 同期も張り直す。
        RebindScrollOffset();

        if (DataContext is ViewModels.TwoSideTextDiff diff)
        {
            var builder = new StringBuilder();
            var lines = IsOld ? diff.Old : diff.New;
            foreach (var line in lines)
            {
                if (line.Content.Length > 1000)
                {
                    builder.Append(line.Content.AsSpan(0, 1000));
                    builder.Append($"...({line.Content.Length - 1000} characters trimmed)");
                }
                else
                {
                    builder.Append(line.Content);
                }

                builder.Append('\n');
            }

            Text = builder.ToString();
        }
        else
        {
            Text = string.Empty;
        }
    }

    /// <summary>
    /// UpdateSelectedChunkの処理を行う。
    /// </summary>
    protected override void UpdateSelectedChunk(double y)
    {
        if (DataContext is not ViewModels.TwoSideTextDiff diff)
            return;

        var view = TextArea.TextView;
        if (!view.VisualLinesValid)
            return;

        var lines = IsOld ? diff.Old : diff.New;
        var selection = TextArea.Selection;
        if (!selection.IsEmpty)
        {
            var startIdx = Math.Min(selection.StartPosition.Line - 1, lines.Count - 1);
            var endIdx = Math.Min(selection.EndPosition.Line - 1, lines.Count - 1);

            if (startIdx > endIdx)
                (startIdx, endIdx) = (endIdx, startIdx);

            var hasChanges = false;
            for (var i = startIdx; i <= endIdx; i++)
            {
                var line = lines[i];
                if (line.Type == Models.TextDiffLineType.Added || line.Type == Models.TextDiffLineType.Deleted)
                {
                    hasChanges = true;
                    break;
                }
            }

            if (!hasChanges)
            {
                TrySetChunk(null);
                return;
            }

            var firstLineIdx = view.VisualLines[0].FirstDocumentLine.LineNumber - 1;
            var lastLineIdx = view.VisualLines[^1].FirstDocumentLine.LineNumber - 1;
            if (endIdx < firstLineIdx || startIdx > lastLineIdx)
            {
                TrySetChunk(null);
                return;
            }

            var startLine = view.GetVisualLine(startIdx + 1);
            var endLine = view.GetVisualLine(endIdx + 1);

            var rectStartY = startLine is not null ?
                startLine.GetTextLineVisualYPosition(startLine.TextLines[0], VisualYPosition.LineTop) - view.VerticalOffset :
                0;
            var rectEndY = endLine is not null ?
                endLine.GetTextLineVisualYPosition(endLine.TextLines[^1], VisualYPosition.LineBottom) - view.VerticalOffset :
                view.Bounds.Height;

            diff.GetCombinedRangeForSingleSide(ref startIdx, ref endIdx, IsOld);
            TrySetChunk(new(rectStartY, rectEndY - rectStartY, startIdx, endIdx, false, IsOld));
        }
        else
        {
            var lineIdx = -1;
            foreach (var line in view.VisualLines)
            {
                if (line.IsDisposed || line.FirstDocumentLine is null || line.FirstDocumentLine.IsDeleted)
                    continue;

                var index = line.FirstDocumentLine.LineNumber;
                if (index > lines.Count)
                    break;

                var endY = line.GetTextLineVisualYPosition(line.TextLines[^1], VisualYPosition.LineBottom);
                if (endY > y)
                {
                    lineIdx = index - 1;
                    break;
                }
            }

            if (lineIdx == -1)
            {
                TrySetChunk(null);
                return;
            }

            var (startIdx, endIdx) = diff.FindRangeByIndex(lines, lineIdx);
            if (startIdx == -1)
            {
                TrySetChunk(null);
                return;
            }

            var startLine = view.GetVisualLine(startIdx + 1);
            var endLine = view.GetVisualLine(endIdx + 1);

            var rectStartY = startLine is not null ?
                startLine.GetTextLineVisualYPosition(startLine.TextLines[0], VisualYPosition.LineTop) - view.VerticalOffset :
                0;
            var rectEndY = endLine is not null ?
                endLine.GetTextLineVisualYPosition(endLine.TextLines[^1], VisualYPosition.LineBottom) - view.VerticalOffset :
                view.Bounds.Height;

            diff.GetCombinedRangeForBothSides(ref startIdx, ref endIdx, IsOld);
            TrySetChunk(new(rectStartY, rectEndY - rectStartY, startIdx, endIdx, true, false));
        }
    }

    /// <summary>
    /// TextViewScrollChangedイベントのハンドラ。
    /// </summary>
    private void OnTextViewScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (_scrollViewer is null || DataContext is not ViewModels.TwoSideTextDiff diff)
            return;

        if (diff.ScrollOffset.NearlyEquals(_scrollViewer.Offset))
            return;

        if (IsPointerOver || e.OffsetDelta.SquaredLength > 1.0f)
        {
            diff.ScrollOffset = _scrollViewer.Offset;

            if (!TextArea.TextView.IsPointerOver)
                TrySetChunk(null);
        }
    }

    /// <summary>
    /// BlockNavigationPropertyChangedイベントのハンドラ。
    /// </summary>
    private void OnBlockNavigationPropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        if ("Indicator".Equals(e.PropertyName, StringComparison.Ordinal))
            TextArea?.TextView?.Redraw();
    }

    /// <summary>テキストビューのスクロールビューア参照（SingleSide用）。</summary>
    private ScrollViewer _scrollViewer;

    /// <summary>ScrollOffset 同期の購読ハンドル。</summary>
    private IDisposable _scrollOffsetSync;
}

/// <summary>
/// TextDiffViewMinimapクラス。
/// </summary>
public class TextDiffViewMinimap : Control
{
    public static readonly StyledProperty<IBrush> AddedLineBrushProperty =
        AvaloniaProperty.Register<TextDiffViewMinimap, IBrush>(nameof(AddedLineBrush), new SolidColorBrush(Color.FromArgb(60, 0, 255, 0)));

    public IBrush AddedLineBrush
    {
        get => GetValue(AddedLineBrushProperty);
        set => SetValue(AddedLineBrushProperty, value);
    }

    public static readonly StyledProperty<IBrush> DeletedLineBrushProperty =
        AvaloniaProperty.Register<TextDiffViewMinimap, IBrush>(nameof(DeletedLineBrush), new SolidColorBrush(Color.FromArgb(60, 255, 0, 0)));

    public IBrush DeletedLineBrush
    {
        get => GetValue(DeletedLineBrushProperty);
        set => SetValue(DeletedLineBrushProperty, value);
    }

    public static readonly StyledProperty<ViewModels.TextLineRange> DisplayRangeProperty =
        AvaloniaProperty.Register<TextDiffViewMinimap, ViewModels.TextLineRange>(nameof(DisplayRange));

    public ViewModels.TextLineRange DisplayRange
    {
        get => GetValue(DisplayRangeProperty);
        set => SetValue(DisplayRangeProperty, value);
    }

    public static readonly StyledProperty<Color> DisplayRangeColorProperty =
        AvaloniaProperty.Register<TextDiffViewMinimap, Color>(nameof(DisplayRangeColor), Colors.RoyalBlue);

    public Color DisplayRangeColor
    {
        get => GetValue(DisplayRangeColorProperty);
        set => SetValue(DisplayRangeColorProperty, value);
    }

    /// <summary>
    /// コンストラクタ。コンポーネントを初期化する。
    /// </summary>
    static TextDiffViewMinimap()
    {
        AffectsRender<TextDiffViewMinimap>(
            AddedLineBrushProperty,
            DeletedLineBrushProperty,
            DisplayRangeProperty,
            DisplayRangeColorProperty);
    }

    /// <summary>
    /// コントロールの描画処理を行う。
    /// </summary>
    public override void Render(DrawingContext context)
    {
        context.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, Bounds.Width, Bounds.Height));

        var total = 0;
        if (DataContext is ViewModels.TwoSideTextDiff twoSideDiff)
        {
            var halfWidth = Bounds.Width * 0.5;
            total = Math.Max(twoSideDiff.Old.Count, twoSideDiff.New.Count);
            RenderSingleSide(context, twoSideDiff.Old, 0, halfWidth);
            RenderSingleSide(context, twoSideDiff.New, halfWidth, halfWidth);
        }
        else if (DataContext is ViewModels.CombinedTextDiff combined)
        {
            var data = combined.Data;
            total = data.Lines.Count;
            RenderSingleSide(context, data.Lines, 0, Bounds.Width);
        }

        var range = DisplayRange;
        if (range is null || range.End == 0)
            return;

        var startY = range.Start / (total * 1.0) * Bounds.Height;
        var endY = range.End / (total * 1.0) * Bounds.Height;
        var color = DisplayRangeColor;
        var brush = new SolidColorBrush(color, 0.2);
        var pen = new Pen(color.ToUInt32());
        var rect = new Rect(0, startY, Bounds.Width, endY - startY);

        context.DrawRectangle(brush, null, rect);
        context.DrawLine(pen, rect.TopLeft, rect.TopRight);
        context.DrawLine(pen, rect.BottomLeft, rect.BottomRight);
    }

    /// <summary>
    /// データコンテキストが変更された際の処理。
    /// </summary>
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        InvalidateVisual();
    }

    /// <summary>
    /// ポインターが押された際のイベント処理。
    /// </summary>
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);

        var range = DisplayRange;
        if (range is null || range.End == 0)
            return;

        int total;
        if (DataContext is ViewModels.TwoSideTextDiff twoSideDiff)
        {
            total = Math.Max(twoSideDiff.Old.Count, twoSideDiff.New.Count);
        }
        else if (DataContext is ViewModels.CombinedTextDiff combined)
        {
            var data = combined.Data;
            total = data.Lines.Count;
        }
        else
        {
            return;
        }

        var height = Bounds.Height;
        var startY = range.Start / (total * 1.0) * height;
        var endY = range.End / (total * 1.0) * height;
        var pressedY = e.GetPosition(this).Y;
        if (pressedY >= startY && pressedY <= endY)
            return;

        var line = Math.Max(1, Math.Min(total, (int)Math.Ceiling(pressedY * total / height)));
        if (Parent is Control parent)
            parent.FindLogicalDescendantOfType<ThemedTextDiffPresenter>()?.ScrollToLine(line);

        e.Handled = true;
    }

    /// <summary>
    /// RenderSingleSideの処理を行う。
    /// </summary>
    private void RenderSingleSide(DrawingContext context, List<Models.TextDiffLine> lines, double x, double width)
    {
        var total = lines.Count;
        var lastLineType = Models.TextDiffLineType.Indicator;
        var lastLineTypeStart = 0;

        for (int i = 0; i < total; i++)
        {
            var line = lines[i];
            if (line.Type != lastLineType)
            {
                RenderBlock(context, lastLineType, lastLineTypeStart, i - lastLineTypeStart, total, x, width);

                lastLineType = line.Type;
                lastLineTypeStart = i;
            }
        }

        RenderBlock(context, lastLineType, lastLineTypeStart, total - lastLineTypeStart, total, x, width);
    }

    /// <summary>
    /// RenderBlockの処理を行う。
    /// </summary>
    private void RenderBlock(DrawingContext context, Models.TextDiffLineType type, int start, int count, int total, double x, double width)
    {
        if (type == Models.TextDiffLineType.Added || type == Models.TextDiffLineType.Deleted)
        {
            var brush = type == Models.TextDiffLineType.Added ? AddedLineBrush : DeletedLineBrush;
            var y = start / (total * 1.0) * Bounds.Height;
            var h = Math.Max(0.5, count / (total * 1.0) * Bounds.Height);
            context.DrawRectangle(brush, null, new Rect(x, y, width, h));
        }
    }
}

/// <summary>
/// テキスト差分ビューのコードビハインド。
/// </summary>
public partial class TextDiffView : UserControl
{
    public static readonly StyledProperty<ViewModels.TextDiffSelectedChunk> SelectedChunkProperty =
        AvaloniaProperty.Register<TextDiffView, ViewModels.TextDiffSelectedChunk>(nameof(SelectedChunk));

    public ViewModels.TextDiffSelectedChunk SelectedChunk
    {
        get => GetValue(SelectedChunkProperty);
        set => SetValue(SelectedChunkProperty, value);
    }

    /// <summary>
    /// コンストラクタ。コンポーネントを初期化する。
    /// </summary>
    public TextDiffView()
    {
        InitializeComponent();
    }

    /// <summary>
    /// プロパティが変更された際の処理。
    /// </summary>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == SelectedChunkProperty)
        {
            if (SelectedChunk is { } chunk)
            {
                var syscmd = OperatingSystem.IsMacOS() ? "Cmd" : "Ctrl";
                var top = chunk.Y + 4;

                // サイドバイサイドで左（旧）側のみの場合は、左側プレゼンターの実幅からボタン位置を算出する
                // （スプリッターで左右幅が変わっても正しい位置に表示するため）
                var right = 28.0;
                if (!chunk.Combined && chunk.IsOldSide)
                {
                    var left = this.FindDescendantOfType<SingleSideTextDiffPresenter>()?.Bounds.Width ?? 0.0;
                    right = Bounds.Width - left + 16;
                }

                Popup.Margin = new Thickness(0, top, right, 0);
                Popup.IsVisible = true;
                BtnStageChunk.HotKey = KeyGesture.Parse($"{syscmd}+S");
                BtnUnstageChunk.HotKey = KeyGesture.Parse($"{syscmd}+U");
                BtnDiscardChunk.HotKey = KeyGesture.Parse($"{syscmd}+D");
            }
            else
            {
                Popup.IsVisible = false;
                BtnStageChunk.HotKey = null;
                BtnUnstageChunk.HotKey = null;
                BtnDiscardChunk.HotKey = null;
            }
        }
    }

    /// <summary>
    /// PointerExitedイベントのハンドラ。
    /// </summary>
    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);

        if (DataContext is ViewModels.TextDiffContext ctx)
            ctx.SelectedChunk = null;
    }

    /// <summary>
    /// DataContext 変更時に「指定行へ移動」バーを閉じる。
    /// </summary>
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        GotoLineBar?.Close();
    }

    /// <summary>
    /// 「指定行へ移動」バーを開閉する（上流 8e20b646）。
    /// </summary>
    public void ShowGotoLine()
    {
        if (GotoLineBar.IsVisible)
        {
            GotoLineBar.Close();
            return;
        }

        var presenter = FindNewSidePresenter();
        if (presenter is null)
            return;

        var max = presenter.GetMaxNewLineNumber();
        if (max <= 0)
            return;

        GotoLineBar.Open(max);
    }

    private ThemedTextDiffPresenter FindNewSidePresenter()
    {
        // 統合表示は単一プレゼンター、左右並びは IsOld == false 側を使う
        if (this.FindDescendantOfType<CombinedTextDiffPresenter>() is { } combined)
            return combined;

        foreach (var v in this.GetVisualDescendants())
        {
            if (v is SingleSideTextDiffPresenter { IsOld: false } p)
                return p;
        }
        return null;
    }

    private void OnGotoLinePreview(object sender, int line)
    {
        FindNewSidePresenter()?.GotoNewLine(line);
    }

    private void OnGotoLineClosed(object sender, EventArgs e)
    {
        GotoLineBar.Close();
        FindNewSidePresenter()?.TextArea.Focus();
    }

    /// <summary>
    /// StageChunkイベントのハンドラ。
    /// </summary>
    private async void OnStageChunk(object _1, RoutedEventArgs _2)
    {
        if (DataContext is not ViewModels.TextDiffContext { SelectedChunk: { } chunk, Data: { } diff, Option: { IsUnstaged: true, WorkingCopyChange: { } change } } vm)
            return;

        var selection = diff.MakeSelection(chunk.StartIdx + 1, chunk.EndIdx + 1, chunk.Combined, chunk.IsOldSide);
        if (!selection.HasChanges)
            return;

        var repoView = this.FindAncestorOfType<Repository>();
        if (repoView?.DataContext is not ViewModels.Repository repo)
            return;

        // LockWatcher はコマンド実行中だけ保持。MarkWorkingCopyDirtyManually はロック解除後に呼ぶ
        // （Discard.cs パターン準拠）。TempFileScope で例外時のリークを防ぐ（async void なので特に重要）。
        using var temp = new TempFileScope();
        if (change.WorkTree == Models.ChangeState.Untracked)
        {
            diff.GenerateNewPatchFromSelection(change.Path, null, selection, false, temp.Path);
        }
        else if (chunk.Combined)
        {
            var treeGuid = await new Commands.QueryStagedFileBlobGuid(repo.FullPath, change.Path).GetResultAsync();
            diff.GeneratePatchFromSelection(change.Path, treeGuid, selection, false, temp.Path);
        }
        else
        {
            var treeGuid = await new Commands.QueryStagedFileBlobGuid(repo.FullPath, change.Path).GetResultAsync();
            diff.GeneratePatchFromSelectionSingleSide(change.Path, treeGuid, selection, false, chunk.IsOldSide, temp.Path);
        }

        using (repo.LockWatcher())
            await new Commands.Apply(repo.FullPath, temp.Path, true, "nowarn", "--cache --index").ExecAsync();

        vm.BlockNavigation.UpdateByChunk(chunk);
        repo.MarkWorkingCopyDirtyManually();
    }

    /// <summary>
    /// UnstageChunkイベントのハンドラ。
    /// </summary>
    private async void OnUnstageChunk(object _1, RoutedEventArgs _2)
    {
        if (DataContext is not ViewModels.TextDiffContext { SelectedChunk: { } chunk, Data: { } diff, Option: { IsUnstaged: false, WorkingCopyChange: { } change } } vm)
            return;

        var selection = diff.MakeSelection(chunk.StartIdx + 1, chunk.EndIdx + 1, chunk.Combined, chunk.IsOldSide);
        if (!selection.HasChanges)
            return;

        var repoView = this.FindAncestorOfType<Repository>();
        if (repoView?.DataContext is not ViewModels.Repository repo)
            return;

        // LockWatcher はコマンド実行中だけ保持。MarkWorkingCopyDirtyManually はロック解除後に呼ぶ
        // （Discard.cs パターン準拠）。TempFileScope で例外時のリークを防ぐ。
        var treeGuid = await new Commands.QueryStagedFileBlobGuid(repo.FullPath, change.Path).GetResultAsync();
        using var temp = new TempFileScope();
        if (change.Index == Models.ChangeState.Added)
            diff.GenerateNewPatchFromSelection(change.Path, treeGuid, selection, true, temp.Path);
        else if (chunk.Combined)
            diff.GeneratePatchFromSelection(change.Path, treeGuid, selection, true, temp.Path);
        else
            diff.GeneratePatchFromSelectionSingleSide(change.Path, treeGuid, selection, true, chunk.IsOldSide, temp.Path);

        using (repo.LockWatcher())
            await new Commands.Apply(repo.FullPath, temp.Path, true, "nowarn", "--cache --index --reverse").ExecAsync();

        vm.BlockNavigation.UpdateByChunk(chunk);
        repo.MarkWorkingCopyDirtyManually();
    }

    /// <summary>
    /// DiscardChunkイベントのハンドラ。
    /// </summary>
    private async void OnDiscardChunk(object _1, RoutedEventArgs _2)
    {
        if (DataContext is not ViewModels.TextDiffContext { SelectedChunk: { } chunk, Data: { } diff, Option: { IsUnstaged: true, WorkingCopyChange: { } change } } vm)
            return;

        var selection = diff.MakeSelection(chunk.StartIdx + 1, chunk.EndIdx + 1, chunk.Combined, chunk.IsOldSide);
        if (!selection.HasChanges)
            return;

        var repoView = this.FindAncestorOfType<Repository>();
        if (repoView?.DataContext is not ViewModels.Repository repo)
            return;

        // LockWatcher はコマンド実行中だけ保持。MarkWorkingCopyDirtyManually はロック解除後に呼ぶ
        // （Discard.cs パターン準拠）。TempFileScope で例外時のリークを防ぐ。
        using var temp = new TempFileScope();
        if (change.WorkTree == Models.ChangeState.Untracked)
        {
            diff.GenerateNewPatchFromSelection(change.Path, null, selection, true, temp.Path);
        }
        else if (chunk.Combined)
        {
            var treeGuid = await new Commands.QueryStagedFileBlobGuid(repo.FullPath, change.Path).GetResultAsync();
            diff.GeneratePatchFromSelection(change.Path, treeGuid, selection, true, temp.Path);
        }
        else
        {
            var treeGuid = await new Commands.QueryStagedFileBlobGuid(repo.FullPath, change.Path).GetResultAsync();
            diff.GeneratePatchFromSelectionSingleSide(change.Path, treeGuid, selection, true, chunk.IsOldSide, temp.Path);
        }

        using (repo.LockWatcher())
            await new Commands.Apply(repo.FullPath, temp.Path, true, "nowarn", "--reverse").ExecAsync();

        vm.BlockNavigation.UpdateByChunk(chunk);
        repo.MarkWorkingCopyDirtyManually();
    }
}
