// nullable 移行未実施。1 ファイルずつ null 注釈を入れてこの 2 行を削除していく。
#nullable disable warnings
using System;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

using AvaloniaEdit;
using AvaloniaEdit.Document;
using AvaloniaEdit.Editing;
using AvaloniaEdit.Rendering;
using AvaloniaEdit.TextMate;

namespace Komorebi.Views;

/// <summary>
/// RevisionTextFileViewクラス。
/// </summary>
public class RevisionTextFileView : TextEditor
{
    public static readonly StyledProperty<int> TabWidthProperty =
        AvaloniaProperty.Register<RevisionTextFileView, int>(nameof(TabWidth), 4);

    public int TabWidth
    {
        get => GetValue(TabWidthProperty);
        set => SetValue(TabWidthProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(TextEditor);

    /// <summary>
    /// コンストラクタ。コンポーネントを初期化する。
    /// </summary>
    public RevisionTextFileView() : base(new TextArea(), new TextDocument())
    {
        IsReadOnly = true;
        ShowLineNumbers = true;
        WordWrap = false;

        Options.IndentationSize = TabWidth;
        Options.EnableHyperlinks = false;
        Options.EnableEmailHyperlinks = false;

        HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto;

        TextArea.LeftMargins[0].Margin = new Thickness(8, 0);
        TextArea.TextView.Margin = new Thickness(4, 0);
        TextArea.TextView.BackgroundRenderers.Add(new LineFlashRenderer(this, () => _flashLine));
    }

    /// <summary>
    /// コントロールが読み込まれた際の処理。
    /// </summary>
    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);

        TextArea.TextView.ContextRequested += OnTextViewContextRequested;
        _textMate ??= Models.TextMateHelper.CreateForEditor(this);
        if (DataContext is Models.RevisionTextFile file)
            Models.TextMateHelper.SetGrammarByFileName(_textMate, file.FileName);
    }

    /// <summary>
    /// コントロールがアンロードされた際の処理。
    /// </summary>
    protected override void OnUnloaded(RoutedEventArgs e)
    {
        base.OnUnloaded(e);

        TextArea.TextView.ContextRequested -= OnTextViewContextRequested;

        if (_textMate is not null)
        {
            _textMate.Dispose();
            _textMate = null;
        }

    }

    /// <summary>
    /// データコンテキストが変更された際の処理。
    /// </summary>
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        if (DataContext is Models.RevisionTextFile source)
        {
            Text = source.Content;
            Models.TextMateHelper.SetGrammarByFileName(_textMate, source.FileName);
            ScrollToHome();
        }
        else
        {
            Text = string.Empty;
        }
    }

    /// <summary>
    /// プロパティが変更された際の処理。
    /// </summary>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == TabWidthProperty)
            Options.IndentationSize = TabWidth;
        else if (change.Property.Name == nameof(ActualThemeVariant) && change.NewValue != null)
            Models.TextMateHelper.SetThemeByApp(_textMate);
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
    /// TextViewContextRequestedイベントのハンドラ。
    /// </summary>
    private void OnTextViewContextRequested(object sender, ContextRequestedEventArgs e)
    {
        var selected = SelectedText;
        if (string.IsNullOrEmpty(selected))
            return;

        var copy = new MenuItem() { Header = App.Text("Copy") };
        copy.Click += async (_, ev) =>
        {
            await App.CopyTextAsync(selected);
            ev.Handled = true;
        };

        if (this.FindResource("Icons.Copy") is Geometry geo)
        {
            copy.Icon = new Avalonia.Controls.Shapes.Path()
            {
                Width = 10,
                Height = 10,
                Stretch = Stretch.Uniform,
                Data = geo,
            };
        }

        var menu = new ContextMenu();
        menu.Items.Add(copy);
        menu.Open(TextArea.TextView);

        e.Handled = true;
    }

    /// <summary>ハイライト中の文書行（無効時は -1）。</summary>
    private int _flashLine = -1;

    /// <summary>ハイライトを消す時刻（TickCount64）。</summary>
    private long _flashUntil;

    private TextMate.Installation _textMate = null;
}

/// <summary>
/// リビジョンのファイル内容ビューアのコードビハインド。
/// </summary>
public partial class RevisionFileContentViewer : UserControl
{
    /// <summary>
    /// コンストラクタ。コンポーネントを初期化する。
    /// </summary>
    public RevisionFileContentViewer()
    {
        InitializeComponent();
    }

    /// <summary>
    /// DataContext 変更時に「指定行へ移動」バーを閉じる。
    /// </summary>
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        FindGotoLineBar()?.Close();
    }

    /// <summary>
    /// Ctrl+G（macOS は Cmd+G）で「指定行へ移動」バーを開閉する。
    /// </summary>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        var modifier = OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;
        if (e.Key == Key.G && e.KeyModifiers == modifier && ShowGotoLine())
            e.Handled = true;
    }

    private async void OnOpenBinaryFileViewer(object sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: Models.RevisionBinaryFile file })
        {
            await App.ShowDialog(new ViewModels.BinaryFileViewer(file.Repository, file.File, file.Revision), TopLevel.GetTopLevel(this) as Window);
            e.Handled = true;
        }
    }

    private bool ShowGotoLine()
    {
        var bar = FindGotoLineBar();
        var editor = FindEditor();
        if (bar is null || editor?.Document is null)
            return false;

        if (bar.IsVisible)
        {
            bar.Close();
            return true;
        }

        bar.Open(editor.Document.LineCount);
        return true;
    }

    private void OnGotoLinePreview(object sender, int line)
    {
        var editor = FindEditor();
        if (editor is null)
            return;

        editor.TextArea.Caret.Line = line;
        editor.ScrollToLine(line);
        editor.FlashLine(line);
    }

    private void OnGotoLineClosed(object sender, EventArgs e)
    {
        FindGotoLineBar()?.Close();
        FindEditor()?.TextArea.Focus();
    }

    private GotoLineBar FindGotoLineBar() => this.FindDescendantOfType<GotoLineBar>();

    private RevisionTextFileView FindEditor() => this.FindDescendantOfType<RevisionTextFileView>();

}
