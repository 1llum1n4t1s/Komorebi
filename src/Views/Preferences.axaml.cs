// nullable 移行未実施。1 ファイルずつ null 注釈を入れてこの 2 行を削除していく。
#nullable disable warnings
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace Komorebi.Views;

/// <summary>
/// 環境設定画面のコードビハインド。
/// </summary>
public partial class Preferences : ChromelessWindow
{
    private readonly Models.PickedPaths _pickedPaths = new();

    /// <summary>
    /// gitのデフォルトユーザー名（user.name）。
    /// </summary>
    public string DefaultUser
    {
        get;
        set;
    }

    /// <summary>
    /// gitのデフォルトメールアドレス（user.email）。
    /// </summary>
    public string DefaultEmail
    {
        get;
        set;
    }

    /// <summary>
    /// 改行コード変換モード（core.autocrlf）のスタイルプロパティ。
    /// </summary>
    public static readonly StyledProperty<Models.CRLFMode> CRLFModeProperty =
        AvaloniaProperty.Register<Preferences, Models.CRLFMode>(nameof(CRLFMode));

    /// <summary>
    /// 改行コード変換モードを取得・設定する。
    /// </summary>
    public Models.CRLFMode CRLFMode
    {
        get => GetValue(CRLFModeProperty);
        set => SetValue(CRLFModeProperty, value);
    }

    /// <summary>
    /// CRLF強制変換（core.eol=crlf）のスタイルプロパティ。
    /// </summary>
    public static readonly StyledProperty<bool> ForceEOLCRLFProperty =
        AvaloniaProperty.Register<Preferences, bool>(nameof(ForceEOLCRLF));

    /// <summary>
    /// core.eol=crlf: コミット時・チェックアウト時に両方CRLFに変換する。
    /// ONにすると自動CRLF変換（core.autocrlf）はFALSEに強制される。
    /// </summary>
    public bool ForceEOLCRLF
    {
        get => GetValue(ForceEOLCRLFProperty);
        set => SetValue(ForceEOLCRLFProperty, value);
    }

    /// <summary>
    /// フェッチ時にプルーンを実行するかどうか（fetch.prune）。
    /// </summary>
    public bool EnablePruneOnFetch
    {
        get;
        set;
    }

    /// <summary>
    /// Gitバージョン文字列のスタイルプロパティ。
    /// </summary>
    public static readonly StyledProperty<string> GitVersionProperty =
        AvaloniaProperty.Register<Preferences, string>(nameof(GitVersion));

    /// <summary>
    /// Gitバージョン文字列を取得・設定する。
    /// </summary>
    public string GitVersion
    {
        get => GetValue(GitVersionProperty);
        set => SetValue(GitVersionProperty, value);
    }

    /// <summary>
    /// Gitバージョン警告を表示するかどうかのスタイルプロパティ。
    /// </summary>
    public static readonly StyledProperty<bool> ShowGitVersionWarningProperty =
        AvaloniaProperty.Register<Preferences, bool>(nameof(ShowGitVersionWarning));

    /// <summary>
    /// Gitバージョン警告を表示するかどうかを取得・設定する。最小バージョン未満でtrue。
    /// </summary>
    public bool ShowGitVersionWarning
    {
        get => GetValue(ShowGitVersionWarningProperty);
        set => SetValue(ShowGitVersionWarningProperty, value);
    }

    /// <summary>
    /// GPGによるコミット署名を有効にするかどうか（commit.gpgsign）。
    /// </summary>
    public bool EnableGPGCommitSigning
    {
        get;
        set;
    }

    /// <summary>
    /// GPGによるタグ署名を有効にするかどうか（tag.gpgsign）。
    /// </summary>
    public bool EnableGPGTagSigning
    {
        get;
        set;
    }

    /// <summary>
    /// GPGフォーマット（openpgp/x509/ssh）のスタイルプロパティ。
    /// </summary>
    public static readonly StyledProperty<Models.GPGFormat> GPGFormatProperty =
        AvaloniaProperty.Register<Preferences, Models.GPGFormat>(nameof(GPGFormat), Models.GPGFormat.Supported[0]);

    /// <summary>
    /// GPGフォーマットを取得・設定する。
    /// </summary>
    public Models.GPGFormat GPGFormat
    {
        get => GetValue(GPGFormatProperty);
        set => SetValue(GPGFormatProperty, value);
    }

    /// <summary>
    /// GPG実行ファイルパスのスタイルプロパティ。
    /// </summary>
    public static readonly StyledProperty<string> GPGExecutableFileProperty =
        AvaloniaProperty.Register<Preferences, string>(nameof(GPGExecutableFile));

    /// <summary>
    /// GPG実行ファイルパスを取得・設定する。
    /// </summary>
    public string GPGExecutableFile
    {
        get => GetValue(GPGExecutableFileProperty);
        set => SetValue(GPGExecutableFileProperty, value);
    }

    /// <summary>
    /// GPG署名鍵のID（user.signingkey）。
    /// </summary>
    public string GPGUserKey
    {
        get;
        set;
    }

    /// <summary>
    /// HTTPS SSL証明書検証を有効にするかどうか（http.sslverify）。
    /// </summary>
    public bool EnableHTTPSSLVerify
    {
        get;
        set;
    } = false;

    /// <summary>
    /// 選択中のOpenAIサービスのスタイルプロパティ。
    /// </summary>
    public static readonly StyledProperty<AI.Service> SelectedOpenAIServiceProperty =
        AvaloniaProperty.Register<Preferences, AI.Service>(nameof(SelectedOpenAIService));

    /// <summary>
    /// 選択中のOpenAIサービスを取得・設定する。
    /// </summary>
    public AI.Service SelectedOpenAIService
    {
        get => GetValue(SelectedOpenAIServiceProperty);
        set => SetValue(SelectedOpenAIServiceProperty, value);
    }

    /// <summary>
    /// 選択中のカスタムアクションのスタイルプロパティ。
    /// </summary>
    public static readonly StyledProperty<Models.CustomAction> SelectedCustomActionProperty =
        AvaloniaProperty.Register<Preferences, Models.CustomAction>(nameof(SelectedCustomAction));

    /// <summary>
    /// 選択中のカスタムアクションを取得・設定する。
    /// </summary>
    public Models.CustomAction SelectedCustomAction
    {
        get => GetValue(SelectedCustomActionProperty);
        set => SetValue(SelectedCustomActionProperty, value);
    }

    /// <summary>
    /// コンストラクタ。コンポーネントを初期化する。
    /// </summary>
    public Preferences()
    {
        var pref = ViewModels.Preferences.Instance;
        DataContext = pref;
        CloseOnESC = true;

        if (pref.IsGitConfigured())
        {
            var config = new Commands.Config(null).ReadAll();

            if (config.TryGetValue("user.name", out var name))
                DefaultUser = name;
            if (config.TryGetValue("user.email", out var email))
                DefaultEmail = email;
            if (config.TryGetValue("user.signingkey", out var signingKey))
                GPGUserKey = signingKey;
            if (config.TryGetValue("core.autocrlf", out var crlf))
                CRLFMode = Models.CRLFMode.Supported.Find(x => x.Value == crlf);
            else
                CRLFMode = Models.CRLFMode.Supported.Find(x => x.Value == (OperatingSystem.IsWindows() ? "true" : "false"));
            if (config.TryGetValue("core.eol", out var eol))
                ForceEOLCRLF = eol == "crlf";
            if (config.TryGetValue("fetch.prune", out var pruneOnFetch))
                EnablePruneOnFetch = (pruneOnFetch == "true");
            if (config.TryGetValue("commit.gpgsign", out var gpgCommitSign))
                EnableGPGCommitSigning = (gpgCommitSign == "true");
            if (config.TryGetValue("tag.gpgsign", out var gpgTagSign))
                EnableGPGTagSigning = (gpgTagSign == "true");
            if (config.TryGetValue("gpg.format", out var gpgFormat))
                GPGFormat = Models.GPGFormat.Supported.Find(x => x.Value == gpgFormat) ?? Models.GPGFormat.Supported[0];

            if (GPGFormat.Value == "openpgp" && config.TryGetValue("gpg.program", out var openpgp))
                GPGExecutableFile = openpgp;
            else if (config.TryGetValue($"gpg.{GPGFormat.Value}.program", out var gpgProgram))
                GPGExecutableFile = gpgProgram;

            if (config.TryGetValue("http.sslverify", out var sslVerify))
                EnableHTTPSSLVerify = sslVerify == "true";
            else
                EnableHTTPSSLVerify = true;
        }

        UpdateGitVersion();
        InitializeComponent();
    }

    /// <summary>
    /// プロパティが変更された際の処理。
    /// </summary>
    protected override async void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == ForceEOLCRLFProperty && ForceEOLCRLF)
            CRLFMode = Models.CRLFMode.Supported.Find(x => x.Value == "false");

        if (change.Property == GPGFormatProperty)
        {
            var config = await new Commands.Config(null).ReadAllAsync();
            if (GPGFormat.Value == "openpgp" && config.TryGetValue("gpg.program", out var openpgp))
                GPGExecutableFile = openpgp;
            else if (config.TryGetValue($"gpg.{GPGFormat.Value}.program", out var gpgProgram))
                GPGExecutableFile = gpgProgram;
        }
    }

    /// <summary>
    /// ウィンドウが閉じられる際の処理。
    /// </summary>
    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);

        if (Design.IsDesignMode)
            return;

        var config = await new Commands.Config(null).ReadAllAsync();
        await SetIfChangedAsync(config, "user.name", DefaultUser, "");
        await SetIfChangedAsync(config, "user.email", DefaultEmail, "");
        await SetIfChangedAsync(config, "user.signingkey", GPGUserKey, "");
        await SetIfChangedAsync(config, "core.eol", ForceEOLCRLF ? "crlf" : "", "");
        await SetIfChangedAsync(config, "core.autocrlf", CRLFMode?.Value, OperatingSystem.IsWindows() ? "true" : "false");
        await SetIfChangedAsync(config, "fetch.prune", EnablePruneOnFetch ? "true" : "false", "false");
        await SetIfChangedAsync(config, "commit.gpgsign", EnableGPGCommitSigning ? "true" : "false", "false");
        await SetIfChangedAsync(config, "tag.gpgsign", EnableGPGTagSigning ? "true" : "false", "false");
        await SetIfChangedAsync(config, "http.sslverify", EnableHTTPSSLVerify ? "" : "false", "");
        await SetIfChangedAsync(config, "gpg.format", GPGFormat.Value, "openpgp");

        if (!GPGFormat.Value.Equals("ssh", StringComparison.Ordinal))
        {
            var oldGPG = string.Empty;
            if (GPGFormat.Value == "openpgp" && config.TryGetValue("gpg.program", out var openpgp))
                oldGPG = openpgp;
            else if (config.TryGetValue($"gpg.{GPGFormat.Value}.program", out var gpgProgram))
                oldGPG = gpgProgram;

            bool changed = false;
            if (!string.IsNullOrEmpty(oldGPG))
                changed = oldGPG != GPGExecutableFile;
            else if (!string.IsNullOrEmpty(GPGExecutableFile))
                changed = true;

            if (changed)
                await new Commands.Config(null).SetAsync($"gpg.{GPGFormat.Value}.program", _pickedPaths.Trim(GPGExecutableFile));
        }

        ViewModels.Preferences.Instance.Save();
    }

    /// <summary>
    /// GitExecutableの選択処理を行う。
    /// </summary>
    private async void SelectGitExecutable(object _, RoutedEventArgs e)
    {
        var pattern = OperatingSystem.IsWindows() ? "git.exe" : "git";
        var options = new FilePickerOpenOptions()
        {
            FileTypeFilter = [new FilePickerFileType("Git Executable") { Patterns = [pattern] }],
            AllowMultiple = false,
        };

        try
        {
            var selected = await StorageProvider.OpenFilePickerAsync(options);
            if (selected is { Count: 1 })
            {
                ViewModels.Preferences.Instance.GitInstallPath = selected[0].Path.LocalPath;
                UpdateGitVersion();
            }
        }
        catch (Exception ex)
        {
            // Preferences モーダル内なので親ウィンドウの通知バナーではなく Alert 子モーダルで表示する
            await new Alert().ShowAsync(this, App.Text("Error.FailedToSelectGitExe", ex.Message), true);
        }

        e.Handled = true;
    }

    /// <summary>
    /// DefaultCloneDirの選択処理を行う。
    /// </summary>
    private async void SelectDefaultCloneDir(object _, RoutedEventArgs e)
    {
        var options = new FolderPickerOpenOptions() { AllowMultiple = false };
        try
        {
            var selected = await StorageProvider.OpenFolderPickerAsync(options);
            if (selected.Count == 1)
            {
                var folder = selected[0];
                var folderPath = folder is { Path: { IsAbsoluteUri: true } path } ? path.LocalPath : folder?.Path.ToString();
                ViewModels.Preferences.Instance.GitDefaultCloneDir = folderPath;

                if (!string.IsNullOrEmpty(folderPath))
                    await ViewModels.ScanRepositories.ScanDirectoryAsync(folderPath);
            }
        }
        catch (Exception ex)
        {
            // Preferences モーダル内なので親ウィンドウの通知バナーではなく Alert 子モーダルで表示する
            await new Alert().ShowAsync(this, App.Text("Error.FailedToSelectCloneDir", ex.Message), true);
        }

        e.Handled = true;
    }

    /// <summary>
    /// GPGExecutableの選択処理を行う。
    /// </summary>
    private async void SelectGPGExecutable(object _, RoutedEventArgs e)
    {
        List<string> patterns = [];
        if (OperatingSystem.IsWindows())
            patterns.Add($"{GPGFormat.Program}.exe");
        else
            patterns.Add(GPGFormat.Program);

        var options = new FilePickerOpenOptions()
        {
            FileTypeFilter = [new FilePickerFileType("GPG Program") { Patterns = patterns }],
            AllowMultiple = false,
        };

        try
        {
            var selected = await StorageProvider.OpenFilePickerAsync(options);
            if (selected is { Count: 1 })
                GPGExecutableFile = _pickedPaths.Keep(selected[0].Path.LocalPath);
        }
        catch (Exception ex)
        {
            // Preferences モーダル内なので親ウィンドウの通知バナーではなく Alert 子モーダルで表示する
            await new Alert().ShowAsync(this, App.Text("Error.FailedToSelectGpg", ex.Message), true);
        }

        e.Handled = true;
    }

    /// <summary>
    /// ShellOrTerminalの選択処理を行う。
    /// </summary>
    private async void SelectShellOrTerminal(object _, RoutedEventArgs e)
    {
        var type = ViewModels.Preferences.Instance.ShellOrTerminalType;
        if (type == -1)
            return;

        var shell = Models.ShellOrTerminal.Supported[type];
        var options = new FilePickerOpenOptions() { AllowMultiple = false };
        if (shell.Type != "custom")
        {
            options = new FilePickerOpenOptions()
            {
                FileTypeFilter = [new FilePickerFileType(shell.Name) { Patterns = shell.Exec.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) }],
                AllowMultiple = false,
            };
        }

        try
        {
            var selected = await StorageProvider.OpenFilePickerAsync(options);
            if (selected is { Count: 1 })
                ViewModels.Preferences.Instance.ShellOrTerminalPath = selected[0].Path.LocalPath;
        }
        catch (Exception ex)
        {
            // Preferences モーダル内なので親ウィンドウの通知バナーではなく Alert 子モーダルで表示する
            await new Alert().ShowAsync(this, App.Text("Error.FailedToSelectTerminal", ex.Message), true);
        }

        e.Handled = true;
    }

    /// <summary>
    /// ExternalMergeToolの選択処理を行う。
    /// </summary>
    private async void SelectExternalMergeTool(object _, RoutedEventArgs e)
    {
        var type = ViewModels.Preferences.Instance.ExternalMergeToolType;
        if (type <= 0 || type >= Models.ExternalMerger.Supported.Count)
        {
            ViewModels.Preferences.Instance.ExternalMergeToolType = 0;
            e.Handled = true;
            return;
        }

        var tool = Models.ExternalMerger.Supported[type];
        var options = new FilePickerOpenOptions()
        {
            FileTypeFilter = [new FilePickerFileType(tool.Name) { Patterns = tool.GetPatternsToFindExecFile() }],
            AllowMultiple = false,
        };

        try
        {
            var selected = await StorageProvider.OpenFilePickerAsync(options);
            if (selected is { Count: 1 })
                ViewModels.Preferences.Instance.ExternalMergeToolPath = selected[0].Path.LocalPath;
        }
        catch (Exception ex)
        {
            // Preferences モーダル内なので親ウィンドウの通知バナーではなく Alert 子モーダルで表示する
            await new Alert().ShowAsync(this, App.Text("Error.FailedToSelectMergeTool", ex.Message), true);
        }

        e.Handled = true;
    }

    /// <summary>
    /// SetIfChangedAsyncの処理を行う。
    /// </summary>
    private static async Task SetIfChangedAsync(Dictionary<string, string> cached, string key, string value, string defValue)
    {
        bool changed = false;
        if (cached.TryGetValue(key, out var old))
            changed = old != value;
        else if (!string.IsNullOrEmpty(value) && value != defValue)
            changed = true;

        if (changed)
            await new Commands.Config(null).SetAsync(key, value?.Trim());
    }

    /// <summary>
    /// UseNativeWindowFrameChangedイベントのハンドラ。
    /// </summary>
    private async void OnUseNativeWindowFrameChanged(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox box)
        {
            ViewModels.Preferences.Instance.UseSystemWindowFrame = box.IsChecked == true;
            await App.ShowDialog(new ConfirmRestart());
        }

        e.Handled = true;
    }

    /// <summary>
    /// GitInstallPathChangedイベントのハンドラ。
    /// </summary>
    private void OnGitInstallPathChanged(object sender, TextChangedEventArgs e)
    {
        UpdateGitVersion();
    }

    /// <summary>
    /// AddOpenAIServiceイベントのハンドラ。
    /// </summary>
    private void OnAddOpenAIService(object sender, RoutedEventArgs e)
    {
        var service = new AI.Service() { Name = "Unnamed Service" };
        ViewModels.Preferences.Instance.OpenAIServices.Add(service);
        SelectedOpenAIService = service;

        e.Handled = true;
    }

    /// <summary>
    /// RemoveSelectedOpenAIServiceイベントのハンドラ。
    /// </summary>
    private void OnRemoveSelectedOpenAIService(object sender, RoutedEventArgs e)
    {
        if (SelectedOpenAIService is null)
            return;

        ViewModels.Preferences.Instance.OpenAIServices.Remove(SelectedOpenAIService);
        SelectedOpenAIService = null;
        e.Handled = true;
    }

    /// <summary>
    /// AddCustomActionイベントのハンドラ。
    /// </summary>
    private void OnAddCustomAction(object sender, RoutedEventArgs e)
    {
        var action = new Models.CustomAction() { Name = "Unnamed Action (Global)" };
        ViewModels.Preferences.Instance.CustomActions.Add(action);
        SelectedCustomAction = action;

        e.Handled = true;
    }

    /// <summary>
    /// ExecutableForCustomActionの選択処理を行う。
    /// </summary>
    private async void SelectExecutableForCustomAction(object sender, RoutedEventArgs e)
    {
        var options = new FilePickerOpenOptions()
        {
            FileTypeFilter = [new FilePickerFileType("Executable file(script)") { Patterns = ["*"] }],
            AllowMultiple = false,
        };

        try
        {
            var selected = await StorageProvider.OpenFilePickerAsync(options);
            if (selected is { Count: 1 } && sender is Button { DataContext: Models.CustomAction action })
                action.Executable = selected[0].Path.LocalPath;
        }
        catch (Exception ex)
        {
            // Preferences モーダル内なので親ウィンドウの通知バナーではなく Alert 子モーダルで表示する
            await new Alert().ShowAsync(this, App.Text("Error.FailedToSelectCustomAction", ex.Message), true);
        }

        e.Handled = true;
    }

    /// <summary>
    /// RemoveSelectedCustomActionイベントのハンドラ。
    /// </summary>
    private void OnRemoveSelectedCustomAction(object sender, RoutedEventArgs e)
    {
        if (SelectedCustomAction is null)
            return;

        ViewModels.Preferences.Instance.CustomActions.Remove(SelectedCustomAction);
        SelectedCustomAction = null;
        e.Handled = true;
    }

    /// <summary>
    /// MoveSelectedCustomActionUpイベントのハンドラ。
    /// </summary>
    private void OnMoveSelectedCustomActionUp(object sender, RoutedEventArgs e)
    {
        if (SelectedCustomAction is null)
            return;

        var idx = ViewModels.Preferences.Instance.CustomActions.IndexOf(SelectedCustomAction);
        if (idx > 0)
            ViewModels.Preferences.Instance.CustomActions.Move(idx - 1, idx);

        e.Handled = true;
    }

    /// <summary>
    /// MoveSelectedCustomActionDownイベントのハンドラ。
    /// </summary>
    private void OnMoveSelectedCustomActionDown(object sender, RoutedEventArgs e)
    {
        if (SelectedCustomAction is null)
            return;

        var idx = ViewModels.Preferences.Instance.CustomActions.IndexOf(SelectedCustomAction);
        if (idx < ViewModels.Preferences.Instance.CustomActions.Count - 1)
            ViewModels.Preferences.Instance.CustomActions.Move(idx + 1, idx);

        e.Handled = true;
    }

    /// <summary>
    /// EditCustomActionControlsの処理を行う。
    /// </summary>
    private async void EditCustomActionControls(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: Models.CustomAction act })
            return;

        var dialog = new ConfigureCustomActionControls()
        {
            DataContext = new ViewModels.ConfigureCustomActionControls(act.Controls)
        };

        await dialog.ShowDialog(this);
        e.Handled = true;
    }

    /// <summary>
    /// UpdateGitVersionの処理を行う。
    /// </summary>
    private void UpdateGitVersion()
    {
        GitVersion = Native.OS.GitVersionString;
        ShowGitVersionWarning = !string.IsNullOrEmpty(GitVersion) && Native.OS.GitVersion < Models.GitVersions.MINIMAL;
    }
}
