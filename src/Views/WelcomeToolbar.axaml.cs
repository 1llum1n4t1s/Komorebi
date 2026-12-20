// nullable 移行未実施。1 ファイルずつ null 注釈を入れてこの 2 行を削除していく。
#nullable disable warnings
using System.ComponentModel;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Komorebi.Views;

/// <summary>
/// ウェルカム画面ツールバーのコードビハインド。
/// </summary>
public partial class WelcomeToolbar : UserControl
{
    /// <summary>
    /// コンストラクタ。コンポーネントを初期化する。
    /// </summary>
    public WelcomeToolbar()
    {
        InitializeComponent();
    }

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        UpdateWorkspaceDisplay();

        // Launcher の ActiveWorkspace 変化を自動反映する（旧コードは明示呼出ししかなく workspace 切替が反映されなかった）
        if (App.GetLauncher() is { } launcher)
            launcher.PropertyChanged += OnLauncherPropertyChanged;
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (App.GetLauncher() is { } launcher)
            launcher.PropertyChanged -= OnLauncherPropertyChanged;
    }

    private void OnLauncherPropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ViewModels.Launcher.ActiveWorkspace))
            UpdateWorkspaceDisplay();
    }

    /// <summary>
    /// 起動時のリポジトリ状態確認の有効・無効を切り替える。
    /// </summary>
    private void OnToggleStatusCheckClicked(object sender, RoutedEventArgs e)
    {
        var pref = ViewModels.Preferences.Instance;
        pref.CheckRepositoryStatusOnWelcome = !pref.CheckRepositoryStatusOnWelcome;
        e.Handled = true;
    }

    /// <summary>
    /// ワークスペースセレクターの表示（ドット色・名前）を更新する。
    /// </summary>
    private void UpdateWorkspaceDisplay()
    {
        ToolbarMenus.ApplyWorkspaceDisplay(WorkspaceDot, WorkspaceName);
    }

    /// <summary>
    /// ワークスペース選択メニューを構築して表示する。
    /// </summary>
    private void OpenWorkspaceMenu(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn)
            ToolbarMenus.OpenWorkspaceMenu(btn, PlacementMode.BottomEdgeAlignedRight, UpdateWorkspaceDisplay);

        e.Handled = true;
    }

    /// <summary>
    /// オーバーフローメニュー（···）を表示する。
    /// </summary>
    private void OpenOverflowMenu(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn)
        {
            e.Handled = true;
            return;
        }

        var menu = new ContextMenu
        {
            Placement = PlacementMode.BottomEdgeAlignedRight,
        };

        var prefs = new MenuItem
        {
            Header = App.Text("Preferences"),
            Icon = App.CreateMenuIcon("Icons.Preferences"),
        };
        prefs.Click += (_, ev) =>
        {
            App.OpenPreferencesCommand.Execute(null);
            ev.Handled = true;
        };
        menu.Items.Add(prefs);

        // アプリ全体の項目は Repository のオーバーフローメニューと共通（ToolbarMenus.AddGlobalOverflowMenuItems）
        ToolbarMenus.AddGlobalOverflowMenuItems(menu.Items);

        menu.Open(btn);
        e.Handled = true;
    }
}
