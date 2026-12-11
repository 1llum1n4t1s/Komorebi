// nullable 移行未実施。1 ファイルずつ null 注釈を入れてこの 2 行を削除していく。
#nullable disable warnings
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Text;

using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;

namespace Komorebi.Views;

/// <summary>
/// HistoriesLayoutクラス。
/// </summary>
public class HistoriesLayout : Grid
{
    /// <summary>
    /// 水平レイアウトを使用するかどうかのスタイルプロパティ。
    /// </summary>
    public static readonly StyledProperty<bool> UseHorizontalProperty =
        AvaloniaProperty.Register<HistoriesLayout, bool>(nameof(UseHorizontal));

    /// <summary>
    /// 水平レイアウトを使用するかどうかを取得・設定する。
    /// </summary>
    public bool UseHorizontal
    {
        get => GetValue(UseHorizontalProperty);
        set => SetValue(UseHorizontalProperty, value);
    }

    /// <summary>
    /// スタイルキーをGridとしてオーバーライドする。
    /// </summary>
    protected override Type StyleKeyOverride => typeof(Grid);

    /// <summary>
    /// プロパティが変更された際の処理。
    /// </summary>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == UseHorizontalProperty && IsLoaded)
            RefreshLayout();
    }

    /// <summary>
    /// ビジュアルツリーにアタッチされた際の処理。
    /// </summary>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        RefreshLayout();
    }

    /// <summary>
    /// 表示を更新する。
    /// </summary>
    private void RefreshLayout()
    {
        if (UseHorizontal)
        {
            if (DataContext is ViewModels.Histories histories)
                histories.IsDetailsPanelExpanded = true;
            var rowSpan = RowDefinitions.Count;
            for (int i = 0; i < Children.Count; i++)
            {
                var child = Children[i];
                child.SetValue(RowProperty, 0);
                child.SetValue(RowSpanProperty, rowSpan);
                child.SetValue(ColumnProperty, i);
                child.SetValue(ColumnSpanProperty, 1);

                if (child is GridSplitter splitter)
                    splitter.BorderThickness = new Thickness(1, 0, 0, 0);
            }
        }
        else
        {
            var colSpan = ColumnDefinitions.Count;
            for (int i = 0; i < Children.Count; i++)
            {
                var child = Children[i];
                child.SetValue(RowProperty, i);
                child.SetValue(RowSpanProperty, 1);
                child.SetValue(ColumnProperty, 0);
                child.SetValue(ColumnSpanProperty, colSpan);

                if (child is GridSplitter splitter)
                    splitter.BorderThickness = new Thickness(0, 1, 0, 0);
            }
        }
    }
}

/// <summary>
/// コミット履歴一覧ビューのコードビハインド。
/// </summary>
public partial class Histories : UserControl
{
    private void OnOpenDetailsStandalone(object sender, RoutedEventArgs e)
    {
        if (DataContext is ViewModels.Histories { DetailContext: ViewModels.CommitDetail detail })
            App.ShowWindow(new CommitDetailStandalone { DataContext = detail.Clone() });
        else if (DataContext is ViewModels.Histories { DetailContext: ViewModels.RevisionCompare compare })
            App.ShowWindow(new RevisionCompareStandalone { DataContext = compare.Clone() });
        e.Handled = true;
    }

    /// <summary>
    /// 現在のブランチを保持するスタイルプロパティ。
    /// </summary>
    public static readonly StyledProperty<Models.Branch> CurrentBranchProperty =
        AvaloniaProperty.Register<Histories, Models.Branch>(nameof(CurrentBranch));

    /// <summary>
    /// 現在のブランチを取得・設定する。
    /// </summary>
    public Models.Branch CurrentBranch
    {
        get => GetValue(CurrentBranchProperty);
        set => SetValue(CurrentBranchProperty, value);
    }

    /// <summary>
    /// bisect状態を保持するスタイルプロパティ。
    /// </summary>
    public static readonly StyledProperty<Models.Bisect> BisectProperty =
        AvaloniaProperty.Register<Histories, Models.Bisect>(nameof(Bisect));

    /// <summary>
    /// bisect状態を取得・設定する。
    /// </summary>
    public Models.Bisect Bisect
    {
        get => GetValue(BisectProperty);
        set => SetValue(BisectProperty, value);
    }

    /// <summary>
    /// 課題トラッカー一覧を保持するスタイルプロパティ。
    /// </summary>
    public static readonly StyledProperty<AvaloniaList<Models.IssueTracker>> IssueTrackersProperty =
        AvaloniaProperty.Register<Histories, AvaloniaList<Models.IssueTracker>>(nameof(IssueTrackers));

    /// <summary>
    /// 課題トラッカー一覧を取得・設定する。
    /// </summary>
    public AvaloniaList<Models.IssueTracker> IssueTrackers
    {
        get => GetValue(IssueTrackersProperty);
        set => SetValue(IssueTrackersProperty, value);
    }

    /// <summary>
    /// 現在のブランチのみをハイライト表示するかどうかのスタイルプロパティ。
    /// </summary>
    public static readonly StyledProperty<bool> OnlyHighlightCurrentBranchProperty =
        AvaloniaProperty.Register<Histories, bool>(nameof(OnlyHighlightCurrentBranch), true);

    /// <summary>
    /// 現在のブランチのみをハイライト表示するかどうかを取得・設定する。
    /// </summary>
    public bool OnlyHighlightCurrentBranch
    {
        get => GetValue(OnlyHighlightCurrentBranchProperty);
        set => SetValue(OnlyHighlightCurrentBranchProperty, value);
    }

    /// <summary>
    /// ナビゲーション識別子を保持するスタイルプロパティ。変更時にスクロール位置を更新する。
    /// </summary>
    public static readonly StyledProperty<long> NavigationIdProperty =
        AvaloniaProperty.Register<Histories, long>(nameof(NavigationId));

    /// <summary>
    /// ナビゲーション識別子を取得・設定する。
    /// </summary>
    public long NavigationId
    {
        get => GetValue(NavigationIdProperty);
        set => SetValue(NavigationIdProperty, value);
    }

    /// <summary>
    /// 先頭へスクロールボタンの表示状態を保持するスタイルプロパティ。
    /// </summary>
    public static readonly StyledProperty<bool> IsScrollToTopVisibleProperty =
        AvaloniaProperty.Register<Histories, bool>(nameof(IsScrollToTopVisible));

    /// <summary>
    /// 先頭へスクロールボタンの表示状態を取得・設定する。
    /// </summary>
    public bool IsScrollToTopVisible
    {
        get => GetValue(IsScrollToTopVisibleProperty);
        set => SetValue(IsScrollToTopVisibleProperty, value);
    }

    /// <summary>
    /// コンストラクタ。コンポーネントを初期化する。
    /// </summary>
    public Histories()
    {
        InitializeComponent();
    }

    /// <summary>
    /// プロパティが変更された際の処理。
    /// </summary>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == NavigationIdProperty)
        {
            if (CommitListContainer is { SelectedItems.Count: 1, IsLoaded: true } dataGrid)
                dataGrid.ScrollIntoView(dataGrid.SelectedItem, null);
        }
    }

    /// <summary>
    /// データコンテキストが変更された際の処理。
    /// リポジトリ切り替え時、著者列の幅を UIStates から復元する (upstream aa9290be)。
    /// </summary>
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        ObserveSelectionOwner();

        if (DataContext is ViewModels.Histories vm && CommitListContainer.Columns.Count > 1)
            CommitListContainer.Columns[1].Width = new DataGridLength(vm.AuthorColumnWidth, DataGridLengthUnitType.Pixel);
    }

    /// <summary>
    /// CommitListLoadedイベントのハンドラ。
    /// </summary>
    private void OnCommitListLoaded(object sender, RoutedEventArgs e)
    {
        _isApplyingSelection = false;
        ObserveSelectionOwner();
        ApplyCommitSelection();
        var dataGrid = CommitListContainer;
        var rowsPresenter = dataGrid.FindDescendantOfType<DataGridRowsPresenter>();
        if (rowsPresenter is { Children: { Count: > 0 } rows })
            CommitGraph.Layout = new(0, dataGrid.Columns[0].ActualWidth - 4, rows[0].Bounds.Height);

        if (dataGrid.SelectedItems.Count == 1)
            dataGrid.ScrollIntoView(dataGrid.SelectedItem, null);

        // 著者列の Gripper リサイズは Avalonia DataGrid 内部で SetCurrentValue を使うため、
        // TwoWay バインディングのソース書き戻しが発生しない。WidthProperty を直接観測して
        // リポジトリの UIStates.AuthorColumnWidth に書き戻すことで永続化を機能させる (upstream aa9290be)。
        if (!_authorColumnWidthSubscribed && dataGrid.Columns.Count > 1)
        {
            dataGrid.Columns[1].PropertyChanged += OnAuthorColumnPropertyChanged;
            _authorColumnWidthSubscribed = true;
        }
    }

    /// <summary>
    /// 著者列の WidthProperty 変更をリポジトリの UIStates へ書き戻すハンドラ。
    /// </summary>
    private void OnAuthorColumnPropertyChanged(object sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != DataGridColumn.WidthProperty || sender is not DataGridColumn column)
            return;

        var width = column.Width;
        // Pixel 単位以外（Auto/Star 等）は永続化対象外。UIStates 側では単純な double のため、
        // ここで UnitType ガードを掛けることで Auto→Pixel 変換等の意図しない書き込みを防ぐ。
        if (width.UnitType != DataGridLengthUnitType.Pixel)
            return;

        if (DataContext is ViewModels.Histories vm && !vm.AuthorColumnWidth.Equals(width.DisplayValue))
            vm.AuthorColumnWidth = width.DisplayValue;
    }

    /// <summary>
    /// GotoParentイベントのハンドラ。
    /// </summary>
    private async void OnGotoParent(object sender, RoutedEventArgs e)
    {
        if (DataContext is not ViewModels.Histories vm)
            return;

        if (!CommitListContainer.IsKeyboardFocusWithin)
            return;

        if (CommitListContainer.SelectedItems is not { Count: 1 } selected)
            return;

        if (selected[0] is not Models.Commit { Parents.Count: > 0 } commit)
            return;

        if (commit.Parents.Count == 1)
        {
            vm.NavigateTo(commit.Parents[0]);
            e.Handled = true;
            return;
        }

        List<Models.Commit> parents = [];
        foreach (var sha in commit.Parents)
        {
            var c = await vm.GetCommitAsync(sha);
            if (c is not null)
                parents.Add(c);
        }

        if (parents.Count == 1)
        {
            vm.NavigateTo(parents[0].SHA);
        }
        else if (parents.Count > 1 && TopLevel.GetTopLevel(this) is Window owner)
        {
            var dialog = new GotoRevisionSelector();
            dialog.RevisionList.ItemsSource = parents;

            var c = await dialog.ShowDialog<Models.Commit>(owner);
            if (c is not null)
                vm.NavigateTo(c.SHA);
        }

        e.Handled = true;
    }

    /// <summary>
    /// GotoChildイベントのハンドラ。
    /// </summary>
    private async void OnGotoChild(object sender, RoutedEventArgs e)
    {
        if (DataContext is not ViewModels.Histories vm)
            return;

        if (!CommitListContainer.IsKeyboardFocusWithin)
            return;

        if (CommitListContainer.SelectedItems is not { Count: 1 } selected)
            return;

        if (selected[0] is not Models.Commit { Parents.Count: > 0 } commit)
            return;

        // パフォーマンス: 以前は O(n×m) で vm.Commits を線形走査しつつ各子の全親と比較していた。
        // 10万コミットのリポジトリでは UI スレッドで数十msブロックし、Alt+↑ 連打でフリーズ。
        // Histories._childrenByParentSha による O(1) 逆引きに切り替え。
        var children = vm.GetChildrenBySha(commit.SHA);

        if (children.Count == 1)
        {
            vm.NavigateTo(children[0].SHA);
        }
        else if (children.Count > 1 && TopLevel.GetTopLevel(this) is Window owner)
        {
            var dialog = new GotoRevisionSelector();
            dialog.RevisionList.ItemsSource = children;

            var c = await dialog.ShowDialog<Models.Commit>(owner);
            if (c is not null)
                vm.NavigateTo(c.SHA);
        }

        e.Handled = true;
    }

    /// <summary>
    /// CommitGraphのLoadedイベントのハンドラ。ロード時にグラフレイアウトを強制更新して
    /// 正しくレンダリングされるようにする。
    /// </summary>
    private void OnCommitGraphLoaded(object sender, RoutedEventArgs e)
    {
        OnCommitListLayoutUpdated(sender, e);
    }

    /// <summary>
    /// CommitListLayoutUpdatedイベントのハンドラ。
    /// </summary>
    private void OnCommitListLayoutUpdated(object _1, EventArgs _2)
    {
        if (!IsLoaded)
            return;

        var dataGrid = CommitListContainer;
        var rowsPresenter = dataGrid.FindDescendantOfType<DataGridRowsPresenter>();
        if (rowsPresenter is null)
            return;

        double rowHeight = dataGrid.RowHeight;
        double startY = 0;
        foreach (var child in rowsPresenter.Children)
        {
            if (child is DataGridRow { IsVisible: true } row)
            {
                rowHeight = row.Bounds.Height;

                if (row.Bounds.Top <= 0 && row.Bounds.Top > -rowHeight)
                {
                    var test = rowHeight * row.Index - row.Bounds.Top;
                    if (startY < test)
                        startY = test;
                }
            }
        }

        SetCurrentValue(IsScrollToTopVisibleProperty, startY >= rowHeight);

        var clipWidth = dataGrid.Columns[0].ActualWidth - 4;
        if (Math.Abs(_lastGraphStartY - startY) > 0.01 ||
            Math.Abs(_lastGraphClipWidth - clipWidth) > 0.01 ||
            Math.Abs(_lastGraphRowHeight - rowHeight) > 0.01)
        {
            _lastGraphStartY = startY;
            _lastGraphClipWidth = clipWidth;
            _lastGraphRowHeight = rowHeight;

            CommitGraph.Layout = new(startY, clipWidth, rowHeight);
        }
    }

    /// <summary>
    /// ScrollToTopPointerPressedイベントのハンドラ。
    /// </summary>
    private void OnScrollToTopPointerPressed(object sender, PointerPressedEventArgs e)
    {
        if (DataContext is ViewModels.Histories histories)
            CommitListContainer.ScrollIntoView(histories.Commits[0], null);
    }

    /// <summary>
    /// CommitListSelectionChangedイベントのハンドラ。
    /// </summary>
    private void OnCommitListSelectionChanged(object _, SelectionChangedEventArgs e)
    {
        if (!_isApplyingSelection && CommitListContainer.IsLoaded &&
            DataContext is ViewModels.Histories { IsUpdatingSelection: false } histories &&
            ReferenceEquals(CommitListContainer.ItemsSource, histories.Commits))
        {
            _isApplyingSelection = true;
            try
            {
                histories.Select(CommitListContainer.SelectedItems);
            }
            finally
            {
                _isApplyingSelection = false;
            }
        }

        e.Handled = true;
    }

    protected override void OnDataContextBeginUpdate()
    {
        _isApplyingSelection = true;
        base.OnDataContextBeginUpdate();
    }

    protected override void OnDataContextEndUpdate()
    {
        base.OnDataContextEndUpdate();
        _isApplyingSelection = false;
        ApplyCommitSelection();
    }

    protected override void OnUnloaded(RoutedEventArgs e)
    {
        _isApplyingSelection = true;
        if (_selectionOwner != null)
            _selectionOwner.PropertyChanged -= OnHistorySelectionChanged;
        _selectionOwner = null;
        base.OnUnloaded(e);
    }

    private void ObserveSelectionOwner()
    {
        if (_selectionOwner != null)
            _selectionOwner.PropertyChanged -= OnHistorySelectionChanged;
        _selectionOwner = DataContext as ViewModels.Histories;
        if (_selectionOwner != null)
            _selectionOwner.PropertyChanged += OnHistorySelectionChanged;
    }

    private void OnHistorySelectionChanged(object sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ViewModels.Histories.SelectedCommits))
            ApplyCommitSelection();
    }

    private void ApplyCommitSelection()
    {
        if (_isApplyingSelection || CommitListContainer is not { IsLoaded: true } grid ||
            DataContext is not ViewModels.Histories { IsUpdatingSelection: false } histories ||
            !ReferenceEquals(grid.ItemsSource, histories.Commits))
            return;

        _isApplyingSelection = true;
        try
        {
            var selection = new List<Models.Commit>(histories.SelectedCommits);
            grid.SelectedItems.Clear();
            foreach (var commit in selection)
                grid.SelectedItems.Add(commit);
            histories.Select(selection);
            if (selection.Count > 0)
                grid.ScrollIntoView(selection[0], null);
        }
        finally
        {
            _isApplyingSelection = false;
        }
    }

    private bool _isApplyingSelection;
    private ViewModels.Histories _selectionOwner;

    /// <summary>
    /// CommitListContextRequestedイベントのハンドラ。
    /// </summary>
    private void OnCommitListContextRequested(object sender, ContextRequestedEventArgs e)
    {
        if (e.Source is Control { DataContext: Models.Commit })
        {
            var repoView = this.FindAncestorOfType<Repository>();
            if (repoView is not { DataContext: ViewModels.Repository repo })
                return;

            var selected = CommitListContainer.SelectedItems;
            if (selected is not { Count: > 0 })
                return;

            List<Models.Commit> commits = [];
            for (var i = selected.Count - 1; i >= 0; i--)
            {
                if (selected[i] is Models.Commit c)
                    commits.Add(c);
            }

            if (selected.Count > 1)
            {
                var menu = CreateContextMenuForMultipleCommits(repo, commits);
                menu.Open(CommitListContainer);
            }
            else if (selected.Count == 1)
            {
                var menu = CreateContextMenuForSingleCommit(repo, commits[0]);
                menu.Open(CommitListContainer);
            }
        }
        else if (e.Source is Control elem)
        {
            var headersPresenter = CommitListContainer.FindDescendantOfType<DataGridColumnHeadersPresenter>();
            if (!headersPresenter.IsVisualAncestorOf(elem))
                return;

            if (DataContext is not ViewModels.Histories vm)
                return;

            var columnsHeader = new MenuItem();
            columnsHeader.Header = new TextBlock() { Text = App.Text("Histories.ShowColumns"), FontWeight = FontWeight.Bold };
            columnsHeader.IsEnabled = false;

            var authorColumn = new MenuItem();
            authorColumn.Header = App.Text("Histories.Header.Author");
            if (vm.IsAuthorColumnVisible)
                authorColumn.Icon = App.CreateMenuIcon("Icons.Check");
            authorColumn.Click += (_, ev) =>
            {
                vm.IsAuthorColumnVisible = !vm.IsAuthorColumnVisible;
                ev.Handled = true;
            };

            var shaColumn = new MenuItem();
            shaColumn.Header = App.Text("Histories.Header.SHA");
            if (vm.IsSHAColumnVisible)
                shaColumn.Icon = App.CreateMenuIcon("Icons.Check");
            shaColumn.Click += (_, ev) =>
            {
                vm.IsSHAColumnVisible = !vm.IsSHAColumnVisible;
                ev.Handled = true;
            };

            var authorTimeColumn = new MenuItem();
            authorTimeColumn.Header = App.Text("Histories.Header.AuthorTime");
            if (vm.IsAuthorTimeColumnVisible)
                authorTimeColumn.Icon = App.CreateMenuIcon("Icons.Check");
            authorTimeColumn.Click += (_, ev) =>
            {
                vm.IsAuthorTimeColumnVisible = !vm.IsAuthorTimeColumnVisible;
                ev.Handled = true;
            };

            var commitTimeColumn = new MenuItem();
            commitTimeColumn.Header = App.Text("Histories.Header.CommitTime");
            if (vm.IsCommitTimeColumnVisible)
                commitTimeColumn.Icon = App.CreateMenuIcon("Icons.Check");
            commitTimeColumn.Click += (_, ev) =>
            {
                vm.IsCommitTimeColumnVisible = !vm.IsCommitTimeColumnVisible;
                ev.Handled = true;
            };

            var menu = new ContextMenu();
            menu.Items.Add(columnsHeader);
            menu.Items.Add(authorColumn);
            menu.Items.Add(shaColumn);
            menu.Items.Add(authorTimeColumn);
            menu.Items.Add(commitTimeColumn);
            menu.Open(CommitListContainer);
        }

        e.Handled = true;
    }

    /// <summary>
    /// CommitListKeyDownイベントのハンドラ。
    /// </summary>
    private async void OnCommitListKeyDown(object sender, KeyEventArgs e)
    {
        if (!e.KeyModifiers.HasFlag(OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control))
            return;

        if (sender is DataGrid { SelectedItems: { Count: > 0 } selected })
        {
            if (e.Key == Key.C)
            {
                var builder = new StringBuilder();
                foreach (var item in selected)
                {
                    if (item is Models.Commit commit)
                        builder.Append(commit.SHA.AsSpan(0, 10)).Append(" - ").AppendLine(commit.Subject);
                }

                await App.CopyTextAsync(builder.ToString());
                e.Handled = true;
                return;
            }


        }
    }

    /// <summary>
    /// CommitListDoubleTappedイベントのハンドラ。
    /// </summary>
    private async void OnCommitListDoubleTapped(object sender, TappedEventArgs e)
    {
        e.Handled = true;

        if (DataContext is ViewModels.Histories histories &&
            CommitListContainer.SelectedItems is { Count: 1 } &&
            sender is DataGrid grid &&
            e.Source is Control { DataContext: Models.Commit c })
        {
            if (histories.Bisect is not null)
            {
                histories.CheckoutCommitDetached(c);
                return;
            }

            if (e.Source is CommitRefsPresenter crp)
            {
                var decorator = crp.DecoratorAt(e.GetPosition(crp));
                var succ = await histories.CheckoutBranchByDecoratorAsync(decorator);
                if (succ)
                    return;
            }

            await histories.CheckoutBranchByCommitAsync(c);
        }
    }

    /// <summary>
    /// CreateContextMenuForMultipleCommitsの処理を行う。
    /// </summary>
    private ContextMenu CreateContextMenuForMultipleCommits(ViewModels.Repository repo, List<Models.Commit> selected)
    {
        var canCherryPick = true;
        var canMerge = true;

        foreach (var c in selected)
        {
            if (c.IsMerged)
            {
                canMerge = false;
                canCherryPick = false;
            }
            else if (c.Parents.Count > 1)
            {
                canCherryPick = false;
            }
        }

        var menu = new ContextMenu();

        if (!repo.IsBare)
        {
            if (canCherryPick)
            {
                var cherryPick = new MenuItem();
                cherryPick.Header = App.Text("CommitCM.CherryPickMultiple");
                cherryPick.Icon = App.CreateMenuIcon("Icons.CherryPick");
                cherryPick.Click += (_, e) =>
                {
                    if (repo.CanCreatePopup())
                        repo.ShowPopup(new ViewModels.CherryPick(repo, selected));
                    e.Handled = true;
                };
                menu.Items.Add(cherryPick);
            }

            if (canMerge)
            {
                var merge = new MenuItem();
                merge.Header = App.Text("CommitCM.MergeMultiple");
                merge.Icon = App.CreateMenuIcon("Icons.Merge");
                merge.Click += (_, e) =>
                {
                    if (repo.CanCreatePopup())
                        repo.ShowPopup(new ViewModels.MergeMultiple(repo, selected));
                    e.Handled = true;
                };
                menu.Items.Add(merge);
            }

            if (canCherryPick || canMerge)
                menu.Items.Add(new MenuItem() { Header = "-" });
        }

        var saveToPatch = new MenuItem();
        saveToPatch.Icon = App.CreateMenuIcon("Icons.Save");
        saveToPatch.Header = App.Text("CommitCM.SaveAsPatch");
        saveToPatch.Click += async (_, e) =>
        {
            var storageProvider = TopLevel.GetTopLevel(this)?.StorageProvider;
            if (storageProvider is null)
                return;

            var options = new FolderPickerOpenOptions() { AllowMultiple = false };
            try
            {
                var picker = await storageProvider.OpenFolderPickerAsync(options);
                if (picker.Count == 1)
                {
                    var folder = picker[0];
                    var folderPath = folder is { Path: { IsAbsoluteUri: true } path } ? path.LocalPath : folder.Path.ToString();
                    var succ = false;
                    for (var i = 0; i < selected.Count; i++)
                    {
                        succ = await repo.SaveCommitAsPatchAsync(selected[i], folderPath, i);
                        if (!succ)
                            break;
                    }

                    if (succ)
                        App.SendNotification(repo.FullPath, App.Text("SaveAsPatchSuccess"));
                }
            }
            catch (Exception exception)
            {
                App.RaiseException(repo.FullPath, App.Text("Error.FailedToSaveAsPatch", exception.Message));
            }

            e.Handled = true;
        };
        menu.Items.Add(saveToPatch);
        menu.Items.Add(new MenuItem() { Header = "-" });

        var copyInfos = new MenuItem();
        copyInfos.Header = App.Text("CommitCM.CopySHA") + " - " + App.Text("CommitCM.CopySubject");
        copyInfos.Tag = OperatingSystem.IsMacOS() ? "⌘+C" : "Ctrl+C";
        copyInfos.Click += async (_, e) =>
        {
            var builder = new StringBuilder();
            foreach (var c in selected)
                builder.Append(c.SHA.AsSpan(0, 10)).Append(" - ").AppendLine(c.Subject);

            await App.CopyTextAsync(builder.ToString());
            e.Handled = true;
        };

        var copyShas = new MenuItem();
        copyShas.Header = App.Text("CommitCM.CopySHA");
        copyShas.Icon = App.CreateMenuIcon("Icons.Hash");
        copyShas.Click += async (_, e) =>
        {
            var builder = new StringBuilder();
            foreach (var c in selected)
                builder.AppendLine(c.SHA);

            await App.CopyTextAsync(builder.ToString());
            e.Handled = true;
        };

        var copySubjects = new MenuItem();
        copySubjects.Header = App.Text("CommitCM.CopySubject");
        copySubjects.Icon = App.CreateMenuIcon("Icons.Subject");
        copySubjects.Click += async (_, e) =>
        {
            var builder = new StringBuilder();
            foreach (var c in selected)
                builder.AppendLine(c.Subject);

            await App.CopyTextAsync(builder.ToString());
            e.Handled = true;
        };

        var copyMessage = new MenuItem();
        copyMessage.Header = App.Text("CommitCM.CopyCommitMessage");
        copyMessage.Icon = App.CreateMenuIcon("Icons.Message");
        copyMessage.Click += async (_, e) =>
        {
            if (DataContext is not ViewModels.Histories vm)
                return;
            List<string> messages = [];
            foreach (var c in selected)
            {
                var message = await vm.GetCommitFullMessageAsync(c);
                messages.Add(message);
            }

            await App.CopyTextAsync(string.Join("\n-----\n", messages));
            e.Handled = true;
        };

        var copy = new MenuItem();
        copy.Header = App.Text("Copy");
        copy.Icon = App.CreateMenuIcon("Icons.Copy");
        copy.Items.Add(copyInfos);
        copy.Items.Add(new MenuItem() { Header = "-" });
        copy.Items.Add(copyShas);
        copy.Items.Add(copySubjects);
        copy.Items.Add(copyMessage);
        menu.Items.Add(copy);
        return menu;
    }

    /// <summary>
    /// CreateContextMenuForSingleCommitの処理を行う。
    /// </summary>
    private ContextMenu CreateContextMenuForSingleCommit(ViewModels.Repository repo, Models.Commit commit)
    {
        var current = repo.CurrentBranch;
        if (current is null || DataContext is not ViewModels.Histories vm)
            return null;

        var menu = new ContextMenu();
        List<Models.Tag> tags = [];
        var isHead = commit.IsCurrentHead;

        if (commit.HasDecorators)
        {
            foreach (var d in commit.Decorators)
            {
                switch (d.Type)
                {
                    case Models.DecoratorType.CurrentBranchHead:
                        FillCurrentBranchMenu(menu, repo, current);
                        break;
                    case Models.DecoratorType.LocalBranchHead:
                        // パフォーマンス: O(n) の List.Find を Repository の O(1) 辞書ルックアップに置き換え。
                        // 1000 ブランチのリポジトリで、デコレータ1個あたり 1000 回の比較が 1 回の辞書参照に。
                        var lb = repo.FindLocalBranchByName(d.Name);
                        FillOtherLocalBranchMenu(menu, repo, lb, current, commit.IsMerged);
                        break;
                    case Models.DecoratorType.RemoteBranchHead:
                        // FindBranchByFriendlyName は Local も返しうるため、IsLocal でない方を取る
                        var rbCandidate = repo.FindBranchByFriendlyName(d.Name);
                        var rb = rbCandidate is { IsLocal: false } ? rbCandidate : null;
                        FillRemoteBranchMenu(menu, repo, rb, current, commit.IsMerged);
                        break;
                    case Models.DecoratorType.Tag:
                        var t = repo.Tags.Find(x => x.Name == d.Name);
                        if (t is not null)
                            tags.Add(t);
                        break;
                }
            }

            if (menu.Items.Count > 0)
                menu.Items.Add(new MenuItem() { Header = "-" });
        }

        if (tags.Count > 0)
        {
            foreach (var tag in tags)
                FillTagMenu(menu, repo, tag, current, commit.IsMerged);
            menu.Items.Add(new MenuItem() { Header = "-" });
        }

        var createBranch = new MenuItem();
        createBranch.Icon = App.CreateMenuIcon("Icons.Branch.Add");
        createBranch.Header = App.Text("CreateBranch");
        createBranch.Tag = OperatingSystem.IsMacOS() ? "⌘+⇧+B" : "Ctrl+Shift+B";
        createBranch.Click += (_, e) =>
        {
            if (repo.CanCreatePopup())
                repo.ShowPopup(new ViewModels.CreateBranch(repo, commit));
            e.Handled = true;
        };
        menu.Items.Add(createBranch);

        var createTag = new MenuItem();
        createTag.Icon = App.CreateMenuIcon("Icons.Tag.Add");
        createTag.Header = App.Text("CreateTag");
        createTag.Tag = OperatingSystem.IsMacOS() ? "⌘+⇧+T" : "Ctrl+Shift+T";
        createTag.Click += (_, e) =>
        {
            if (repo.CanCreatePopup())
                repo.ShowPopup(new ViewModels.CreateTag(repo, commit));
            e.Handled = true;
        };
        menu.Items.Add(createTag);
        menu.Items.Add(new MenuItem() { Header = "-" });

        if (!repo.IsBare)
        {
            var target = commit.GetFriendlyName();
            if (target.Length > 40)
                target = commit.SHA[..10];

            if (isHead)
            {
                var reword = new MenuItem();
                reword.Header = App.Text("CommitCM.Reword");
                reword.Icon = App.CreateMenuIcon("Icons.Edit");
                reword.Click += async (_, e) =>
                {
                    await vm.RewordHeadAsync(commit);
                    e.Handled = true;
                };
                menu.Items.Add(reword);

                var squash = new MenuItem();
                squash.Header = App.Text("CommitCM.Squash");
                squash.Icon = App.CreateMenuIcon("Icons.SquashIntoParent");
                squash.IsEnabled = commit.Parents.Count == 1;
                squash.Click += async (_, e) =>
                {
                    await vm.SquashOrFixupHeadAsync(commit, false);
                    e.Handled = true;
                };
                menu.Items.Add(squash);

                var fixup = new MenuItem();
                fixup.Header = App.Text("CommitCM.Fixup");
                fixup.Icon = App.CreateMenuIcon("Icons.Fix");
                fixup.IsEnabled = commit.Parents.Count == 1;
                fixup.Click += async (_, e) =>
                {
                    await vm.SquashOrFixupHeadAsync(commit, true);
                    e.Handled = true;
                };
                menu.Items.Add(fixup);
            }
            else
            {
                var reset = new MenuItem();
                reset.Header = App.Text("CommitCM.Reset", current.Name, target);
                reset.Icon = App.CreateMenuIcon("Icons.Reset");
                reset.Click += (_, e) =>
                {
                    if (repo.CanCreatePopup())
                        repo.ShowPopup(new ViewModels.Reset(repo, current, commit));
                    e.Handled = true;
                };
                menu.Items.Add(reset);
            }

            if (!commit.IsMerged)
            {
                var rebase = new MenuItem();
                rebase.Header = App.Text("CommitCM.Rebase", current.Name, target);
                rebase.Icon = App.CreateMenuIcon("Icons.Rebase");
                rebase.Click += (_, e) =>
                {
                    if (repo.CanCreatePopup())
                        repo.ShowPopup(new ViewModels.Rebase(repo, current, commit));
                    e.Handled = true;
                };
                menu.Items.Add(rebase);

                // マージ操作をサブメニューからメインコンテキストメニューへ移動。
                // コミットがブランチ/タグのデコレータを持つ場合はそのブランチ/タグを
                // マージ元として使う（デコレータがあれば、コミットSHAより名前の方が分かりやすい）。
                var merge = new MenuItem();
                merge.Header = App.Text("BranchCM.Merge", target, current.Name);
                merge.Icon = App.CreateMenuIcon("Icons.Merge");
                merge.Click += (_, e) =>
                {
                    if (repo.CanCreatePopup())
                    {
                        var found = false;
                        foreach (var d in commit.Decorators)
                        {
                            if (d.Type == Models.DecoratorType.LocalBranchHead)
                            {
                                var b = repo.FindLocalBranchByName(d.Name);
                                if (b != null)
                                {
                                    found = true;
                                    repo.ShowPopup(new ViewModels.Merge(repo, b, current.Name, false));
                                    break;
                                }
                            }
                            else if (d.Type == Models.DecoratorType.RemoteBranchHead)
                            {
                                var rbCandidate = repo.FindBranchByFriendlyName(d.Name);
                                var rb = rbCandidate is { IsLocal: false } ? rbCandidate : null;
                                if (rb != null)
                                {
                                    found = true;
                                    repo.ShowPopup(new ViewModels.Merge(repo, rb, current.Name, false));
                                    break;
                                }
                            }
                            else if (d.Type == Models.DecoratorType.Tag)
                            {
                                var t = repo.Tags.Find(x => x.Name == d.Name);
                                if (t != null)
                                {
                                    found = true;
                                    repo.ShowPopup(new ViewModels.Merge(repo, t, current.Name));
                                    break;
                                }
                            }
                        }

                        if (!found)
                            repo.ShowPopup(new ViewModels.Merge(repo, commit, current.Name));
                    }

                    e.Handled = true;
                };
                menu.Items.Add(merge);

                var cherryPick = new MenuItem();
                cherryPick.Header = App.Text("CommitCM.CherryPick");
                cherryPick.Icon = App.CreateMenuIcon("Icons.CherryPick");
                cherryPick.Click += async (_, e) =>
                {
                    await vm.CherryPickAsync(commit);
                    e.Handled = true;
                };
                menu.Items.Add(cherryPick);
            }

            var revert = new MenuItem();
            revert.Header = App.Text("CommitCM.Revert");
            revert.Icon = App.CreateMenuIcon("Icons.Undo");
            revert.Click += (_, e) =>
            {
                if (repo.CanCreatePopup())
                    repo.ShowPopup(new ViewModels.Revert(repo, commit));
                e.Handled = true;
            };
            menu.Items.Add(revert);

            if (isHead)
            {
                var dropHead = new MenuItem();
                dropHead.Header = App.Text("CommitCM.Drop");
                dropHead.Icon = App.CreateMenuIcon("Icons.Clear");
                dropHead.Click += async (_, e) =>
                {
                    await vm.DropHeadAsync(commit);
                    e.Handled = true;
                };
                menu.Items.Add(dropHead);
            }
            else
            {
                var checkoutCommit = new MenuItem();
                checkoutCommit.Header = App.Text("CommitCM.Checkout");
                checkoutCommit.Icon = App.CreateMenuIcon("Icons.Detached");
                checkoutCommit.Click += (_, e) =>
                {
                    if (repo.CanCreatePopup())
                        repo.ShowPopup(new ViewModels.CheckoutDetached(repo, commit));
                    e.Handled = true;
                };
                menu.Items.Add(checkoutCommit);
            }

            // Komorebi: upstream (1fd88761) は isHead 時の reword/squash/fixup/drop 専用ポップアップを
            // interactive rebase に統合し廃止したが、Komorebi の Reword/SquashOrFixupHead/DropHead は
            // 自動スタッシュ・ForcePushAfterDone・reword後の自動ナビゲーション等の独自強化を持つ軽量パスのため温存する。
            // 代わりにこの「重量パス」(git rebase -i ベース) の interactive rebase サブメニューも表示するが、
            // isHead では Reword/Squash/Fixup/Drop が上部の軽量パスと機能重複するためサブメニューからは除外し、
            // 軽量パスに存在しない Edit だけをサブメニューに残す（同名操作の入口を二重に見せない）。
            if (commit.IsMerged && commit.Parents.Count > 0)
            {
                var interactiveRebase = new MenuItem();
                interactiveRebase.Header = App.Text("CommitCM.InteractiveRebase");
                interactiveRebase.Icon = App.CreateMenuIcon("Icons.InteractiveRebase");

                // Komorebi: 「Manually...」は選択コミット自身を on（exclusive base）として
                // InteractiveRebase(repo, commit) を開く実装だが、isHead の場合は on == HEAD となり
                // `on...HEAD` の範囲が常に空になってしまう（upstream 側にも同様の潜在問題がある）。
                // 実害のある空リストダイアログを避けるため、isHead では Manually を出さない。
                if (!isHead)
                {
                    var manually = new MenuItem();
                    manually.Header = App.Text("CommitCM.InteractiveRebase.Manually", current.Name, target);
                    manually.Click += async (_, e) =>
                    {
                        await App.ShowDialog(new ViewModels.InteractiveRebase(repo, commit));
                        e.Handled = true;
                    };

                    interactiveRebase.Items.Add(manually);
                    interactiveRebase.Items.Add(new MenuItem() { Header = "-" });
                }

                // Edit は軽量パス(上部)に相当操作が無いため isHead でもサブメニューに残す。
                var edit = new MenuItem();
                edit.Header = App.Text("CommitCM.InteractiveRebase.Edit");
                edit.Icon = App.CreateMenuIcon("Icons.Edit");
                edit.Click += async (_, e) =>
                {
                    await vm.InteractiveRebaseAsync(commit, Models.InteractiveRebaseAction.Edit);
                    e.Handled = true;
                };

                if (!isHead)
                {
                    var reword = new MenuItem();
                    reword.Header = App.Text("CommitCM.InteractiveRebase.Reword");
                    reword.Icon = App.CreateMenuIcon("Icons.Rename");
                    reword.Click += async (_, e) =>
                    {
                        await vm.InteractiveRebaseAsync(commit, Models.InteractiveRebaseAction.Reword);
                        e.Handled = true;
                    };

                    // Squash/Fixup は親を 1 つだけ持つコミットにしか意味を持たないため、
                    // 2 親のマージコミットでは無効化する（上部の軽量パスと同じガード）。
                    var squash = new MenuItem();
                    squash.Header = App.Text("CommitCM.InteractiveRebase.Squash");
                    squash.Icon = App.CreateMenuIcon("Icons.SquashIntoParent");
                    squash.IsEnabled = commit.Parents.Count == 1;
                    squash.Click += async (_, e) =>
                    {
                        await vm.InteractiveRebaseAsync(commit, Models.InteractiveRebaseAction.Squash);
                        e.Handled = true;
                    };

                    var fixup = new MenuItem();
                    fixup.Header = App.Text("CommitCM.InteractiveRebase.Fixup");
                    fixup.Icon = App.CreateMenuIcon("Icons.Fix");
                    fixup.IsEnabled = commit.Parents.Count == 1;
                    fixup.Click += async (_, e) =>
                    {
                        await vm.InteractiveRebaseAsync(commit, Models.InteractiveRebaseAction.Fixup);
                        e.Handled = true;
                    };

                    var drop = new MenuItem();
                    drop.Header = App.Text("CommitCM.InteractiveRebase.Drop");
                    drop.Icon = App.CreateMenuIcon("Icons.Clear");
                    drop.Click += async (_, e) =>
                    {
                        await vm.InteractiveRebaseAsync(commit, Models.InteractiveRebaseAction.Drop);
                        e.Handled = true;
                    };

                    interactiveRebase.Items.Add(reword);
                    interactiveRebase.Items.Add(edit);
                    interactiveRebase.Items.Add(squash);
                    interactiveRebase.Items.Add(fixup);
                    interactiveRebase.Items.Add(drop);
                }
                else
                {
                    interactiveRebase.Items.Add(edit);
                }

                menu.Items.Add(new MenuItem() { Header = "-" });
                menu.Items.Add(interactiveRebase);
            }
            else if (!isHead)
            {
                var interactiveRebase = new MenuItem();
                interactiveRebase.Header = App.Text("CommitCM.InteractiveRebase.Manually", current.Name, target);
                interactiveRebase.Icon = App.CreateMenuIcon("Icons.InteractiveRebase");
                interactiveRebase.Click += async (_, e) =>
                {
                    await App.ShowDialog(new ViewModels.InteractiveRebase(repo, commit));
                    e.Handled = true;
                };

                menu.Items.Add(new MenuItem() { Header = "-" });
                menu.Items.Add(interactiveRebase);
            }

            menu.Items.Add(new MenuItem() { Header = "-" });
        }

        if (!isHead)
        {
            if (current.Ahead.Contains(commit.SHA))
            {
                // O(n) List.Find を Repository の O(1) FullName 辞書ルックアップに置換
                var upstream = repo.FindBranchByFullName(current.Upstream);
                var pushRevision = new MenuItem();
                pushRevision.Header = App.Text("CommitCM.PushRevision", commit.SHA[..10], upstream.FriendlyName);
                pushRevision.Icon = App.CreateMenuIcon("Icons.Push");
                pushRevision.Click += (_, e) =>
                {
                    if (repo.CanCreatePopup())
                        repo.ShowPopup(new ViewModels.PushRevision(repo, commit, upstream));
                    e.Handled = true;
                };
                menu.Items.Add(pushRevision);
                menu.Items.Add(new MenuItem() { Header = "-" });
            }

            var compareWithHead = new MenuItem();
            compareWithHead.Header = App.Text("CommitCM.CompareWithHead");
            compareWithHead.Icon = App.CreateMenuIcon("Icons.Compare");
            compareWithHead.Click += async (_, e) =>
            {
                var head = await vm.CompareWithHeadAsync(commit);
                if (head is not null)
                    CommitListContainer.SelectedItems.Add(head);

                e.Handled = true;
            };
            menu.Items.Add(compareWithHead);

            if (repo.LocalChangesCount > 0)
            {
                var compareWithWorktree = new MenuItem();
                compareWithWorktree.Header = App.Text("CommitCM.CompareWithWorktree");
                compareWithWorktree.Icon = App.CreateMenuIcon("Icons.Compare");
                compareWithWorktree.Click += (_, e) =>
                {
                    vm.CompareWithWorktree(commit);
                    e.Handled = true;
                };
                menu.Items.Add(compareWithWorktree);
            }

            menu.Items.Add(new MenuItem() { Header = "-" });
        }

        var saveToPatch = new MenuItem();
        saveToPatch.Icon = App.CreateMenuIcon("Icons.Save");
        saveToPatch.Header = App.Text("CommitCM.SaveAsPatch");
        saveToPatch.Click += async (_, e) =>
        {
            var storageProvider = TopLevel.GetTopLevel(this)?.StorageProvider;
            if (storageProvider is null)
                return;

            var options = new FolderPickerOpenOptions() { AllowMultiple = false };
            try
            {
                var selected = await storageProvider.OpenFolderPickerAsync(options);
                if (selected.Count == 1)
                {
                    var folder = selected[0];
                    var folderPath = folder is { Path: { IsAbsoluteUri: true } path } ? path.LocalPath : folder.Path.ToString();
                    await repo.SaveCommitAsPatchAsync(commit, folderPath);
                }
            }
            catch (Exception exception)
            {
                App.RaiseException(repo.FullPath, App.Text("Error.FailedToSaveAsPatch", exception.Message));
            }

            e.Handled = true;
        };
        menu.Items.Add(saveToPatch);

        var archive = new MenuItem();
        archive.Icon = App.CreateMenuIcon("Icons.Archive");
        archive.Header = App.Text("Archive");
        archive.Click += (_, e) =>
        {
            if (repo.CanCreatePopup())
                repo.ShowPopup(new ViewModels.Archive(repo, commit));
            e.Handled = true;
        };
        menu.Items.Add(archive);
        menu.Items.Add(new MenuItem() { Header = "-" });

        var actions = repo.GetCustomActions(Models.CustomActionScope.Commit);
        if (actions.Count > 0)
        {
            var custom = new MenuItem();
            custom.Header = App.Text("CommitCM.CustomAction");
            custom.Icon = App.CreateMenuIcon("Icons.Action");

            foreach (var action in actions)
            {
                var (dup, label) = action;
                var item = new MenuItem();
                item.Icon = App.CreateMenuIcon("Icons.Action");
                item.Header = label;
                item.Click += async (_, e) =>
                {
                    await repo.ExecCustomActionAsync(dup, commit);
                    e.Handled = true;
                };

                custom.Items.Add(item);
            }

            menu.Items.Add(custom);
            menu.Items.Add(new MenuItem() { Header = "-" });
        }

        var copyInfo = new MenuItem();
        copyInfo.Header = App.Text("CommitCM.CopySHA") + " - " + App.Text("CommitCM.CopySubject");
        copyInfo.Tag = OperatingSystem.IsMacOS() ? "⌘+C" : "Ctrl+C";
        copyInfo.Click += async (_, e) =>
        {
            await App.CopyTextAsync($"{commit.SHA.AsSpan(0, 10)} - {commit.Subject}");
            e.Handled = true;
        };

        var copySHA = new MenuItem();
        copySHA.Header = App.Text("CommitCM.CopySHA");
        copySHA.Icon = App.CreateMenuIcon("Icons.Hash");
        copySHA.Click += async (_, e) =>
        {
            await App.CopyTextAsync(commit.SHA);
            e.Handled = true;
        };

        var copySubject = new MenuItem();
        copySubject.Header = App.Text("CommitCM.CopySubject");
        copySubject.Icon = App.CreateMenuIcon("Icons.Subject");
        copySubject.Click += async (_, e) =>
        {
            await App.CopyTextAsync(commit.Subject);
            e.Handled = true;
        };

        var copyMessage = new MenuItem();
        copyMessage.Header = App.Text("CommitCM.CopyCommitMessage");
        copyMessage.Icon = App.CreateMenuIcon("Icons.Message");
        copyMessage.Click += async (_, e) =>
        {
            var message = await vm.GetCommitFullMessageAsync(commit);
            await App.CopyTextAsync(message);
            e.Handled = true;
        };

        var copyAuthor = new MenuItem();
        copyAuthor.Header = App.Text("CommitCM.CopyAuthor");
        copyAuthor.Icon = App.CreateMenuIcon("Icons.User");
        copyAuthor.Click += async (_, e) =>
        {
            await App.CopyTextAsync(commit.Author.ToString());
            e.Handled = true;
        };

        var copyCommitter = new MenuItem();
        copyCommitter.Header = App.Text("CommitCM.CopyCommitter");
        copyCommitter.Icon = App.CreateMenuIcon("Icons.User");
        copyCommitter.Click += async (_, e) =>
        {
            await App.CopyTextAsync(commit.Committer.ToString());
            e.Handled = true;
        };

        var copyAuthorTime = new MenuItem();
        copyAuthorTime.Header = App.Text("CommitCM.CopyAuthorTime");
        copyAuthorTime.Icon = App.CreateMenuIcon("Icons.DateTime");
        copyAuthorTime.Click += async (_, e) =>
        {
            await App.CopyTextAsync(Models.DateTimeFormat.Format(commit.AuthorTime));
            e.Handled = true;
        };

        var copyCommitterTime = new MenuItem();
        copyCommitterTime.Header = App.Text("CommitCM.CopyCommitterTime");
        copyCommitterTime.Icon = App.CreateMenuIcon("Icons.DateTime");
        copyCommitterTime.Click += async (_, e) =>
        {
            await App.CopyTextAsync(Models.DateTimeFormat.Format(commit.CommitterTime));
            e.Handled = true;
        };

        var copy = new MenuItem();
        copy.Header = App.Text("Copy");
        copy.Icon = App.CreateMenuIcon("Icons.Copy");
        copy.Items.Add(copyInfo);
        copy.Items.Add(new MenuItem() { Header = "-" });
        copy.Items.Add(copySHA);
        copy.Items.Add(copySubject);
        copy.Items.Add(copyMessage);
        copy.Items.Add(copyAuthor);
        copy.Items.Add(copyCommitter);
        copy.Items.Add(copyAuthorTime);
        copy.Items.Add(copyCommitterTime);
        menu.Items.Add(copy);

        return menu;
    }

    /// <summary>
    /// FillCurrentBranchMenuの処理を行う。
    /// </summary>
    private static void FillCurrentBranchMenu(ContextMenu menu, ViewModels.Repository repo, Models.Branch current)
    {
        var submenu = new MenuItem();
        submenu.Icon = App.CreateMenuIcon("Icons.Branch");
        submenu.Header = current.Name;

        var visibility = new MenuItem();
        visibility.Classes.Add("filter_mode_switcher");
        visibility.Header = new ViewModels.FilterModeInGraph(repo, current);
        submenu.Items.Add(visibility);
        submenu.Items.Add(new MenuItem() { Header = "-" });

        if (!string.IsNullOrEmpty(current.Upstream) && current.Upstream.StartsWith("refs/remotes/", StringComparison.Ordinal))
        {
            var upstream = current.Upstream[13..];

            var fastForward = new MenuItem();
            fastForward.Header = App.Text("BranchCM.FastForward", upstream);
            fastForward.Icon = App.CreateMenuIcon("Icons.FastForward");
            fastForward.IsEnabled = current.Ahead.Count == 0 && current.Behind.Count > 0;
            fastForward.Click += async (_, e) =>
            {
                // O(n) List.Find を Repository の O(1) 辞書ルックアップに置換
                var b = repo.FindBranchByFriendlyName(upstream);
                if (b is null)
                    return;

                if (repo.CanCreatePopup())
                    await repo.ShowAndStartPopupAsync(new ViewModels.Merge(repo, b, current.Name, true));

                e.Handled = true;
            };
            submenu.Items.Add(fastForward);

            var pull = new MenuItem();
            pull.Header = App.Text("BranchCM.Pull", upstream);
            pull.Icon = App.CreateMenuIcon("Icons.Pull");
            pull.Click += (_, e) =>
            {
                if (repo.CanCreatePopup())
                    repo.ShowPopup(new ViewModels.Pull(repo, null));
                e.Handled = true;
            };
            submenu.Items.Add(pull);
        }

        var push = new MenuItem();
        push.Header = App.Text("BranchCM.Push", current.Name);
        push.Icon = App.CreateMenuIcon("Icons.Push");
        push.IsEnabled = repo.Remotes.Count > 0;
        push.Click += (_, e) =>
        {
            if (repo.CanCreatePopup())
                repo.ShowPopup(new ViewModels.Push(repo, current));
            e.Handled = true;
        };
        submenu.Items.Add(push);

        if (!current.IsDetachedHead)
        {
            var pin = new MenuItem();
            pin.Header = repo.IsBranchPinned(current)
                ? App.Text("BranchCM.Unpin", current.Name)
                : App.Text("BranchCM.Pin", current.Name);
            pin.Icon = App.CreateMenuIcon("Icons.Pin");
            pin.Click += (_, e) =>
            {
                repo.TogglePinBranch(current);
                e.Handled = true;
            };
            submenu.Items.Add(pin);
        }

        var rename = new MenuItem();
        rename.Header = App.Text("BranchCM.Rename", current.Name);
        rename.Icon = App.CreateMenuIcon("Icons.Rename");
        rename.Click += (_, e) =>
        {
            if (repo.CanCreatePopup())
                repo.ShowPopup(new ViewModels.RenameBranch(repo, current));
            e.Handled = true;
        };
        submenu.Items.Add(rename);
        submenu.Items.Add(new MenuItem() { Header = "-" });

        if (!repo.IsBare)
        {
            var type = repo.GetGitFlowType(current);
            if (type != Models.GitFlowBranchType.None)
            {
                var finish = new MenuItem();
                finish.Header = App.Text("BranchCM.Finish", current.Name);
                finish.Icon = App.CreateMenuIcon("Icons.GitFlow");
                finish.Click += (_, e) =>
                {
                    if (repo.CanCreatePopup())
                        repo.ShowPopup(new ViewModels.GitFlowFinish(repo, current, type));
                    e.Handled = true;
                };
                submenu.Items.Add(finish);
                submenu.Items.Add(new MenuItem() { Header = "-" });
            }
        }

        var copy = new MenuItem();
        copy.Header = App.Text("BranchCM.CopyName");
        copy.Icon = App.CreateMenuIcon("Icons.Copy");
        copy.Click += async (_, e) =>
        {
            await App.CopyTextAsync(current.Name);
            e.Handled = true;
        };
        submenu.Items.Add(copy);

        menu.Items.Add(submenu);
    }

    /// <summary>
    /// FillOtherLocalBranchMenuの処理を行う。
    /// </summary>
    private static void FillOtherLocalBranchMenu(ContextMenu menu, ViewModels.Repository repo, Models.Branch branch, Models.Branch current, bool merged)
    {
        var submenu = new MenuItem();
        submenu.Icon = App.CreateMenuIcon("Icons.Branch");
        submenu.Header = branch.Name;

        var visibility = new MenuItem();
        visibility.Classes.Add("filter_mode_switcher");
        visibility.Header = new ViewModels.FilterModeInGraph(repo, branch);
        submenu.Items.Add(visibility);
        submenu.Items.Add(new MenuItem() { Header = "-" });

        if (!repo.IsBare)
        {
            var checkout = new MenuItem();
            checkout.Header = App.Text("BranchCM.Checkout", branch.Name);
            checkout.Icon = App.CreateMenuIcon("Icons.Check");
            checkout.Click += async (_, e) =>
            {
                await repo.CheckoutBranchAsync(branch);
                e.Handled = true;
            };
            submenu.Items.Add(checkout);
        }

        var push = new MenuItem();
        push.Header = App.Text("BranchCM.Push", branch.Name);
        push.Icon = App.CreateMenuIcon("Icons.Push");
        push.IsEnabled = repo.Remotes.Count > 0;
        push.Click += (_, e) =>
        {
            if (repo.CanCreatePopup())
                repo.ShowPopup(new ViewModels.Push(repo, branch));
            e.Handled = true;
        };
        submenu.Items.Add(push);

        if (!branch.IsDetachedHead)
        {
            var pin = new MenuItem();
            pin.Header = repo.IsBranchPinned(branch)
                ? App.Text("BranchCM.Unpin", branch.Name)
                : App.Text("BranchCM.Pin", branch.Name);
            pin.Icon = App.CreateMenuIcon("Icons.Pin");
            pin.Click += (_, e) =>
            {
                repo.TogglePinBranch(branch);
                e.Handled = true;
            };
            submenu.Items.Add(pin);
        }

        var rename = new MenuItem();
        rename.Header = App.Text("BranchCM.Rename", branch.Name);
        rename.Icon = App.CreateMenuIcon("Icons.Rename");
        rename.Click += (_, e) =>
        {
            if (repo.CanCreatePopup())
                repo.ShowPopup(new ViewModels.RenameBranch(repo, branch));
            e.Handled = true;
        };
        submenu.Items.Add(rename);

        var delete = new MenuItem();
        delete.Header = App.Text("BranchCM.Delete", branch.Name);
        delete.Icon = App.CreateMenuIcon("Icons.Clear");
        delete.Click += (_, e) =>
        {
            if (repo.CanCreatePopup())
                repo.ShowPopup(new ViewModels.DeleteBranch(repo, branch));
            e.Handled = true;
        };
        submenu.Items.Add(delete);
        submenu.Items.Add(new MenuItem() { Header = "-" });

        if (!repo.IsBare)
        {
            var type = repo.GetGitFlowType(branch);
            if (type != Models.GitFlowBranchType.None)
            {
                var finish = new MenuItem();
                finish.Header = App.Text("BranchCM.Finish", branch.Name);
                finish.Icon = App.CreateMenuIcon("Icons.GitFlow");
                finish.Click += (_, e) =>
                {
                    if (repo.CanCreatePopup())
                        repo.ShowPopup(new ViewModels.GitFlowFinish(repo, branch, type));
                    e.Handled = true;
                };
                submenu.Items.Add(finish);
                submenu.Items.Add(new MenuItem() { Header = "-" });
            }
        }

        var compare = new MenuItem();
        compare.Header = App.Text("BranchCM.CompareWithSpecial", current.Name);
        compare.Icon = App.CreateMenuIcon("Icons.Compare");
        compare.Click += (_, e) =>
        {
            App.ShowWindow(new ViewModels.Compare(repo, current, branch));
            e.Handled = true;
        };

        submenu.Items.Add(compare);
        submenu.Items.Add(new MenuItem() { Header = "-" });

        var copy = new MenuItem();
        copy.Header = App.Text("BranchCM.CopyName");
        copy.Icon = App.CreateMenuIcon("Icons.Copy");
        copy.Click += async (_, e) =>
        {
            await App.CopyTextAsync(branch.Name);
            e.Handled = true;
        };
        submenu.Items.Add(copy);

        menu.Items.Add(submenu);
    }

    /// <summary>
    /// FillRemoteBranchMenuの処理を行う。
    /// </summary>
    private static void FillRemoteBranchMenu(ContextMenu menu, ViewModels.Repository repo, Models.Branch branch, Models.Branch current, bool merged)
    {
        if (branch == null)
            return;

        var name = branch.FriendlyName;

        var submenu = new MenuItem();
        submenu.Icon = App.CreateMenuIcon("Icons.Branch");
        submenu.Header = name;

        var visibility = new MenuItem();
        visibility.Classes.Add("filter_mode_switcher");
        visibility.Header = new ViewModels.FilterModeInGraph(repo, branch);
        submenu.Items.Add(visibility);
        submenu.Items.Add(new MenuItem() { Header = "-" });

        var checkout = new MenuItem();
        checkout.Header = App.Text("BranchCM.Checkout", name);
        checkout.Icon = App.CreateMenuIcon("Icons.Check");
        checkout.Click += async (_, e) =>
        {
            await repo.CheckoutBranchAsync(branch);
            e.Handled = true;
        };
        submenu.Items.Add(checkout);

        var delete = new MenuItem();
        delete.Header = App.Text("BranchCM.Delete", name);
        delete.Icon = App.CreateMenuIcon("Icons.Clear");
        delete.Click += (_, e) =>
        {
            if (repo.CanCreatePopup())
                repo.ShowPopup(new ViewModels.DeleteBranch(repo, branch));
            e.Handled = true;
        };
        submenu.Items.Add(delete);
        submenu.Items.Add(new MenuItem() { Header = "-" });

        var compare = new MenuItem();
        compare.Header = App.Text("BranchCM.CompareWithSpecial", current.Name);
        compare.Icon = App.CreateMenuIcon("Icons.Compare");
        compare.Click += (_, e) =>
        {
            App.ShowWindow(new ViewModels.Compare(repo, current, branch));
            e.Handled = true;
        };

        submenu.Items.Add(compare);
        submenu.Items.Add(new MenuItem() { Header = "-" });

        var copy = new MenuItem();
        copy.Header = App.Text("BranchCM.CopyName");
        copy.Icon = App.CreateMenuIcon("Icons.Copy");
        copy.Click += async (_, e) =>
        {
            await App.CopyTextAsync(name);
            e.Handled = true;
        };
        submenu.Items.Add(copy);

        menu.Items.Add(submenu);
    }

    /// <summary>
    /// FillTagMenuの処理を行う。
    /// </summary>
    private static void FillTagMenu(ContextMenu menu, ViewModels.Repository repo, Models.Tag tag, Models.Branch current, bool merged)
    {
        var submenu = new MenuItem();
        submenu.Header = tag.Name;
        submenu.Icon = App.CreateMenuIcon("Icons.Tag");
        submenu.MinWidth = 200;

        var visibility = new MenuItem();
        visibility.Classes.Add("filter_mode_switcher");
        visibility.Header = new ViewModels.FilterModeInGraph(repo, tag);
        submenu.Items.Add(visibility);
        submenu.Items.Add(new MenuItem() { Header = "-" });

        var push = new MenuItem();
        push.Header = App.Text("TagCM.Push", tag.Name);
        push.Icon = App.CreateMenuIcon("Icons.Push");
        push.IsEnabled = repo.Remotes.Count > 0;
        push.Click += (_, e) =>
        {
            if (repo.CanCreatePopup())
                repo.ShowPopup(new ViewModels.PushTag(repo, tag));
            e.Handled = true;
        };
        submenu.Items.Add(push);

        var delete = new MenuItem();
        delete.Header = App.Text("TagCM.Delete", tag.Name);
        delete.Icon = App.CreateMenuIcon("Icons.Clear");
        delete.Click += (_, e) =>
        {
            if (repo.CanCreatePopup())
                repo.ShowPopup(new ViewModels.DeleteTag(repo, tag));
            e.Handled = true;
        };
        submenu.Items.Add(delete);
        submenu.Items.Add(new MenuItem() { Header = "-" });

        var compare = new MenuItem();
        compare.Header = App.Text("BranchCM.CompareWithSpecial", current.Name);
        compare.Icon = App.CreateMenuIcon("Icons.Compare");
        compare.Click += (_, e) =>
        {
            App.ShowWindow(new ViewModels.Compare(repo, current, tag));
            e.Handled = true;
        };

        submenu.Items.Add(compare);
        submenu.Items.Add(new MenuItem() { Header = "-" });

        var copy = new MenuItem();
        copy.Header = App.Text("TagCM.CopyName");
        copy.Icon = App.CreateMenuIcon("Icons.Copy");
        copy.Click += async (_, e) =>
        {
            await App.CopyTextAsync(tag.Name);
            e.Handled = true;
        };
        submenu.Items.Add(copy);

        menu.Items.Add(submenu);
    }

    /// <summary>
    /// 著者列の WidthProperty を購読済みかどうか。OnCommitListLoaded の多重発火に対する idempotency 用。
    /// </summary>
    private bool _authorColumnWidthSubscribed = false;

    /// <summary>
    /// 前回のグラフ描画開始Y座標のキャッシュ。
    /// </summary>
    private double _lastGraphStartY = 0;

    /// <summary>
    /// 前回のグラフクリップ幅のキャッシュ。
    /// </summary>
    private double _lastGraphClipWidth = 0;

    /// <summary>
    /// 前回のグラフ行高さのキャッシュ。
    /// </summary>
    private double _lastGraphRowHeight = 0;
}
