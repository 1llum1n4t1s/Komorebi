// nullable 移行未実施。1 ファイルずつ null 注釈を入れてこの 2 行を削除していく。
#nullable disable warnings
using System;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Komorebi.Views;

/// <summary>
/// RepositoryTreeNodeToggleButtonクラス。
/// </summary>
public class RepositoryTreeNodeToggleButton : ToggleButton
{
    protected override Type StyleKeyOverride => typeof(ToggleButton);

    /// <summary>
    /// ポインターが押された際のイベント処理。
    /// </summary>
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed &&
            DataContext is ViewModels.RepositoryNode { IsRepository: false } node)
            ViewModels.Welcome.Instance.ToggleNodeIsExpanded(node);

        e.Handled = true;
    }
}

/// <summary>
/// RepositoryListBoxクラス。
/// upstream fbe82dbf: 親 ListBoxEx が Enter/Space を自前消化しないように継承元を差し替え、
/// 下記 OnKeyDown 内の Enter ハンドラーが上位 (Repository.Open) に確実に届くようにする。
/// </summary>
public class RepositoryListBox : ListBoxEx
{
    // StyleKeyOverride は親 ListBoxEx で typeof(ListBox) を返しており、ここで再宣言する必要はない
    // (で重複削除)

    /// <summary>
    /// キーが押された際のイベント処理。
    /// </summary>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (SelectedItem is ViewModels.RepositoryNode node && e.KeyModifiers == KeyModifiers.None)
        {
            if (e.Key == Key.Left)
            {
                if (!node.IsRepository && node.IsExpanded)
                    ViewModels.Welcome.Instance.ToggleNodeIsExpanded(node);
                else
                {
                    for (var i = Items.IndexOf(node) - 1; i >= 0; i--)
                    {
                        if (Items[i] is ViewModels.RepositoryNode parent && parent.Depth < node.Depth)
                        {
                            SelectNode(parent);
                            break;
                        }
                    }
                }
                e.Handled = true;
            }
            else if (e.Key == Key.Right && node.SubNodes.Count > 0)
            {
                if (!node.IsExpanded)
                    ViewModels.Welcome.Instance.ToggleNodeIsExpanded(node);
                else
                    SelectNode(node.SubNodes[0]);
                e.Handled = true;
            }
            else if (e.Key is Key.Delete or Key.Back)
            {
                node.Delete();
                e.Handled = true;
            }
            else if (node.IsRepository)
            {
                if (e.Key == Key.Enter)
                {
                    node.Open();
                    e.Handled = true;
                }
            }
            else if ((node.IsExpanded && e.Key == Key.Left) || (!node.IsExpanded && e.Key == Key.Right) || e.Key == Key.Enter)
            {
                ViewModels.Welcome.Instance.ToggleNodeIsExpanded(node);
                e.Handled = true;
            }
        }

        if (!e.Handled)
            base.OnKeyDown(e);
    }
    private void SelectNode(ViewModels.RepositoryNode node)
    {
        SelectedItem = node;
        ScrollIntoView(node);
        ContainerFromItem(node)?.Focus();
    }

}

/// <summary>
/// ウェルカム画面（リポジトリ一覧・クローン）のコードビハインド。
/// </summary>
public partial class Welcome : UserControl
{
    /// <summary>
    /// コンストラクタ。コンポーネントを初期化する。
    /// </summary>
    public Welcome()
    {
        InitializeComponent();
    }

    /// <summary>
    /// コントロールが読み込まれた際の処理。
    /// </summary>
    protected override async void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        SearchBox.Focus(NavigationMethod.Directional);

        // 上流 b6850426: 設定で無効なら状態確認をしない（手動更新はコンテキストメニューから）。
        // 画面を離れたら確認を中断する既存動作を保つため、VM 側の中断トークンと連結する。
        _cancellation.Dispose();
        _cancellation = CancellationTokenSource.CreateLinkedTokenSource(ViewModels.Welcome.Instance.StatusCheckCancellationToken);
        if (!ViewModels.Preferences.Instance.CheckRepositoryStatusOnWelcome)
            return;

        await ViewModels.Welcome.Instance.UpdateStatusAsync(false, _cancellation.Token);
    }

    /// <summary>
    /// コントロールがアンロードされた際の処理。
    /// </summary>
    protected override void OnUnloaded(RoutedEventArgs e)
    {
        _cancellation.Cancel();
        _cancellation.Dispose();
        base.OnUnloaded(e);
    }

    /// <summary>
    /// キーが押された際のイベント処理。
    /// </summary>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        if (!e.Handled)
        {
            if (e.Key == Key.Down && ViewModels.Welcome.Instance.Rows.Count > 0)
            {
                TreeContainer.SelectedIndex = 0;
                TreeContainer.Focus(NavigationMethod.Directional);
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                ViewModels.Welcome.Instance.ClearSearchFilter();
                e.Handled = true;
            }
        }
    }

    /// <summary>
    /// TreeNodeContextRequestedイベントのハンドラ。
    /// </summary>
    private void OnTreeNodeContextRequested(object sender, ContextRequestedEventArgs ev)
    {
        if (sender is Grid { DataContext: ViewModels.RepositoryNode node } grid)
        {
            var menu = new ContextMenu();

            // 上流 b6850426: 状態確認を無効にしていても、選んだノードだけ手動で更新できる。
            var refreshStatus = new MenuItem();
            refreshStatus.Header = App.Text("Welcome.RefreshStatus");
            refreshStatus.Icon = App.CreateMenuIcon("Icons.Loading");
            refreshStatus.Click += async (_, e) =>
            {
                e.Handled = true;
                await node.UpdateStatusAsync(true, null);
            };

            if (!node.IsRepository && node.SubNodes.Count > 0)
            {
                var openAll = new MenuItem();
                openAll.Header = App.Text("Welcome.OpenAllInNode");
                openAll.Icon = App.CreateMenuIcon("Icons.Folder.Open");
                openAll.Click += (_, e) =>
                {
                    node.Open();
                    e.Handled = true;
                };

                menu.Items.Add(openAll);
                menu.Items.Add(refreshStatus);
                menu.Items.Add(new MenuItem() { Header = "-" });
            }

            if (node.IsRepository)
            {
                var open = new MenuItem();
                open.Header = App.Text("Welcome.OpenOrInit");
                open.Icon = App.CreateMenuIcon("Icons.Folder.Open");
                open.Click += (_, e) =>
                {
                    node.Open();
                    e.Handled = true;
                };

                menu.Items.Add(open);
                menu.Items.Add(refreshStatus);
                menu.Items.Add(new MenuItem() { Header = "-" });

                if (!node.IsInvalid)
                {
                    var explore = new MenuItem();
                    explore.Header = App.Text("Repository.Explore");
                    explore.Icon = App.CreateMenuIcon("Icons.Explore");
                    explore.Click += (_, e) =>
                    {
                        node.OpenInFileManager();
                        e.Handled = true;
                    };

                    var terminal = new MenuItem();
                    terminal.Header = App.Text("Repository.Terminal");
                    terminal.Icon = App.CreateMenuIcon("Icons.Terminal");
                    terminal.Click += (_, e) =>
                    {
                        node.OpenTerminal();
                        e.Handled = true;
                    };

                    menu.Items.Add(explore);
                    menu.Items.Add(terminal);
                    menu.Items.Add(new MenuItem() { Header = "-" });
                }
            }
            else
            {
                var addSubFolder = new MenuItem();
                addSubFolder.Header = App.Text("Welcome.AddSubFolder");
                addSubFolder.Icon = App.CreateMenuIcon("Icons.Folder.Add");
                addSubFolder.Click += (_, e) =>
                {
                    node.AddSubFolder();
                    e.Handled = true;
                };
                menu.Items.Add(addSubFolder);
            }

            var edit = new MenuItem();
            edit.Header = App.Text("Welcome.Edit");
            edit.Icon = App.CreateMenuIcon("Icons.Edit");
            edit.Click += (_, e) =>
            {
                node.Edit();
                e.Handled = true;
            };

            var move = new MenuItem();
            move.Header = App.Text("Welcome.Move");
            move.Icon = App.CreateMenuIcon("Icons.MoveTo");
            move.Click += (_, e) =>
            {
                node.Move();
                e.Handled = true;
            };

            var delete = new MenuItem();
            delete.Header = App.Text("Welcome.Delete");
            delete.Icon = App.CreateMenuIcon("Icons.Clear");
            delete.Click += (_, e) =>
            {
                node.Delete();
                e.Handled = true;
            };

            menu.Items.Add(edit);
            menu.Items.Add(move);
            menu.Items.Add(new MenuItem() { Header = "-" });
            menu.Items.Add(delete);

            // 無効リポジトリ（ローカルにパスが存在しないエントリ）が 1 件でもあれば一括削除メニューを末尾に追加する。
            // 空白部の ContextMenu はリストが埋まっていると右クリックできないため、各ノードメニューからも届くようにする。
            var invalidCount = ViewModels.Welcome.CountInvalidNodes(ViewModels.Preferences.Instance.RepositoryNodes);
            if (invalidCount > 0)
            {
                var clearInvalid = new MenuItem();
                clearInvalid.Header = App.Text("Welcome.ClearInvalidNodes");
                clearInvalid.Icon = App.CreateMenuIcon("Icons.Clear");
                clearInvalid.Click += (_, e) =>
                {
                    ViewModels.Welcome.Instance.ClearInvalidNodes();
                    e.Handled = true;
                };

                menu.Items.Add(new MenuItem() { Header = "-" });
                menu.Items.Add(clearInvalid);
            }

            menu.Open(grid);
        }

        ev.Handled = true;
    }

    /// <summary>
    /// PointerPressedTreeNodeイベントのハンドラ。
    /// </summary>
    private void OnPointerPressedTreeNode(object sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(sender as Visual).Properties.IsLeftButtonPressed)
        {
            _pressedTreeNode = true;
            _startDragTreeNode = false;
            _pressedTreeNodePosition = e.GetPosition(sender as Grid);
            _pressedTreeNodeEvent = e;
        }
        else
        {
            _pressedTreeNode = false;
            _startDragTreeNode = false;
            _pressedTreeNodeEvent = null;
        }
    }

    /// <summary>
    /// PointerReleasedOnTreeNodeイベントのハンドラ。
    /// </summary>
    private void OnPointerReleasedOnTreeNode(object _1, PointerReleasedEventArgs _2)
    {
        _pressedTreeNode = false;
        _startDragTreeNode = false;
    }

    /// <summary>
    /// PointerMovedOverTreeNodeイベントのハンドラ。
    /// </summary>
    private async void OnPointerMovedOverTreeNode(object sender, PointerEventArgs e)
    {
        if (_pressedTreeNode && !_startDragTreeNode &&
            sender is Grid { DataContext: ViewModels.RepositoryNode node } grid)
        {
            var delta = e.GetPosition(grid) - _pressedTreeNodePosition;
            var sizeSquired = delta.X * delta.X + delta.Y * delta.Y;
            if (sizeSquired < 64)
                return;

            _startDragTreeNode = true;

            var data = new DataTransfer();
            data.Add(DataTransferItem.Create(_dndRepoNode, node.Id));
            if (_pressedTreeNodeEvent is not null)
                await DragDrop.DoDragDropAsync(_pressedTreeNodeEvent, data, DragDropEffects.Move);
        }
    }

    /// <summary>
    /// TreeViewLostFocusイベントのハンドラ。
    /// </summary>
    private void OnTreeViewLostFocus(object _1, RoutedEventArgs _2)
    {
        _pressedTreeNode = false;
        _startDragTreeNode = false;
        _pressedTreeNodeEvent = null;
    }

    /// <summary>
    /// DragOverTreeViewの処理を行う。
    /// </summary>
    private void DragOverTreeView(object sender, DragEventArgs e)
    {
        if (e.DataTransfer.Contains(DataFormat.File) || e.DataTransfer.Contains(_dndRepoNode))
        {
            e.DragEffects = DragDropEffects.Move;
            e.Handled = true;
        }
        else
        {
            e.DragEffects = DragDropEffects.None;
            e.Handled = true;
        }
    }

    /// <summary>
    /// DropOnTreeViewの処理を行う。
    /// </summary>
    private async void DropOnTreeView(object sender, DragEventArgs e)
    {
        if (e.DataTransfer.TryGetValue(_dndRepoNode) is { Length: > 1 } nodeId)
        {
            var moved = ViewModels.Welcome.Instance.FindNodeById(nodeId);
            ViewModels.Welcome.Instance.MoveNode(moved, null);
            e.Handled = true;
        }
        else if (e.DataTransfer.Contains(DataFormat.File))
        {
            e.Handled = true;

            var items = e.DataTransfer.TryGetFiles() ?? [];
            var refresh = false;

            foreach (var item in items)
            {
                var path = await ViewModels.Welcome.Instance.GetRepositoryRootAsync(item.Path.LocalPath);
                if (!string.IsNullOrEmpty(path))
                {
                    await ViewModels.Welcome.Instance.AddRepositoryAsync(path, null, true, false);
                    refresh = true;
                }
            }

            if (refresh)
                ViewModels.Welcome.Instance.Refresh();
        }

        _pressedTreeNode = false;
        _startDragTreeNode = false;
    }

    /// <summary>
    /// DragOverTreeNodeの処理を行う。
    /// </summary>
    private void DragOverTreeNode(object sender, DragEventArgs e)
    {
        if (e.DataTransfer.Contains(DataFormat.File) || e.DataTransfer.Contains(_dndRepoNode))
        {
            if (sender is not Grid { DataContext: ViewModels.RepositoryNode })
                return;

            e.DragEffects = DragDropEffects.Move;
            e.Handled = true;
        }
    }

    /// <summary>
    /// DropOnTreeNodeの処理を行う。
    /// </summary>
    private async void DropOnTreeNode(object sender, DragEventArgs e)
    {
        if (sender is not Grid grid)
            return;

        if (grid.DataContext is not ViewModels.RepositoryNode to)
        {
            e.Handled = true;
            return;
        }

        if (to.IsRepository)
            to = ViewModels.Welcome.Instance.FindParentGroup(to);

        if (e.DataTransfer.TryGetValue(_dndRepoNode) is { } nodeId)
        {
            e.Handled = true;

            var moved = ViewModels.Welcome.Instance.FindNodeById(nodeId);
            if (to != moved)
                ViewModels.Welcome.Instance.MoveNode(moved, to);
        }
        else if (e.DataTransfer.Contains(DataFormat.File))
        {
            e.Handled = true;

            var items = e.DataTransfer.TryGetFiles() ?? [];
            var refresh = false;

            foreach (var item in items)
            {
                var path = await ViewModels.Welcome.Instance.GetRepositoryRootAsync(item.Path.LocalPath);
                if (!string.IsNullOrEmpty(path))
                {
                    await ViewModels.Welcome.Instance.AddRepositoryAsync(path, to, true, false);
                    refresh = true;
                }
            }

            if (refresh)
                ViewModels.Welcome.Instance.Refresh();
        }

        _pressedTreeNode = false;
        _startDragTreeNode = false;
    }

    /// <summary>
    /// DoubleTappedTreeNodeイベントのハンドラ。
    /// </summary>
    private void OnDoubleTappedTreeNode(object sender, TappedEventArgs e)
    {
        if (sender is Grid { DataContext: ViewModels.RepositoryNode node })
        {
            if (node.IsRepository)
                node.Open();
            else
                ViewModels.Welcome.Instance.ToggleNodeIsExpanded(node);

            e.Handled = true;
        }
    }

    /// <summary>ツリーノードがポインター押下中かどうか。</summary>
    private bool _pressedTreeNode = false;
    /// <summary>ツリーノードのポインター押下位置。</summary>
    private Point _pressedTreeNodePosition = new Point();
    /// <summary>ツリーノードが押下された時の PointerPressedEventArgs。DragDrop に渡すために保存する。</summary>
    private PointerPressedEventArgs _pressedTreeNodeEvent = null;
    /// <summary>ドラッグ操作が開始されたかどうか。</summary>
    private bool _startDragTreeNode = false;
    /// <summary>リポジトリノードのドラッグ＆ドロップ用データフォーマット。</summary>
    private readonly DataFormat<string> _dndRepoNode = DataFormat.CreateStringApplicationFormat("komorebi-dnd-repo-node");
    /// <summary>非同期処理のキャンセル用トークンソース。</summary>
    private CancellationTokenSource _cancellation = new CancellationTokenSource();
}
