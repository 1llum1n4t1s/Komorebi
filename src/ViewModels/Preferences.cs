// nullable 移行未実施。1 ファイルずつ null 注釈を入れてこの 2 行を削除していく。
#nullable disable warnings
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using Avalonia.Collections;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Komorebi.ViewModels;

/// <summary>
/// アプリケーション設定のシングルトンViewModel。
/// UI設定、Git設定、外部ツール設定、リポジトリノード管理、ワークスペース管理を担当する。
/// preference.jsonに永続化される。
/// </summary>
public class Preferences : ObservableObject
{
    /// <summary>シングルトンインスタンス。初回アクセス時にファイルから読み込み、各種初期化を行う。</summary>
    [JsonIgnore]
    public static Preferences Instance
    {
        get
        {
            // 通常パス: 既に初期化済みなら volatile read だけで返す（ホットパスを汚さない）
            var local = _instance;
            if (local is not null)
                return local;

            // 初回パス: 二重チェックロックで多重初期化を防ぐ。
            // IPC 受信 / AutoFetchService 起動 / UI スレッドのいずれが最初に Instance を要求しても、
            // 多重 Load / 多重 _instance 代入が起きないことを保証する。
            // 注意: PrepareGit() / PrepareShellOrTerminal() などはディスク I/O や PATH スキャンを
            // 伴うため lock 外で実行する。lock 内で実行すると別スレッドが Instance を待たされ、
            // 万一プロパティ setter が UI 副作用 (App.SetLocale 等) を発火させた際にデッドロック様の
            // 待機が発生し得る。`_isLoading=false` 後の追加初期化はロック解除後で十分。
            Preferences toInitialize = null;
            lock (s_instanceLock)
            {
                if (_instance is not null)
                    return _instance;

                var loaded = Load();
                loaded._isLoading = false;
                _instance = loaded;
                toInitialize = loaded;
            }

            // ロック解除後に副作用付き初期化を行う。並行する別スレッドの Instance アクセスは
            // 既に _instance を返せるが、これらの初期化が完了する前に Git 関連の操作は
            // _isLoading=false なので setter 副作用 (App.SetLocale 等) が走り得る点は許容する
            // (Locale setter は Avalonia の UI スレッド外でも ResourceDictionary 切替を行うが、
            //  Komorebi はメインの起動経路で Instance を最初に触るため実害は低い)。
            toInitialize.PrepareGit();
            toInitialize.PrepareShellOrTerminal();
            PrepareExternalDiffMergeTool();
            toInitialize.PrepareWorkspaces();
            return toInitialize;
        }
    }

    /// <summary>UIロケール（例: "ja_JP", "en_US"）。変更時にアプリ全体のロケールを切り替える。</summary>
    public string Locale
    {
        get => _locale;
        set
        {
            if (SetProperty(ref _locale, value) && !_isLoading)
                App.SetLocale(value);
        }
    }

    /// <summary>カラーテーマ名（例: "Default", "Dark"）。変更時にアプリ全体のテーマを切り替える。</summary>
    public string Theme
    {
        get => _theme;
        set
        {
            if (SetProperty(ref _theme, value) && !_isLoading)
                App.SetTheme(_theme, _themeOverrides);
        }
    }

    /// <summary>テーマのカスタムオーバーライド設定。変更時にテーマを再適用する。</summary>
    public string ThemeOverrides
    {
        get => _themeOverrides;
        set
        {
            if (SetProperty(ref _themeOverrides, value) && !_isLoading)
                App.SetTheme(_theme, value);
        }
    }

    /// <summary>UI全体のデフォルトフォントファミリー。変更時にフォントを再適用する。</summary>
    public string DefaultFontFamily
    {
        get => _defaultFontFamily;
        set
        {
            if (SetProperty(ref _defaultFontFamily, value) && !_isLoading)
                App.SetFonts(value, _monospaceFontFamily);
        }
    }

    /// <summary>エディタ・差分表示用の等幅フォントファミリー。変更時にフォントを再適用する。</summary>
    public string MonospaceFontFamily
    {
        get => _monospaceFontFamily;
        set
        {
            if (SetProperty(ref _monospaceFontFamily, value) && !_isLoading)
                App.SetFonts(_defaultFontFamily, value);
        }
    }

    /// <summary>OSネイティブのウィンドウフレームを使用するかどうか。</summary>
    public bool UseSystemWindowFrame
    {
        get => Native.OS.UseSystemWindowFrame;
        set => Native.OS.UseSystemWindowFrame = value;
    }

    /// <summary>UIのデフォルトフォントサイズ。</summary>
    public double DefaultFontSize
    {
        get => _defaultFontSize;
        set => SetProperty(ref _defaultFontSize, value);
    }

    /// <summary>エディタ・差分表示のフォントサイズ。</summary>
    public double EditorFontSize
    {
        get => _editorFontSize;
        set => SetProperty(ref _editorFontSize, value);
    }

    /// <summary>エディタのタブ幅（スペース数）。</summary>
    public int EditorTabWidth
    {
        get => _editorTabWidth;
        set => SetProperty(ref _editorTabWidth, value);
    }

    /// <summary>UI全体のズーム倍率（1.0 = 100%）。</summary>
    public double Zoom
    {
        get => _zoom;
        set => SetProperty(ref _zoom, value);
    }

    /// <summary>ウィンドウとパネルのレイアウト情報。</summary>
    public LayoutInfo Layout
    {
        get => _layout;
        set => SetProperty(ref _layout, value);
    }

    /// <summary>コミット詳細画面でデフォルトでローカル変更を表示するかどうか。</summary>
    public bool ShowLocalChangesByDefault
    {
        get;
        set;
    } = false;

    /// <summary>コミット詳細画面でデフォルトで変更ファイルを表示するかどうか。</summary>
    public bool ShowChangesInCommitDetailByDefault
    {
        get;
        set;
    } = false;

    /// <summary>コミット履歴の最大表示件数。</summary>
    public int MaxHistoryCommits
    {
        get => _maxHistoryCommits;
        set => SetProperty(ref _maxHistoryCommits, value);
    }

    /// <summary>コミットメッセージのサブジェクト行ガイド文字数。</summary>
    public int SubjectGuideLength
    {
        get => _subjectGuideLength;
        set => SetProperty(ref _subjectGuideLength, value);
    }

    /// <summary>日時表示フォーマットのインデックス。</summary>
    public int DateTimeFormat
    {
        get => Models.DateTimeFormat.ActiveIndex;
        set
        {
            if (value != Models.DateTimeFormat.ActiveIndex &&
                value >= 0 &&
                value < Models.DateTimeFormat.Supported.Count)
            {
                Models.DateTimeFormat.ActiveIndex = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>24時間制で時刻を表示するかどうか。</summary>
    public bool Use24Hours
    {
        get => Models.DateTimeFormat.Use24Hours;
        set
        {
            if (value != Models.DateTimeFormat.Use24Hours)
            {
                Models.DateTimeFormat.Use24Hours = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>タブ幅を固定するかどうか。</summary>
    public bool UseFixedTabWidth
    {
        get => _useFixedTabWidth;
        set => SetProperty(ref _useFixedTabWidth, value);
    }

    /// <summary>スクロールバーを自動的に非表示にするかどうか。</summary>
    public bool UseAutoHideScrollBars
    {
        get => _useAutoHideScrollBars;
        set => SetProperty(ref _useAutoHideScrollBars, value);
    }

    /// <summary>GitHub形式のアバター（Identicon）を使用するかどうか。</summary>
    public bool UseGitHubStyleAvatar
    {
        get => _useGitHubStyleAvatar;
        set => SetProperty(ref _useGitHubStyleAvatar, value);
    }

    /// <summary>起動時にアップデートを自動チェックするかどうか。</summary>
    public bool Check4UpdatesOnStartup
    {
        get => _check4UpdatesOnStartup;
        set => SetProperty(ref _check4UpdatesOnStartup, value);
    }

    /// <summary>Welcome 画面を開いたときに各リポジトリの状態を確認するかどうか（上流 b6850426）。</summary>
    public bool CheckRepositoryStatusOnWelcome
    {
        get => _checkRepositoryStatusOnWelcome;
        set => SetProperty(ref _checkRepositoryStatusOnWelcome, value);
    }

    /// <summary>コミットの子コミットを表示するかどうか。</summary>
    public bool ShowChildren
    {
        get => _showChildren;
        set => SetProperty(ref _showChildren, value);
    }

    /// <summary>アップデートを無視するタグ名。このタグのバージョンは通知しない。</summary>
    public string IgnoreUpdateTag
    {
        get => _ignoreUpdateTag;
        set => SetProperty(ref _ignoreUpdateTag, value);
    }

    /// <summary>Velopack 自動更新の配信元 base URL（Cloudflare R2 カスタムドメイン）。コードから書き換えできない単一の真実源として定数化。</summary>
    internal const string CanonicalUpdateBaseUrl = "https://komorebi.kagayoi.com";

    /// <summary>Velopack 自動更新の配信元 base URL。<see cref="CanonicalUpdateBaseUrl"/> の薄いラッパー。JSON シリアライズ対象外（外部からの上書き不可）。</summary>
    [JsonIgnore]
    public string UpdateBaseUrl => CanonicalUpdateBaseUrl;

    /// <summary>コミットグラフにタグを表示するかどうか。</summary>
    public bool ShowTagsInGraph
    {
        get => _showTagsInGraph;
        set => SetProperty(ref _showTagsInGraph, value);
    }

    /// <summary>コミットグラフでブランチ名をコンパクト表示する（同名ローカル/リモートブランチを1バッジに集約）かどうか。</summary>
    public bool UseCompactBranchNamesInGraph
    {
        get => _useCompactBranchNamesInGraph;
        set => SetProperty(ref _useCompactBranchNamesInGraph, value);
    }

    /// <summary>履歴画面で2カラムレイアウトを使用するかどうか。</summary>
    public bool UseTwoColumnsLayoutInHistories
    {
        get => _useTwoColumnsLayoutInHistories;
        set => SetProperty(ref _useTwoColumnsLayoutInHistories, value);
    }

    /// <summary>履歴画面で日時を経過期間として表示するかどうか（例: "3日前"）。</summary>
    public bool DisplayTimeAsPeriodInHistories
    {
        get => _displayTimeAsPeriodInHistories;
        set => SetProperty(ref _displayTimeAsPeriodInHistories, value);
    }

    /// <summary>差分表示をサイドバイサイド（左右並列）で行うかどうか。</summary>
    public bool UseSideBySideDiff
    {
        get => _useSideBySideDiff;
        set => SetProperty(ref _useSideBySideDiff, value);
    }

    /// <summary>差分表示でシンタックスハイライトを使用するかどうか。</summary>
    public bool UseSyntaxHighlighting
    {
        get => _useSyntaxHighlighting;
        set => SetProperty(ref _useSyntaxHighlighting, value);
    }

    /// <summary>差分表示で行末のCR（キャリッジリターン）を無視するかどうか。</summary>
    public bool IgnoreCRAtEOLInDiff
    {
        get => _ignoreCRAtEOLInDiff;
        set => SetProperty(ref _ignoreCRAtEOLInDiff, value);
    }

    /// <summary>チェックアウト・マージ等のダイアログでローカル変更の扱いを既定で「Stash &amp; Reapply」にするかどうか。</summary>
    public bool UseStashAndReapplyByDefault
    {
        get;
        set;
    } = false;

    /// <summary>自動フェッチを有効にするかどうか（v2026.08 以降はグローバル設定）。</summary>
    public bool EnableAutoFetch
    {
        get;
        set;
    } = false;

    /// <summary>自動フェッチの間隔（分、v2026.08 以降はグローバル設定）。</summary>
    public int AutoFetchInterval
    {
        get;
        set;
    } = 10;

    /// <summary>差分表示でホワイトスペースの変更を無視するかどうか。</summary>
    public bool IgnoreWhitespaceChangesInDiff
    {
        get => _ignoreWhitespaceChangesInDiff;
        set => SetProperty(ref _ignoreWhitespaceChangesInDiff, value);
    }

    /// <summary>差分ビューでワードラップを有効にするかどうか。</summary>
    public bool EnableDiffViewWordWrap
    {
        get => _enableDiffViewWordWrap;
        set => SetProperty(ref _enableDiffViewWordWrap, value);
    }

    /// <summary>差分ビューで非表示文字（タブ、スペース等）を表示するかどうか。</summary>
    public bool ShowHiddenSymbolsInDiffView
    {
        get => _showHiddenSymbolsInDiffView;
        set => SetProperty(ref _showHiddenSymbolsInDiffView, value);
    }

    /// <summary>差分表示でファイル全体を表示するかどうか（falseの場合は変更箇所の前後のみ）。</summary>
    public bool UseFullTextDiff
    {
        get => _useFullTextDiff;
        set => SetProperty(ref _useFullTextDiff, value);
    }

    /// <summary>LFS画像プレビューのアクティブなタブインデックス。</summary>
    public int LFSImageActiveIdx
    {
        get => _lfsImageActiveIdx;
        set => SetProperty(ref _lfsImageActiveIdx, value);
    }

    /// <summary>画像差分表示のアクティブなタブインデックス。</summary>
    public int ImageDiffActiveIdx
    {
        get => _imageDiffActiveIdx;
        set => SetProperty(ref _imageDiffActiveIdx, value);
    }

    /// <summary>変更ツリーでフォルダをコンパクト表示にするかどうか（連続する単一子フォルダを結合）。</summary>
    public bool EnableCompactFoldersInChangesTree
    {
        get => _enableCompactFoldersInChangesTree;
        set => SetProperty(ref _enableCompactFoldersInChangesTree, value);
    }

    /// <summary>ステージングされていない変更の表示モード（リスト/ツリー/グリッド）。</summary>
    public Models.ChangeViewMode UnstagedChangeViewMode
    {
        get => _unstagedChangeViewMode;
        set => SetProperty(ref _unstagedChangeViewMode, value);
    }

    /// <summary>ステージング済み変更の表示モード。</summary>
    public Models.ChangeViewMode StagedChangeViewMode
    {
        get => _stagedChangeViewMode;
        set => SetProperty(ref _stagedChangeViewMode, value);
    }

    /// <summary>コミット詳細の変更ファイル表示モード。</summary>
    public Models.ChangeViewMode CommitChangeViewMode
    {
        get => _commitChangeViewMode;
        set => SetProperty(ref _commitChangeViewMode, value);
    }

    /// <summary>スタッシュの変更ファイル表示モード。</summary>
    public Models.ChangeViewMode StashChangeViewMode
    {
        get => _stashChangeViewMode;
        set => SetProperty(ref _stashChangeViewMode, value);
    }

    /// <summary>Gitの実行ファイルパス。変更時にNative.OSを更新する。</summary>
    public string GitInstallPath
    {
        get => Native.OS.GitExecutable;
        set
        {
            if (Native.OS.GitExecutable != value)
            {
                Native.OS.GitExecutable = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>git cloneのデフォルト保存先ディレクトリ。</summary>
    public string GitDefaultCloneDir
    {
        get => _gitDefaultCloneDir;
        set => SetProperty(ref _gitDefaultCloneDir, value);
    }

    /// <summary>グローバルSSH秘密鍵のファイルパス。リモート個別設定がない場合のフォールバック。</summary>
    public string GlobalSSHKey
    {
        get => _globalSSHKey;
        set => SetProperty(ref _globalSSHKey, value);
    }

    /// <summary>Linux環境でGCMの代わりにlibsecretを資格情報ヘルパーとして使用するかどうか。</summary>
    public bool UseLibsecretInsteadOfGCM
    {
        get => Native.OS.CredentialHelper.Equals("libsecret", StringComparison.Ordinal);
        set
        {
            var helper = value ? "libsecret" : "manager";
            if (OperatingSystem.IsLinux() && !Native.OS.CredentialHelper.Equals(helper, StringComparison.Ordinal))
            {
                Native.OS.CredentialHelper = helper;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>シェルまたはターミナルの種類インデックス。変更時にNative.OSを更新する。</summary>
    public int ShellOrTerminalType
    {
        get => _shellOrTerminalType;
        set
        {
            if (SetProperty(ref _shellOrTerminalType, value) && !_isLoading)
            {
                if (value >= 0 && value < Models.ShellOrTerminal.Supported.Count)
                    Native.OS.SetShellOrTerminal(Models.ShellOrTerminal.Supported[value]);
                else
                    Native.OS.SetShellOrTerminal(null);

                OnPropertyChanged(nameof(ShellOrTerminalPath));
                OnPropertyChanged(nameof(ShellOrTerminalArgs));
            }
        }
    }

    /// <summary>シェルまたはターミナルの実行ファイルパス。</summary>
    public string ShellOrTerminalPath
    {
        get => Native.OS.ShellOrTerminal;
        set
        {
            if (value != Native.OS.ShellOrTerminal)
            {
                Native.OS.ShellOrTerminal = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>シェルまたはターミナルの起動引数。</summary>
    public string ShellOrTerminalArgs
    {
        get => Native.OS.ShellOrTerminalArgs;
        set
        {
            if (value != Native.OS.ShellOrTerminalArgs)
            {
                Native.OS.ShellOrTerminalArgs = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>外部マージ/差分ツールの種類インデックス。変更時に実行ファイルパスを自動検出する。</summary>
    public int ExternalMergeToolType
    {
        get => Native.OS.ExternalMergerType;
        set
        {
            if (Native.OS.ExternalMergerType != value)
            {
                Native.OS.ExternalMergerType = value;
                OnPropertyChanged();

                if (!_isLoading)
                {
                    // ツール種類変更時に実行ファイルパスと引数を自動設定
                    Native.OS.AutoSelectExternalMergeToolExecFile();
                    OnPropertyChanged(nameof(ExternalMergeToolPath));
                    OnPropertyChanged(nameof(ExternalMergeToolDiffArgs));
                    OnPropertyChanged(nameof(ExternalMergeToolMergeArgs));
                }
            }
        }
    }

    /// <summary>外部マージ/差分ツールの実行ファイルパス。</summary>
    public string ExternalMergeToolPath
    {
        get => Native.OS.ExternalMergerExecFile;
        set
        {
            if (!Native.OS.ExternalMergerExecFile.Equals(value, StringComparison.Ordinal))
            {
                Native.OS.ExternalMergerExecFile = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>外部差分ツールのコマンドライン引数テンプレート。</summary>
    public string ExternalMergeToolDiffArgs
    {
        get => Native.OS.ExternalDiffArgs;
        set
        {
            if (!Native.OS.ExternalDiffArgs.Equals(value, StringComparison.Ordinal))
            {
                Native.OS.ExternalDiffArgs = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>外部マージツールのコマンドライン引数テンプレート。</summary>
    public string ExternalMergeToolMergeArgs
    {
        get => Native.OS.ExternalMergeArgs;
        set
        {
            if (!Native.OS.ExternalMergeArgs.Equals(value, StringComparison.Ordinal))
            {
                Native.OS.ExternalMergeArgs = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>統計グラフのサンプルカラー（ARGB形式）。</summary>
    public uint StatisticsSampleColor
    {
        get => _statisticsSampleColor;
        set => SetProperty(ref _statisticsSampleColor, value);
    }

    /// <summary>リポジトリノードのツリー構造（グループとリポジトリ）。</summary>
    public List<RepositoryNode> RepositoryNodes
    {
        get;
        set;
    } = [];

    /// <summary>ワークスペースの一覧。</summary>
    public List<Workspace> Workspaces
    {
        get;
        set;
    } = [];

    /// <summary>ユーザー定義のカスタムアクション一覧。</summary>
    public AvaloniaList<Models.CustomAction> CustomActions
    {
        get;
        set;
    } = [];

    /// <summary>OpenAI/AI APIサービスの設定一覧。AIコミットメッセージ生成に使用する。</summary>
    public AvaloniaList<AI.Service> OpenAIServices
    {
        get;
        set;
    } = [];

    /// <summary>設定の変更を許可する。初回ロード完了後に呼び出す。</summary>
    public void SetCanModify()
    {
        _isReadonly = false;
    }

    /// <summary>Gitの実行ファイルが設定済みかつ存在するかを返す。</summary>
    public bool IsGitConfigured()
    {
        var path = GitInstallPath;
        return !string.IsNullOrEmpty(path) && File.Exists(path);
    }

    /// <summary>アクティブなワークスペースを取得する。ワークスペースが空の場合はDefaultを作成する。</summary>
    public Workspace GetActiveWorkspace()
    {
        foreach (var w in Workspaces)
        {
            if (w.IsActive)
                return w;
        }

        // ワークスペースが存在しない場合はデフォルトを作成
        if (Workspaces.Count == 0)
            Workspaces.Add(new Workspace() { Name = "Default", IsActive = true });

        var first = Workspaces[0];
        first.IsActive = true;
        return first;
    }

    /// <summary>リポジトリノードを指定グループに追加し、ソートする。</summary>
    public void AddNode(RepositoryNode node, RepositoryNode to, bool save)
    {
        var collection = to is null ? RepositoryNodes : to.SubNodes;
        collection.Add(node);
        SortNodes(collection);

        if (save)
            Save();
    }

    /// <summary>ノードコレクションをグループ優先・名前順でソートする。</summary>
    public void SortNodes(List<RepositoryNode> collection)
    {
        collection?.Sort((l, r) =>
        {
            // グループをリポジトリより先に表示
            if (l.IsRepository != r.IsRepository)
                return l.IsRepository ? 1 : -1;

            return Models.NumericSort.Compare(l.Name, r.Name);
        });
    }

    /// <summary>IDでリポジトリノードを再帰検索する。見つからない場合はnullを返す。</summary>
    public RepositoryNode FindNode(string id)
    {
        return FindNodeRecursive(id, RepositoryNodes);
    }

    /// <summary>クローン先の相対階層に対応するグループを取得または作成する。</summary>
    public RepositoryNode FindOrCreateGroupRecursive(string path)
    {
        var collection = RepositoryNodes;
        RepositoryNode parent = null;
        foreach (var name in path.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            var node = collection.Find(x => !x.IsRepository && x.Name.Equals(name, StringComparison.Ordinal));
            if (node is null)
            {
                node = new RepositoryNode { Id = Guid.NewGuid().ToString(), Name = name, IsRepository = false, IsExpanded = true };
                collection.Add(node);
                SortNodes(collection);
            }
            parent = node;
            collection = node.SubNodes;
        }
        return parent;
    }

    /// <summary>
    /// リポジトリパスに対応するノードを検索し、存在しなければ新規作成して追加する。
    /// shouldMoveNodeがtrueで既存ノードがある場合は指定グループに移動する。
    /// </summary>
    public RepositoryNode FindOrAddNodeByRepositoryPath(string repo, RepositoryNode parent, bool shouldMoveNode, bool save = true)
    {
        // パス区切り文字を統一し、末尾のスラッシュを除去
        var normalized = repo.Replace('\\', '/').TrimEnd('/');

        var node = FindNodeRecursive(normalized, RepositoryNodes);
        if (node is null)
        {
            node = new RepositoryNode()
            {
                Id = normalized,
                Name = Path.GetFileName(normalized),
                Bookmark = 0,
                IsRepository = true,
            };

            AddNode(node, parent, save);
        }
        else if (shouldMoveNode)
        {
            MoveNode(node, parent, save);
        }

        return node;
    }

    /// <summary>ノードを別のグループに移動する。既に同じグループにいる場合は何もしない。</summary>
    public void MoveNode(RepositoryNode node, RepositoryNode to, bool save)
    {
        if (to is null && RepositoryNodes.Contains(node))
            return;
        if (to is not null && to.SubNodes.Contains(node))
            return;

        RemoveNode(node, false);
        AddNode(node, to, false);

        if (save)
            Save();
    }

    /// <summary>リポジトリノードをツリーから削除する。</summary>
    public void RemoveNode(RepositoryNode node, bool save)
    {
        RemoveNodeRecursive(node, RepositoryNodes);

        if (save)
            Save();
    }

    /// <summary>リネームされたノードの親コレクションを再ソートし、設定を保存する。</summary>
    public void SortByRenamedNode(RepositoryNode node)
    {
        var container = FindNodeContainer(node, RepositoryNodes);
        SortNodes(container);
        Save();
    }

    /// <summary>ディスク上に存在しない無効なリポジトリノードを自動削除する。</summary>
    public void AutoRemoveInvalidNode()
    {
        RemoveInvalidRepositoriesRecursive(RepositoryNodes);
    }

    /// <summary>
    /// 設定をpreference.jsonファイルに保存する。読み込み中またはリードオンリーの場合はスキップする。
    /// アトミック書き込み: tmp に全量書き → File.Move で置換することで、書き込み途中の例外・プロセスのクラッシュで
    /// preference.json が途中までの内容に置き換わって全設定ロストするのを防ぐ。
    /// fsync（Flush(true)）はしないため、電源断・OS クラッシュ時に内容がディスクへ届いていることまでは保証しない。
    /// </summary>
    public void Save()
    {
        // UI と AutoFetchService の同時保存で古いスナップショットが後から上書きしないよう、
        // シリアライズから置換までを 1 つのクリティカルセクションにする。
        lock (_saveLock)
            SaveCore(Path.Combine(Native.OS.DataDir, "preference.json"));
    }

    /// <summary>
    /// 保存先を指定して Save と同じ処理を行う（単体テスト用。グローバルな Native.OS.DataDir を書き換えずに
    /// 同一内容スキップ・.bak の挙動を検証するため）。
    /// </summary>
    internal void SaveTo(string file)
    {
        lock (_saveLock)
            SaveCore(file);
    }

    private void SaveCore(string file)
    {
        if (_isLoading || _isReadonly)
            return;

        // 並行プロセス (複数 Komorebi インスタンス) との tmp ファイル衝突を避けるためランダム拡張子付き
        var tmp = $"{file}.tmp.{Guid.NewGuid():N}";
        var bak = file + ".bak";
        try
        {
            var content = JsonSerializer.SerializeToUtf8Bytes(this, JsonCodeGen.Default.Preferences);

            // 前回このインスタンスが書いた内容と同一で、ディスク上のファイルも書いた直後の状態のままなら
            // 書き直さない。PropertyChanged ごとに保存が走るため、同じ内容での置換と .bak の上書き
            // （= 1 世代前の退避が直前と同じ内容になってしまう）を避ける。外部でファイルが置き換え・変更・削除された
            // 場合（パス・mtime・サイズのいずれかが記録と違う）は必ず書き直す。
            if (IsUnchangedSinceLastSave(file, content))
                return;

            File.WriteAllBytes(tmp, content);

            // 直前まで正常だった preference.json を .bak に退避してから上書きする。
            // OS クラッシュ・電源断で preference.json が破損した場合の復旧手段になる
            // （Load() が破損を検知すると .bak からのフォールバックを試みる）。
            if (File.Exists(file))
            {
                try
                {
                    File.Copy(file, bak, overwrite: true);
                }
                catch (Exception ex)
                {
                    // バックアップ失敗は致命的でないため保存は続行する（失敗だけ記録して後から追えるようにする）
                    Models.Logger.Log($"設定のバックアップ (.bak) 作成に失敗、保存は続行: {ex.Message}", Models.LogLevel.Warning);
                }
            }

            File.Move(tmp, file, overwrite: true);

            // 置換に成功したときだけ記録を更新する（失敗時は前回の記録のまま＝次回は必ず書き直す）。
            var info = new FileInfo(file);
            _lastSaved = new SavedSnapshot(file, content, info.LastWriteTimeUtc, info.Length);
        }
        catch (Exception ex)
        {
            Models.Logger.LogException("設定ファイルの保存に失敗しました", ex);

            // tmp ファイルが残っている場合はクリーンアップ（失敗は無視）
            try
            {
                if (File.Exists(tmp))
                    File.Delete(tmp);
            }
            catch
            {
                // ignore cleanup failure
            }
        }
    }

    /// <summary>
    /// content が前回保存した内容と同一で、file が保存直後の状態（存在し、mtime・サイズが記録と一致）か。
    /// _saveLock 内（SaveCore）からのみ呼ぶ。
    /// </summary>
    private bool IsUnchangedSinceLastSave(string file, byte[] content)
    {
        if (_lastSaved is not { } last || !string.Equals(last.File, file, StringComparison.Ordinal) ||
            !content.AsSpan().SequenceEqual(last.Content))
            return false;

        var info = new FileInfo(file);
        return info.Exists && info.LastWriteTimeUtc == last.LastWriteTimeUtc && info.Length == last.Length;
    }

    /// <summary>直前に保存した preference.json の内容とファイル状態（保存スキップ判定用）。</summary>
    private sealed record SavedSnapshot(string File, byte[] Content, DateTime LastWriteTimeUtc, long Length);

    /// <summary>preference.jsonから設定を読み込む。ファイルが存在しない場合はデフォルト設定を返す。
    /// 読み込み失敗時は preference.json.bak からのフォールバックを試み、それも失敗した場合のみ
    /// デフォルト設定を返す。</summary>
    private static Preferences Load()
    {
        var path = Path.Combine(Native.OS.DataDir, "preference.json");
        if (!File.Exists(path))
            return new Preferences();

        try
        {
            using var stream = File.OpenRead(path);
            var loaded = JsonSerializer.Deserialize(stream, JsonCodeGen.Default.Preferences);

            // 内容が JSON リテラルの null だと例外にならずに null が返る。そのまま返すと
            // Instance 側の `loaded._isLoading = false` で NRE になり起動できなくなるため、
            // 下の .bak フォールバックへ合流させる（バックアップ経路と契約をそろえる）。
            if (loaded is null)
                throw new JsonException("preference.json の内容が null です");

            return loaded;
        }
        catch (Exception ex)
        {
            Models.Logger.Log($"設定ファイルの読み込みに失敗、バックアップから復旧を試みます: {ex.Message}", Models.LogLevel.Warning);

            // .bak からのフォールバック（NTFS 強制終了等で 0 バイト破損した場合の最後の砦）
            var bak = path + ".bak";
            if (File.Exists(bak))
            {
                try
                {
                    using var stream = File.OpenRead(bak);
                    var loaded = JsonSerializer.Deserialize(stream, JsonCodeGen.Default.Preferences);
                    if (loaded is not null)
                    {
                        Models.Logger.Log("バックアップから設定を復旧しました", Models.LogLevel.Warning);
                        return loaded;
                    }
                }
                catch (Exception bakEx)
                {
                    Models.Logger.Log($"バックアップからの復旧も失敗、デフォルト設定を使用: {bakEx.Message}", Models.LogLevel.Warning);
                }
            }

            return new Preferences();
        }
    }

    /// <summary>Git実行ファイルのパスを検出・設定する。未設定または存在しない場合に自動検出する。</summary>
    private void PrepareGit()
    {
        var path = Native.OS.GitExecutable;
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
            GitInstallPath = Native.OS.FindGitExecutable();
    }

    /// <summary>利用可能なシェル/ターミナルを自動検出して設定する。既に設定済みの場合はスキップ。</summary>
    private void PrepareShellOrTerminal()
    {
        if (_shellOrTerminalType >= 0)
            return;

        for (int i = 0; i < Models.ShellOrTerminal.Supported.Count; i++)
        {
            var shell = Models.ShellOrTerminal.Supported[i];
            if (Native.OS.TestShellOrTerminal(shell))
            {
                ShellOrTerminalType = i;
                break;
            }
        }
    }

    /// <summary>外部差分/マージツールの引数テンプレートが未設定の場合にデフォルト値を設定する。</summary>
    private static void PrepareExternalDiffMergeTool()
    {
        var mergerType = Native.OS.ExternalMergerType;
        if (mergerType > 0 && mergerType < Models.ExternalMerger.Supported.Count)
        {
            var merger = Models.ExternalMerger.Supported[mergerType];
            if (string.IsNullOrEmpty(Native.OS.ExternalDiffArgs))
                Native.OS.ExternalDiffArgs = merger.DiffCmd;
            if (string.IsNullOrEmpty(Native.OS.ExternalMergeArgs))
                Native.OS.ExternalMergeArgs = merger.MergeCmd;
        }
    }

    /// <summary>ワークスペースを初期化する。空の場合はDefaultワークスペースを作成する。</summary>
    private void PrepareWorkspaces()
    {
        if (Workspaces.Count == 0)
        {
            Workspaces.Add(new Workspace() { Name = "Default" });
            return;
        }

        // 起動時復元が無効なワークスペースのリポジトリ一覧をクリア
        foreach (var workspace in Workspaces)
        {
            if (!workspace.RestoreOnStartup)
            {
                workspace.Repositories.Clear();
                workspace.ActiveIdx = 0;
            }
        }
    }

    /// <summary>指定IDのノードをツリーから再帰的に検索する。</summary>
    private static RepositoryNode FindNodeRecursive(string id, List<RepositoryNode> collection)
    {
        foreach (var node in collection)
        {
            if (node.Id == id)
                return node;

            var sub = FindNodeRecursive(id, node.SubNodes);
            if (sub is not null)
                return sub;
        }

        return null;
    }

    /// <summary>指定ノードが属する親コレクションを再帰的に検索する。</summary>
    private static List<RepositoryNode> FindNodeContainer(RepositoryNode node, List<RepositoryNode> collection)
    {
        foreach (var sub in collection)
        {
            if (node == sub)
                return collection;

            var subCollection = FindNodeContainer(node, sub.SubNodes);
            if (subCollection is not null)
                return subCollection;
        }

        return null;
    }

    /// <summary>指定ノードをツリーから再帰的に削除する。</summary>
    private static bool RemoveNodeRecursive(RepositoryNode node, List<RepositoryNode> collection)
    {
        if (collection.Contains(node))
        {
            collection.Remove(node);
            return true;
        }

        foreach (var one in collection)
        {
            if (RemoveNodeRecursive(node, one.SubNodes))
                return true;
        }

        return false;
    }

    /// <summary>無効な（ディスク上に存在しない）リポジトリノードを再帰的に削除する。</summary>
    private static bool RemoveInvalidRepositoriesRecursive(List<RepositoryNode> collection)
    {
        bool changed = false;

        // 後ろからループしてインデックスの整合性を維持
        for (int i = collection.Count - 1; i >= 0; i--)
        {
            var node = collection[i];
            if (node.IsInvalid)
            {
                collection.RemoveAt(i);
                changed = true;
            }
            else if (!node.IsRepository)
            {
                changed |= RemoveInvalidRepositoriesRecursive(node.SubNodes);
            }
        }

        return changed;
    }

    /// <summary>システムのカルチャ情報からデフォルトロケールを自動検出する。</summary>
    private static string DetectDefaultLocale() => DetectLocale(System.Globalization.CultureInfo.CurrentUICulture);

    /// <summary>
    /// カルチャから、<see cref="Models.Locale.Supported"/> のキーに対応するロケールを決める。
    /// 候補は Supported から作るため、言語を追加しても固定リストとずれて自動検出から漏れることがない。
    /// カルチャ名（"ja-JP"）はハイフンをアンダースコアにして「ja_JP」の形でキーと照合する。
    /// 完全一致が無ければ、言語（"pt"・"fil" など）が同じ最初のキーを使う。中国語は繁体字圏だけ zh_TW、それ以外は zh_CN。
    /// どれにも当たらなければ en_US。
    /// </summary>
    internal static string DetectLocale(System.Globalization.CultureInfo culture)
    {
        var exact = culture.Name.Replace('-', '_');
        foreach (var locale in Models.Locale.Supported)
        {
            if (string.Equals(locale.Key, exact, StringComparison.Ordinal))
                return locale.Key;
        }

        var lang = culture.TwoLetterISOLanguageName;

        if (lang == "zh")
        {
            var name = culture.Name;
            if (name.Contains("Hant") || name.Contains("TW") || name.Contains("HK") || name.Contains("MO"))
                return "zh_TW";
            return "zh_CN";
        }

        foreach (var locale in Models.Locale.Supported)
        {
            // "ca_ES" のような「言語_地域」に加え、"sa"・"la" のように地域を持たないキーも言語だけで照合する
            if (string.Equals(locale.Key, lang, StringComparison.Ordinal) ||
                locale.Key.StartsWith(lang + "_", StringComparison.Ordinal))
                return locale.Key;
        }

        return "en_US";
    }

    // シングルトンインスタンス。volatile: IPC スレッド等の非 UI スレッドから Instance プロパティが
    // 同時アクセスされる場合に、PrepareGit() などの初期化を 2 回走らせて Native.OS.GitExecutable を
    // 上書きするレースを防ぐ。Instance ゲッタ側に Lock を入れる選択肢もあるが、初期化済の通常パスの
    // ホットパスを汚さないよう、volatile read + lock 二重チェックの方針を採用する。
    private static volatile Preferences _instance = null;
    // Instance 取得時の二重初期化防止ロック。
    private static readonly Lock s_instanceLock = new();
    private static readonly string s_detectedLocale = DetectDefaultLocale(); // 自動検出されたロケール
    private readonly Lock _saveLock = new();
    // 最後に自分が書き込んだ内容と書込み直後のファイル状態。null は未保存（必ず書き込む）。_saveLock 内でのみ読み書きする。
    private SavedSnapshot _lastSaved = null;

    /// <summary>システムから自動検出されたデフォルトロケール。</summary>
    internal static string DetectedLocale => s_detectedLocale;

    // _isLoading / _isReadonly は Save() のガードに使われる。Save は PropertyChanged から呼ばれ、
    // PropertyChanged は UI スレッドが基本だが、IPC や AutoFetchService 経由で別スレッドからの
    // SetProperty も発生しうるため、可視性を保証する volatile を付与する。
    private volatile bool _isLoading = true;                         // 設定読み込み中フラグ
    private volatile bool _isReadonly = true;                         // 読み取り専用フラグ
    private string _locale = "en_US";                                // UIロケール
    private string _theme = "Default";                               // カラーテーマ
    private string _themeOverrides = string.Empty;                   // テーマオーバーライド
    // 設定画面の ComboBox は単一フォント名を SelectedItem として扱うため、初期値もインストール済みの単一名に解決する。
    // カンマ区切り候補のままだと SelectedItem がリストに一致せず、設定画面でフォントが未選択表示になっていた。
    private string _defaultFontFamily = Models.InstalledFont.ResolveDefaultFont(s_detectedLocale);
    private string _monospaceFontFamily = Models.InstalledFont.ResolveMonospaceFont(s_detectedLocale);
    private double _defaultFontSize = 13;                            // デフォルトフォントサイズ
    private double _editorFontSize = 13;                             // エディタフォントサイズ
    private int _editorTabWidth = 4;                                 // エディタタブ幅
    private double _zoom = 1.0;                                      // ズーム倍率
    private LayoutInfo _layout = new();                              // レイアウト情報

    private int _maxHistoryCommits = 20000;                          // 最大履歴コミット数
    private int _subjectGuideLength = 50;                            // サブジェクトガイド文字数
    private bool _useFixedTabWidth = true;                           // 固定タブ幅 (true=200px固定[既定・旧仕様] / false=リポ名フィット・最大200px)
    private bool _useAutoHideScrollBars = true;                      // スクロールバー自動非表示
    private bool _useGitHubStyleAvatar = true;                       // GitHub形式アバター
    private bool _showChildren = false;                              // 子コミット表示

    private bool _check4UpdatesOnStartup = true;                     // 起動時アップデートチェック
    private bool _checkRepositoryStatusOnWelcome = true;             // Welcome 画面を開いたときのリポジトリ状態確認
    private string _ignoreUpdateTag = string.Empty;                  // 無視するアップデートタグ

    private bool _showTagsInGraph = true;                            // グラフにタグ表示
    private bool _useCompactBranchNamesInGraph = true;                // グラフでブランチ名コンパクト表示
    private bool _useTwoColumnsLayoutInHistories = false;            // 履歴2カラムレイアウト
    private bool _displayTimeAsPeriodInHistories = false;            // 経過期間表示
    private bool _useSideBySideDiff = false;                         // サイドバイサイド差分
    private bool _ignoreWhitespaceChangesInDiff = false;             // ホワイトスペース無視
    private bool _ignoreCRAtEOLInDiff = true;                        // 行末CR無視
    private bool _useSyntaxHighlighting = false;                     // シンタックスハイライト
    private bool _enableDiffViewWordWrap = false;                    // 差分ワードラップ
    private bool _showHiddenSymbolsInDiffView = false;               // 非表示文字表示
    private bool _useFullTextDiff = false;                           // 全文差分表示
    private int _lfsImageActiveIdx = 0;                              // LFS画像タブインデックス
    private int _imageDiffActiveIdx = 0;                             // 画像差分タブインデックス
    private bool _enableCompactFoldersInChangesTree = false;         // コンパクトフォルダ表示

    private Models.ChangeViewMode _unstagedChangeViewMode = Models.ChangeViewMode.List;   // 未ステージング変更表示モード
    private Models.ChangeViewMode _stagedChangeViewMode = Models.ChangeViewMode.List;     // ステージング済み変更表示モード
    private Models.ChangeViewMode _commitChangeViewMode = Models.ChangeViewMode.List;     // コミット変更表示モード
    private Models.ChangeViewMode _stashChangeViewMode = Models.ChangeViewMode.List;      // スタッシュ変更表示モード

    private string _gitDefaultCloneDir = string.Empty;               // デフォルトクローン先
    private string _globalSSHKey = string.Empty;                     // グローバルSSHキー
    private int _shellOrTerminalType = -1;                           // シェル/ターミナル種類
    private uint _statisticsSampleColor = 0xFF00FF00;                // 統計グラフサンプルカラー
}
