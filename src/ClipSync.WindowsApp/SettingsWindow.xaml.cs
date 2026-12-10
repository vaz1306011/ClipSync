using ClipSync.WindowsApp.Server;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace ClipSync.WindowsApp;

internal sealed record ConnectionStatus(bool ServerFailed, bool Connected, ClientContact? LastContact);

public partial class SettingsWindow : FluentWindow
{
    private readonly Action _showPairingQrCode;
    private readonly Func<AppConfig, Task> _applySettings;
    private readonly Func<ConnectionStatus> _getConnectionStatus;
    private readonly DispatcherTimer _connectionTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private AppConfig _savedConfig;
    private string _sharedKey;
    // Empty: the Downloads folder.
    private string _downloadFolder = "";
    private bool _showKey;
    private object?[] _savedValues;
    private bool _saving;
    private bool _allowClose;
    private bool _dialogOpen;
    private Task _dialogClosed = Task.CompletedTask;

    internal SettingsWindow(AppConfig config, Func<AppConfig, Task> applySettings, Action showPairingQrCode,
        Func<ConnectionStatus> getConnectionStatus, bool showIntro)
    {
        _showPairingQrCode = showPairingQrCode;
        _applySettings = applySettings;
        _getConnectionStatus = getConnectionStatus;
        _savedConfig = config;
        _sharedKey = config.SharedSecret;
        InitializeComponent();
        ShowValues(config);
        UpdateKeyDisplay();
        VersionText.Text = AppVersionText();
        ShortcutLinkBox.Text = PairingQrCode.ShortcutShareLink;
        using (var qr = PairingQrCode.GenerateImage(PairingQrCode.ShortcutShareLink))
            ShortcutQrImage.Source = QrCodeWindow.ToImageSource(qr);
        ThemePicker.SelectedIndex = (int)WindowTheme.Read(config);
        WindowTheme.Track(this, () => SelectedTheme);
        ThemePicker.SelectionChanged += ThemePicker_SelectionChanged;

        _savedValues = CaptureSettingsValues();
        AddHandler(System.Windows.Controls.Primitives.TextBoxBase.TextChangedEvent, new TextChangedEventHandler(OnSettingsEdited));
        AddHandler(Selector.SelectionChangedEvent, new SelectionChangedEventHandler(OnSettingsEdited));
        AddHandler(ToggleButton.CheckedEvent, new RoutedEventHandler(OnSettingsEdited));
        AddHandler(ToggleButton.UncheckedEvent, new RoutedEventHandler(OnSettingsEdited));

        UpdateConnectionStatus();
        _connectionTimer.Tick += (_, _) => UpdateConnectionStatus();
        _connectionTimer.Start();
        Closed += (_, _) => _connectionTimer.Stop();

        if (showIntro && !SystemParameters.HighContrast)
            PrepareFirstLaunchAnimation();
    }

    private void PrepareFirstLaunchAnimation()
    {
        var animation = new FirstLaunchAnimation(Background, SettingsTitleIcon);
        animation.Completed += Finish;
        IntroHost.Children.Add(animation);
        IntroHost.Visibility = Visibility.Visible;
        SettingsTitleIcon.Opacity = 0;
        ContentRendered += Start;
        PreviewKeyDown += Skip;
        Closed += OnClosed;

        void Start(object? sender, EventArgs e)
        {
            ContentRendered -= Start;
            animation.Start();
        }

        void Skip(object sender, System.Windows.Input.KeyEventArgs e) => Finish();

        void OnClosed(object? sender, EventArgs e) => Finish();

        void Finish()
        {
            animation.Stop();
            ContentRendered -= Start;
            PreviewKeyDown -= Skip;
            Closed -= OnClosed;
            SettingsTitleIcon.Opacity = 1;
            IntroHost.Visibility = Visibility.Collapsed;
            IntroHost.Children.Clear();
        }
    }

    /// <summary>The release version (stamped with -p:Version), without the build's commit hash.</summary>
    private static string AppVersionText()
    {
        var assembly = System.Reflection.Assembly.GetExecutingAssembly();
        if (assembly.GetName().Version == UpdateChecker.UnstampedVersion)
            return "ローカルビルド";
        var informational = System.Reflection.CustomAttributeExtensions
            .GetCustomAttribute<System.Reflection.AssemblyInformationalVersionAttribute>(assembly)?.InformationalVersion;
        return informational?.Split('+')[0] ?? assembly.GetName().Version?.ToString(3) ?? "不明";
    }

    private void OpenLink_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string url })
            OpenInBrowser(url);
    }

    private static void OpenInBrowser(string url) =>
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });

    private async void CheckUpdate_Click(object sender, RoutedEventArgs e)
    {
        var current = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
        CheckUpdateButton.IsEnabled = false;
        UpdateStatusText.Visibility = Visibility.Visible;
        UpdateStatusText.Text = "確認しています…";
        try
        {
            if (current is null || current == UpdateChecker.UnstampedVersion)
            {
                UpdateStatusText.Text = "ローカルビルドのため、更新は確認できません。";
                return;
            }

            if (await UpdateChecker.FetchLatestReleaseAsync() is not { } latest)
            {
                UpdateStatusText.Text = "更新を確認できませんでした。ネットワークの接続を確認してください。";
                return;
            }

            if (!UpdateChecker.IsNewer(latest.Tag, current))
            {
                UpdateStatusText.Text = "最新のバージョンです。";
                return;
            }

            UpdateStatusText.Text = $"新しいバージョン {latest.Tag} が公開されています。";
            if (await ShowDialogAsync("新しいバージョンがあります",
                    $"ClipSync {latest.Tag} が公開されています。ダウンロードページを開きますか？",
                    "開く", "閉じる", defaultButton: ContentDialogButton.Primary) == ContentDialogResult.Primary)
                OpenInBrowser(latest.Url);
        }
        finally
        {
            CheckUpdateButton.IsEnabled = true;
        }
    }

    private void UpdateConnectionStatus()
    {
        var status = _getConnectionStatus();
        var (color, text, detail) = status switch
        {
            { ServerFailed: true } => (System.Windows.Media.Brushes.Firebrick, "サーバーが起動していません",
                "「接続」でポート番号を確認してください。"),
            { Connected: true } => (System.Windows.Media.Brushes.ForestGreen, "接続中",
                status.LastContact is { } contact ? $"端末の IP アドレス: {contact.Address}" : ""),
            { LastContact: { } contact } => (System.Windows.Media.Brushes.Gray, "未接続",
                $"最後の通信: {contact.At:M/d HH:mm:ss}（{contact.Address}）"),
            _ => (System.Windows.Media.Brushes.Gray, "未接続",
                "iPhone でショートカットを実行すると、ここに接続状態が表示されます。")
        };

        ConnectionDot.Fill = color;
        ConnectionStateText.Text = text;
        ConnectionDetailText.Text = detail;
    }

    private void ShowValues(AppConfig config)
    {
        StartOnSignInBox.IsChecked = config.StartOnSignIn;
        SilentStartBox.IsChecked = config.SilentStart;
        DoubleClickActionPicker.SelectedIndex = Math.Clamp(config.TrayDoubleClickAction, 0, 1);
        SyncPausedBox.IsChecked = config.SyncPaused || !config.SyncEnabled;
        SyncTextBox.IsChecked = config.SyncText;
        SyncImagesBox.IsChecked = config.SyncImages;
        SyncFilesBox.IsChecked = config.SyncFiles;
        IgnoreLocalFilesBox.IsChecked = config.IgnoreLocalFiles;
        CopyOtpAutomaticallyBox.IsChecked = config.CopyOtpAutomatically;
        DetectOtpBox.IsChecked = config.DetectOtp;
        NormalizeOtpBox.IsChecked = config.NormalizeOtp;
        ExcludeOtpUrlsBox.IsChecked = config.ExcludeOtpUrls;
        NotificationModePicker.SelectedIndex = Math.Clamp(config.OtpNotificationMode, 0, 2);
        PopupSecondsBox.Text = config.OtpPopupSeconds.ToString();
        FileLimitBox.Text = config.FileLimitMb.ToString();
        PortBox.Text = config.Port.ToString();
        KeywordsBox.Text = config.OtpKeywords;
        PatternBox.Text = config.OtpPattern;
        _downloadFolder = config.DownloadFolder;
        DownloadFolderText.Text = config.DownloadFolderPath;
    }

    private object?[] CaptureSettingsValues() =>
    [
        ThemePicker.SelectedIndex, StartOnSignInBox.IsChecked, SyncPausedBox.IsChecked,
        SyncTextBox.IsChecked, SyncImagesBox.IsChecked, SyncFilesBox.IsChecked,
        FileLimitBox.Text.Trim(), IgnoreLocalFilesBox.IsChecked, NotificationModePicker.SelectedIndex,
        CopyOtpAutomaticallyBox.IsChecked, PopupSecondsBox.Text.Trim(), DetectOtpBox.IsChecked,
        KeywordsBox.Text, PatternBox.Text.Trim(), NormalizeOtpBox.IsChecked, ExcludeOtpUrlsBox.IsChecked,
        PortBox.Text.Trim(), _sharedKey, DoubleClickActionPicker.SelectedIndex, SilentStartBox.IsChecked,
        _downloadFolder
    ];

    private void OnSettingsEdited(object sender, RoutedEventArgs e) => UpdateApplyButton();

    private bool HasChanges => !CaptureSettingsValues().SequenceEqual(_savedValues);

    private void UpdateApplyButton() => ApplyButton.IsEnabled = HasChanges;

    // What the window shows now, which may not be applied yet.
    internal ThemeSetting SelectedTheme => (ThemeSetting)Math.Max(ThemePicker.SelectedIndex, 0);

    private void ThemePicker_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        WindowTheme.Apply(Resources, WindowTheme.Resolve(SelectedTheme));

    private void ShowPairingQrCode_Click(object sender, RoutedEventArgs e)
    {
        if (_sharedKey != _savedConfig.SharedSecret || PortBox.Text.Trim() != _savedConfig.Port.ToString())
        {
            ShowNotice("新しい接続情報で QR コードを作るには、先に「適用」を押してください。");
            return;
        }

        _showPairingQrCode();
    }

    private void ChooseDownloadFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = "ダウンロード先を選択",
            InitialDirectory = DownloadFolderText.Text,
        };
        if (dialog.ShowDialog(this) != true)
            return;

        // Choosing Downloads goes back to the default, which follows the folder if it moves.
        var isDefault = string.Equals(dialog.FolderName, NativeMethods.DownloadsFolder(), StringComparison.OrdinalIgnoreCase);
        _downloadFolder = isDefault ? "" : dialog.FolderName;
        DownloadFolderText.Text = dialog.FolderName;
        UpdateApplyButton();
    }

    private void ShowKey_Click(object sender, RoutedEventArgs e)
    {
        _showKey = !_showKey;
        UpdateKeyDisplay();
    }

    private void UpdateKeyDisplay()
    {
        bool show = _showKey;
        var action = show ? "共有キーを隠す" : "共有キーを表示";
        ShowKeyIcon.Symbol = show ? SymbolRegular.EyeOff24 : SymbolRegular.Eye24;
        ShowKeyButton.ToolTip = action;
        System.Windows.Automation.AutomationProperties.SetName(ShowKeyButton, action);
        MaskedKeyBox.Password = _sharedKey;
        VisibleKeyBox.Text = show ? _sharedKey : "";
        MaskedKeyBox.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
        VisibleKeyBox.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void RegenerateKey_Click(object sender, RoutedEventArgs e)
    {
        if (await ShowDialogAsync("共有キーを再生成しますか？",
                "適用すると、接続済みの端末は再ペアリングが必要になります。",
                "再生成", "キャンセル") == ContentDialogResult.Primary)
        {
            _sharedKey = AppConfig.GenerateSecret();
            UpdateKeyDisplay();
            UpdateApplyButton();
        }
    }

    private async void ResetSettings_Click(object sender, RoutedEventArgs e)
    {
        if (await ShowDialogAsync("設定を初期値に戻しますか？",
                "ポート番号を含むすべての設定を初期値に戻します。共有キーは変わりません。",
                "初期値に戻す", "キャンセル") != ContentDialogResult.Primary)
            return;

        // Only fills in the window, so Cancel still backs out. The shared key
        // stays: it identifies the paired devices and has no default.
        var defaults = new AppConfig();
        ShowValues(defaults);
        ThemePicker.SelectedIndex = (int)ThemeSetting.System;
        UpdateApplyButton();
    }

    private void TestPattern_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(PatternBox.Text))
        {
            ShowNotice("追加の正規表現を入力してください。");
            return;
        }

        try
        {
            OtpExtractor.ValidatePatterns(PatternBox.Text);
            var config = _savedConfig.Copy();
            config.NormalizeOtp = NormalizeOtpBox.IsChecked == true;
            config.ExcludeOtpUrls = ExcludeOtpUrlsBox.IsChecked == true;
            var text = OtpExtractor.Prepare(PatternSampleBox.Text, config);

            var skipped = "";
            var result = OtpExtractor.ExtractByRules(text, PatternBox.Text,
                (line, ex) => skipped += $"\n{line} 行目は処理に時間がかかりすぎるため飛ばされます。");
            ShowNotice((result is { } found
                ? $"{found.Line} 行目のルールを使用\n一致: {found.Match.Value}\n認証コード: {found.Code}"
                : "どのルールからも認証コードを取り出せないため、標準の検出が使われます。") + skipped);
        }
        catch (ArgumentException ex)
        {
            ShowNotice(ex.Message);
        }
    }

    private AppConfig ReadSettings()
    {
        // Start from the file, so hand-edited settings this window doesn't show
        // (APNs, relay) survive even if they haven't been reloaded.
        var next = AppConfig.LoadOrCreate();
        next.StartOnSignIn = StartOnSignInBox.IsChecked == true;
        next.SilentStart = SilentStartBox.IsChecked == true;
        next.TrayDoubleClickAction = DoubleClickActionPicker.SelectedIndex;
        next.SyncPaused = SyncPausedBox.IsChecked == true;
        next.SyncEnabled = true;
        next.SyncText = SyncTextBox.IsChecked == true;
        next.SyncImages = SyncImagesBox.IsChecked == true;
        next.SyncFiles = SyncFilesBox.IsChecked == true;
        next.IgnoreLocalFiles = IgnoreLocalFilesBox.IsChecked == true;
        next.CopyOtpAutomatically = CopyOtpAutomaticallyBox.IsChecked == true;
        next.DetectOtp = DetectOtpBox.IsChecked == true;
        next.NormalizeOtp = NormalizeOtpBox.IsChecked == true;
        next.ExcludeOtpUrls = ExcludeOtpUrlsBox.IsChecked == true;
        next.Theme = (int)SelectedTheme;
        next.DarkTheme = null;
        next.OtpNotificationMode = NotificationModePicker.SelectedIndex;
        next.OtpPopupSeconds = ReadNumber(PopupSecondsBox.Text, 1, 3600, "コードボタンの表示時間");
        next.FileLimitMb = ReadNumber(FileLimitBox.Text, 0, int.MaxValue, "サイズ上限");
        next.Port = ReadNumber(PortBox.Text, 1, 65535, "ポート番号");
        next.OtpKeywords = KeywordsBox.Text;
        next.OtpPattern = PatternBox.Text.Trim();
        OtpExtractor.ValidatePatterns(PatternBox.Text);
        next.SharedSecret = _sharedKey;
        next.DownloadFolder = _downloadFolder;
        return next;
    }

    private static int ReadNumber(string input, int min, int max, string label)
    {
        if (!int.TryParse(input, out int value) || value < min || value > max)
            throw new ArgumentException($"{label}には {min}〜{max} の整数を入力してください。");
        return value;
    }

    private async Task<bool> SaveAsync()
    {
        if (_saving)
            return false;
        if (!HasChanges)
            return true;

        _saving = true;
        string error;
        try
        {
            var next = ReadSettings();
            ((FrameworkElement)Content).IsEnabled = false;
            await _applySettings(next);
            _savedConfig = next;
            _savedValues = CaptureSettingsValues();
            UpdateApplyButton();
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
        }
        finally
        {
            ((FrameworkElement)Content).IsEnabled = true;
            _saving = false;
        }

        // Shown once the window is enabled again, since the dialog lives inside it.
        await ShowDialogAsync("設定を保存できませんでした", error, null, "OK");
        return false;
    }

    private async void Apply_Click(object sender, RoutedEventArgs e) => await SaveAsync();

    private async void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (await SaveAsync())
        {
            CloseWithoutSaving();
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => CloseWithoutSaving();

    // Close, unlike DialogResult, is safe if the window is already gone, which
    // happens when the app exits while a save is in progress.
    internal void CloseWithoutSaving()
    {
        _allowClose = true;
        Close();
    }

    internal bool HasPendingWork => _saving || _dialogOpen || HasChanges;

    protected override async void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (e.Cancel || _allowClose)
            return;

        if (_saving || _dialogOpen)
        {
            e.Cancel = true;
            return;
        }

        if (!HasChanges)
            return;

        // The dialog can't block Closing, so cancel now and close again once answered.
        e.Cancel = true;
        var answer = await ShowDialogAsync("変更を保存しますか？", "保存しない場合、変更は失われます。",
            "保存", "キャンセル", "保存しない", ContentDialogButton.Primary);
        if (answer == ContentDialogResult.Secondary || answer == ContentDialogResult.Primary && await SaveAsync())
            CloseWithoutSaving();
    }

    // Waits its turn instead of being dropped when another dialog is still open.
    private async void ShowNotice(string message)
    {
        while (_dialogOpen)
        {
            // Only waiting for it to close: its own result or failure is not ours.
            await _dialogClosed.ContinueWith(_ => { }, TaskScheduler.Default);
        }

        await ShowDialogAsync(Title, message, null, "OK");
    }

    /// <summary>
    /// Shows a dialog inside the window, so it matches the window's theme.
    /// Buttons whose text is null are hidden.
    /// </summary>
    private async Task<ContentDialogResult> ShowDialogAsync(string title, string message, string? primaryButton,
        string closeButton, string? secondaryButton = null, ContentDialogButton defaultButton = ContentDialogButton.Close)
    {
        if (_dialogOpen)
            return ContentDialogResult.None;

        var dialog = new ContentDialog(DialogHost)
        {
            Title = title,
            Content = new System.Windows.Controls.TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
            PrimaryButtonText = primaryButton ?? "",
            SecondaryButtonText = secondaryButton ?? "",
            CloseButtonText = closeButton,
            DefaultButton = defaultButton,
        };

        _dialogOpen = true;
        try
        {
            var shown = dialog.ShowAsync();
            _dialogClosed = shown;
            return await shown;
        }
        finally
        {
            _dialogOpen = false;
        }
    }
}
