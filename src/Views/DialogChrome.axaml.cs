using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.LogicalTree;
using Avalonia.Markup.Xaml;
using Avalonia.Media;

namespace Komorebi.Views;

/// <summary>
/// ダイアログ共通の枠（タイトルバー・本文の面・操作領域・背景）。
/// <see cref="ChromelessWindow"/> の直下に置いて使う。
/// アクリルは Windows のみで、効かない環境では不透明の地色にする。
/// </summary>
public partial class DialogChrome : ContentControl
{
    /// <summary>操作領域（ボタン列）。未指定なら操作領域を表示しない。</summary>
    public static readonly StyledProperty<Control?> ActionsProperty =
        AvaloniaProperty.Register<DialogChrome, Control?>(nameof(Actions));

    private ChromelessWindow? _window;
    private ExperimentalAcrylicBorder? _acrylic;
    private Border? _scrim;
    private IDisposable? _captionBinding;
    private IDisposable? _captionMarginBinding;

    public DialogChrome()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public Control? Actions
    {
        get => GetValue(ActionsProperty);
        set => SetValue(ActionsProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        // 操作領域にもスタイルと DataContext を継承させる
        if (change.Property == ActionsProperty)
        {
            if (change.OldValue is Control oldActions)
                LogicalChildren.Remove(oldActions);
            if (change.NewValue is Control newActions)
                LogicalChildren.Add(newActions);
        }
    }

    protected override void OnAttachedToLogicalTree(LogicalTreeAttachmentEventArgs e)
    {
        base.OnAttachedToLogicalTree(e);

        if (_window is not null || Parent is not ChromelessWindow window)
            return;

        _window = window;

        // macOS はシステムの信号機ボタン、Linux は従来の枠設定をそのまま使う
        if (!OperatingSystem.IsWindows())
            return;

        window.WindowDecorations = WindowDecorations.BorderOnly;
        window.ExtendClientAreaToDecorationsHint = true;
        window.ExtendClientAreaTitleBarHeightHint = 32;
        window.BorderThickness = default;
        window.Background = Brushes.Transparent;
        window.TransparencyLevelHint = [WindowTransparencyLevel.AcrylicBlur];

        window.Opened += (_, _) => UpdateBackground();
        window.Activated += (_, _) => UpdateBackground();
        window.PropertyChanged += (_, args) =>
        {
            // ChromelessWindow は状態変化で枠線を戻すため、打ち消す
            if (args.Property == Window.WindowStateProperty)
                window.BorderThickness = default;
            else if (args.Property == TopLevel.ActualTransparencyLevelProperty)
                UpdateBackground();
        };
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);

        _acrylic = e.NameScope.Find<ExperimentalAcrylicBorder>("PART_Acrylic");
        _scrim = e.NameScope.Find<Border>("PART_Scrim");

        var titleBar = e.NameScope.Find<Grid>("PART_TitleBar")!;
        var caption = e.NameScope.Find<TextBlock>("PART_Caption")!;
        var closeButton = e.NameScope.Find<Button>("PART_CloseButton")!;
        var surface = e.NameScope.Find<Border>("PART_Surface")!;

        e.NameScope.Find<Border>("PART_ActionArea")!.IsVisible = Actions is not null;
        surface.SizeChanged += (_, _) => surface.Clip = new RectangleGeometry(new Rect(surface.Bounds.Size), 14, 14);

        if (_window is not { } window)
            return;

        _captionBinding?.Dispose();
        _captionBinding = caption.Bind(TextBlock.TextProperty, window.GetObservable(Window.TitleProperty));

        if (window.UseSystemWindowFrame)
        {
            titleBar.IsVisible = false;
            surface.Margin = new Thickness(6);
        }

        if (OperatingSystem.IsMacOS())
        {
            closeButton.IsVisible = false;
            _captionMarginBinding?.Dispose();
            _captionMarginBinding = window.GetObservable(ChromelessWindow.LeftCaptionButtonWidthProperty)
                .Subscribe(new CaptionMarginObserver(caption));
        }

        titleBar.PointerPressed += (_, args) =>
        {
            if (args.ClickCount == 1 && args.GetCurrentPoint(window).Properties.IsLeftButtonPressed)
                window.BeginMoveDrag(args);
        };

        closeButton.Click += (_, args) =>
        {
            window.Close();
            args.Handled = true;
        };

        UpdateBackground();
    }

    private void UpdateBackground()
    {
        if (_window is null || _acrylic is null || _scrim is null)
            return;

        var useAcrylic = OperatingSystem.IsWindows() &&
            _window.ActualTransparencyLevel == WindowTransparencyLevel.AcrylicBlur &&
            !Native.Windows.IsAcrylicSuppressed();

        _acrylic.IsVisible = useAcrylic;
        _scrim.Opacity = useAcrylic ? 0.5 : 1;
    }

    private sealed class CaptionMarginObserver(TextBlock caption) : IObserver<double>
    {
        public void OnCompleted() { }

        public void OnError(Exception error) { }

        public void OnNext(double value) => caption.Margin = new Thickness(value, 0, 10, 0);
    }
}
