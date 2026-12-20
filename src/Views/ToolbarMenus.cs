// nullable 移行未実施。1 ファイルずつ null 注釈を入れてこの 2 行を削除していく。
#nullable disable warnings
using System;
using System.Windows.Input;

using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;

namespace Komorebi.Views;

/// <summary>
/// ツールバー（WelcomeToolbar / Repository）が共有するメニュー補助（Komorebi 独自）。
/// 以前は App に置いていたが、View 専用の組み立て処理なので Views 側へ移した。
/// </summary>
internal static class ToolbarMenus
{
    /// <summary>
    /// オーバーフローメニュー（···）末尾のアプリ全体の項目を追加する共有ヘルパー。
    /// WelcomeToolbar と Repository の両方で同じ項目・順序・アイコン・区切り線を保つため 1 箇所にまとめた:
    /// データディレクトリ / SSH 鍵ヘルパー / ショートカット / ─ / [更新を確認 / ─] / バージョン情報 / 終了。
    /// 「更新を確認」と直後の区切り線は App.IsCheckForUpdateCommandVisible のときだけ追加する（呼んだ時点で判定する）。
    /// Click では各コマンドを実行して ev.Handled を立てる（SSH 鍵ヘルパーは従来どおり Command 割り当て）。
    /// </summary>
    public static void AddGlobalOverflowMenuItems(ItemCollection items)
    {
        items.Add(CreateCommandMenuItem("OpenAppDataDir", "Icons.Explore", App.OpenAppDataDirCommand));
        items.Add(new MenuItem
        {
            Header = App.Text("SSHKeyHelper"),
            Icon = App.CreateMenuIcon("Icons.Password"),
            Command = App.OpenSSHKeyHelperCommand,
        });
        items.Add(CreateCommandMenuItem("Hotkeys", "Icons.Hotkeys", App.OpenHotkeysCommand));
        items.Add(new MenuItem() { Header = "-" });

        if (App.IsCheckForUpdateCommandVisible)
        {
            items.Add(CreateCommandMenuItem("SelfUpdate", "Icons.SoftwareUpdate", App.CheckForUpdateCommand));
            items.Add(new MenuItem() { Header = "-" });
        }

        items.Add(CreateCommandMenuItem("About", "Icons.Info", App.OpenAboutCommand));
        items.Add(CreateCommandMenuItem("Quit", "Icons.Quit", App.QuitCommand));
    }

    /// <summary>Click でコマンドを実行し ev.Handled を立てるメニュー項目を作る（旧来の各ツールバーの書き方と同じ挙動）。</summary>
    private static MenuItem CreateCommandMenuItem(string textKey, string iconKey, ICommand command)
    {
        var item = new MenuItem
        {
            Header = App.Text(textKey),
            Icon = App.CreateMenuIcon(iconKey),
        };
        item.Click += (_, ev) =>
        {
            command.Execute(null);
            ev.Handled = true;
        };
        return item;
    }

    /// <summary>
    /// ツールバーのワークスペースセレクター（ドット色・名前）を現在のワークスペースで更新する共有ヘルパー。
    /// 各 View の名前付き要素は XAML 読込前に null の場合があるため、null は無視する。
    /// </summary>
    public static void ApplyWorkspaceDisplay(Shape dot, TextBlock name)
    {
        if (App.GetLauncher() is not { } launcher)
            return;

        var ws = launcher.ActiveWorkspace;
        if (dot is not null)
            dot.Fill = ws.Brush;
        if (name is not null)
            name.Text = ws.Name;
    }

    /// <summary>
    /// ワークスペース切替メニューを構築して表示する共有ヘルパー。
    /// Repository.axaml.cs と WelcomeToolbar.axaml.cs から呼び出される。
    /// </summary>
    /// <param name="anchor">メニューを開くボタン</param>
    /// <param name="placement">メニューの配置方向</param>
    /// <param name="onWorkspaceSwitched">ワークスペース切替後のコールバック（表示更新用）</param>
    public static void OpenWorkspaceMenu(Button anchor, PlacementMode placement, Action onWorkspaceSwitched)
    {
        if (App.GetLauncher() is not { } launcher)
            return;

        var pref = ViewModels.Preferences.Instance;
        var menu = new ContextMenu();
        menu.Placement = placement;

        var groupHeader = new TextBlock()
        {
            Text = App.Text("Launcher.Workspaces"),
            FontWeight = FontWeight.Bold,
        };

        var workspaces = new MenuItem();
        workspaces.Header = groupHeader;
        workspaces.IsEnabled = false;
        menu.Items.Add(workspaces);

        for (var i = 0; i < pref.Workspaces.Count; i++)
        {
            var workspace = pref.Workspaces[i];
            var icon = App.CreateMenuIcon(workspace.IsActive ? "Icons.Check" : "Icons.Workspace");
            icon.Fill = workspace.Brush;

            var item = new MenuItem();
            item.Header = workspace.Name;
            item.Icon = icon;
            item.Click += (_, ev) =>
            {
                if (!workspace.IsActive)
                {
                    launcher.CommandPalette = null;
                    launcher.SwitchWorkspace(workspace);
                    onWorkspaceSwitched?.Invoke();
                }
                ev.Handled = true;
            };

            menu.Items.Add(item);
        }

        menu.Items.Add(new MenuItem() { Header = "-" });

        var configure = new MenuItem();
        configure.Header = App.Text("Workspace.Configure");
        configure.Click += async (_, ev) =>
        {
            await App.ShowDialog(new ViewModels.ConfigureWorkspace());
            onWorkspaceSwitched?.Invoke();
            ev.Handled = true;
        };
        menu.Items.Add(configure);
        menu.Open(anchor);
    }
}
