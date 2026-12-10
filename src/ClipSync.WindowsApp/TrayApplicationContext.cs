using ClipSync.WindowsApp.Server;
using Microsoft.Win32;
using System.Diagnostics;
using System.Reflection;
using Microsoft.Toolkit.Uwp.Notifications;

namespace ClipSync.WindowsApp;

/// <summary>
/// Runs ClipSync with no main window: a tray icon plus the embedded server
/// and clipboard watcher, wired together so a change on either side syncs the other.
/// </summary>
internal sealed class TrayApplicationContext : ApplicationContext
{
    private readonly NotifyIcon _trayIcon;
    private readonly ClipboardWatcher _clipboardWatcher;
    private readonly ToolStripMenuItem _portMenuItem;
    private readonly SynchronizationContext _uiContext;

    private volatile AppConfig _config;
    private readonly SemaphoreSlim _settingsLock = new(1);
    private Task _serverStart;
    private SettingsWindow? _settingsWindow;
    private QrCodeWindow? _qrCodeWindow;
    private bool _showSettingsAfterQr;
    private bool _exitRequested;
    private bool _exitInProgress;
    private ClipboardStore _store;
    private PushNotificationService _pushService;
    private ClipSyncServer _server;

    // Toast argument carrying the code, so each entry in the notification
    // center copies its own one.
    private const string OtpArgument = "otp";
    private const string UpdateArgument = "update";
    private const string SharedUrlArgument = "sharedUrl";
    private const string SharedFileArgument = "sharedFile";
    // A toast holds about 5 KB in all, so a longer address is only on the clipboard.
    private const int MaxToastUrlLength = 1024;

    private OtpPopupForm? _otpPopup;

    // Polls the same state the settings window shows, so the notice fires
    // exactly when that display turns from 接続中 to 未接続.
    private readonly System.Windows.Forms.Timer _connectionTimer = new() { Interval = 1000 };
    private bool _wasConnected;
    private bool _settingsIntroShown;

    public TrayApplicationContext(Icon trayIcon)
    {
        // Clipboard access must happen on this STA UI thread; the server's handlers
        // run on ASP.NET Core's thread pool, so remote updates get marshalled back here.
        _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();

        _config = AppConfig.LoadOrCreate();
        _clipboardWatcher = new ClipboardWatcher(() => _config);
        _clipboardWatcher.ClipboardChanged += OnLocalClipboardChanged;

        (_store, _pushService, _server) = CreateServerPipeline(_config);
        _serverStart = _server.StartAsync();

        _trayIcon = new NotifyIcon
        {
            Icon = trayIcon,
            Visible = true,
            Text = $"ClipSync (port {_config.Port})"
        };

        // Also delivers the click that launched the app, if it wasn't running.
        ToastNotificationManagerCompat.OnActivated += OnToastActivated;

        _portMenuItem = new ToolStripMenuItem(GetDisplayAddressLabel()) { Enabled = false };
        _ = ReportStartFailureAsync(_serverStart, _config.Port);

        var menu = new ContextMenuStrip();
        menu.Items.Add(_portMenuItem);
        menu.Items.Add(new ToolStripMenuItem("設定", null, (_, _) => ShowSettings()));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("ペアリング QR コードを表示", null, (_, _) => ShowPairingQrCode()));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("設定を再読み込み", null, (_, _) => _ = ReloadConfigAsync()));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("終了", null, (_, _) => ExitApplication()));

        _trayIcon.ContextMenuStrip = menu;
        _trayIcon.MouseDoubleClick += OnTrayDoubleClick;

        _connectionTimer.Tick += (_, _) => CheckConnection();
        _connectionTimer.Start();

        _ = NotifyIfUpdateAvailableAsync();
        RefreshStartupEntry(_config);

        // Posted so the dialog opens once the message loop runs. A launch from a
        // toast click is there to do that toast's job, not to show settings.
        if (!_config.SilentStart && !ToastNotificationManagerCompat.WasCurrentProcessToastActivated())
            _uiContext.Post(_ => ShowSettings(), null);
    }

    // Sign-in runs whatever path was saved with the setting, so a new version
    // placed elsewhere (or renamed on download) would leave the old one starting.
    // A released build takes the entry over when the registered copy is gone or
    // older than itself; an older copy started to check something leaves it alone,
    // and so do local builds (unstamped 1.0.0).
    private static void RefreshStartupEntry(AppConfig config)
    {
        var current = Assembly.GetExecutingAssembly().GetName().Version;
        if (!config.StartOnSignIn || current is null || current == UpdateChecker.UnstampedVersion)
            return;

        try
        {
            using var run = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            var command = BuildStartupCommand();
            var registered = run.GetValue("ClipSync") as string;
            if (string.Equals(registered, command, StringComparison.OrdinalIgnoreCase))
                return;

            if (registered is not null && RegisteredAppPath(registered) is { } path && File.Exists(path)
                && FileVersionInfo.GetVersionInfo(path).FileVersion is { } text
                && Version.TryParse(text, out var registeredVersion) && registeredVersion >= current)
                return;

            run.SetValue("ClipSync", command);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException
                                   or System.Security.SecurityException or InvalidOperationException)
        {
            // Not being able to fix the entry must not stop the app; the setting
            // can still be saved again from the settings window.
        }
    }

    private async Task NotifyIfUpdateAvailableAsync()
    {
        if (await UpdateChecker.FindNewerReleaseAsync() is not { } release)
            return;

        try
        {
            new ToastContentBuilder()
                .AddArgument(UpdateArgument, release.Url)
                .AddText($"ClipSync {release.Tag} が公開されています")
                .AddText("クリックでダウンロードページを開く")
                .Show();
        }
        catch (Exception)
        {
            // Toasts unavailable (notifications off, registration failed): this
            // runs unobserved, so say it with the tray balloon instead of losing it.
            _uiContext.Post(_ => _trayIcon.ShowBalloonTip(10000, "ClipSync",
                $"ClipSync {release.Tag} が公開されています。GitHub の Release から入手してください。", ToolTipIcon.Info), null);
        }
    }

    private void CheckConnection()
    {
        var connected = GetConnectionStatus().Connected;
        if (_wasConnected && !connected)
            NotifyDisconnected();
        _wasConnected = connected;
    }

    private void NotifyDisconnected()
    {
        const string title = "iPhone との接続が切れました";
        try
        {
            new ToastContentBuilder().AddText(title).Show();
        }
        catch (Exception)
        {
            // Toasts unavailable: fall back to the tray balloon.
            _trayIcon.ShowBalloonTip(5000, "ClipSync", title, ToolTipIcon.Warning);
        }
    }

    private void OnTrayDoubleClick(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left)
            return;

        if (_config.TrayDoubleClickAction == 1)
            ShowPairingQrCode();
        else
            ShowSettings();
    }

    private void ShowSettings()
    {
        if (_exitRequested)
            return;

        if (_settingsWindow is not null)
        {
            if (_settingsWindow.WindowState == System.Windows.WindowState.Minimized)
                _settingsWindow.WindowState = System.Windows.WindowState.Normal;
            _settingsWindow.Activate();
            return;
        }

        // A settings dialog opened over the QR window would disable it, and its
        // own QR button would then only find that disabled window.
        if (_qrCodeWindow is not null)
        {
            _qrCodeWindow.Activate();
            return;
        }

        try
        {
            _settingsWindow = new SettingsWindow(_config, ApplySettingsAsync, ShowPairingQrCode,
                GetConnectionStatus, showIntro: !_settingsIntroShown && !_config.SilentStart);
            _settingsIntroShown = true;
            _settingsWindow.ShowDialog();
        }
        finally
        {
            _settingsWindow = null;
        }

        if (_exitRequested)
            ExitApplication();
    }

    internal Task<LaunchReply> GetLaunchReplyAsync(bool isNewer, CancellationToken cancellationToken)
    {
        var reply = new TaskCompletionSource<LaunchReply>(TaskCreationOptions.RunContinuationsAsynchronously);
        _uiContext.Post(_ =>
        {
            if (cancellationToken.IsCancellationRequested)
                return;

            if (_exitRequested)
                reply.SetResult(LaunchReply.WaitForExit);
            else if (!isNewer)
                reply.SetResult(LaunchReply.OpenSettings);
            else if (_settingsWindow is { HasPendingWork: true })
                reply.SetResult(LaunchReply.SettingsBusy);
            else
                reply.SetResult(LaunchReply.WaitForExit);
        }, null);
        return reply.Task.WaitAsync(cancellationToken);
    }

    internal void ApplyLaunchReply(LaunchReply reply) => _uiContext.Post(_ =>
    {
        if (_exitRequested)
            return;

        switch (reply)
        {
            case LaunchReply.WaitForExit:
                if (_settingsWindow is { HasPendingWork: true })
                    ShowSettings();
                else
                    ExitApplication();
                break;
            case LaunchReply.OpenSettings:
                if (_qrCodeWindow is null)
                {
                    ShowSettings();
                }
                else
                {
                    _showSettingsAfterQr = true;
                    _qrCodeWindow.Close();
                }
                break;
            case LaunchReply.SettingsBusy:
                ShowSettings();
                break;
        }
    }, null);

    // Reads the fields on every call: applying settings may replace the server.
    private ConnectionStatus GetConnectionStatus() =>
        new(_serverStart.IsFaulted, _server.IsClientConnected, _server.LastContact);

    /// <summary>
    /// Builds the store/push/server trio for a given config. Used both at
    /// startup and by "設定を再読み込み" — kept as one method so the two stay in sync.
    /// </summary>
    private (ClipboardStore Store, PushNotificationService PushService, ClipSyncServer Server) CreateServerPipeline(AppConfig config)
    {
        var store = new ClipboardStore();

        var devices = new DeviceStore();
        var pushService = new PushNotificationService(devices, CreatePushSender(config));
        store.Updated += (_, _) => _ = pushService.NotifyAllAsync();

        var server = new ClipSyncServer(config, store, devices);
        server.RemoteClipboardReceived += OnRemoteClipboardReceived;
        server.OtpReceived += OnOtpReceived;
        server.SharedItemReceived += OnSharedItemReceived;

        return (store, pushService, server);
    }

    private static IPushSender CreatePushSender(AppConfig config) =>
        string.IsNullOrWhiteSpace(config.RelayUrl) ? new ApnsClient(config) : new RelayPushClient(config);

    private async Task ReloadConfigAsync()
    {
        // The open QR code would keep showing the old port and key.
        if (_settingsWindow is not null || _qrCodeWindow is not null)
            return;

        try
        {
            await ApplyConfigAsync(AppConfig.LoadOrCreate(), save: false);
            _trayIcon.ShowBalloonTip(2000, "ClipSync", "設定を再読み込みしました", ToolTipIcon.Info);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "ClipSync");
        }
    }

    private Task ApplySettingsAsync(AppConfig next) => ApplyConfigAsync(next, save: true);

    private async Task ApplyConfigAsync(AppConfig next, bool save)
    {
        await _settingsLock.WaitAsync();
        try
        {
            try { await _serverStart; }
            catch when (_serverStart.IsFaulted) { }

            if (next.Port != _config.Port)
            {
                var replacement = CreateServerPipeline(next);
                await replacement.Server.StartAsync();
                try
                {
                    if (save)
                        SaveSettings(next);
                }
                catch
                {
                    await replacement.Server.StopAsync();
                    throw;
                }

                var previous = _server;
                (_store, _pushService, _server) = replacement;
                _serverStart = Task.CompletedTask;
                _config = next;
                _ = previous.StopAsync();
            }
            else
            {
                if (save)
                    SaveSettings(next);
                _pushService.UpdateSender(CreatePushSender(next));
                _server.UpdateConfig(next);
                _store.ClearIfDisallowed(next);
                _config = next;

                // Retry a server that never started, without holding the other
                // settings back if the port is still taken.
                if (_serverStart.IsFaulted)
                {
                    (_store, _pushService, _server) = CreateServerPipeline(next);
                    _serverStart = _server.StartAsync();
                    _ = ReportStartFailureAsync(_serverStart, next.Port);
                }
            }

            _trayIcon.Text = $"ClipSync (port {_config.Port})";
            _portMenuItem.Text = GetDisplayAddressLabel();
        }
        finally
        {
            _settingsLock.Release();
        }
    }

    private async Task ReportStartFailureAsync(Task start, int port)
    {
        try
        {
            await start;
        }
        catch (Exception ex)
        {
            _uiContext.Post(_ => _trayIcon.ShowBalloonTip(10000, "ClipSync",
                $"ポート {port} でサーバーを起動できませんでした。\n{ex.Message}", ToolTipIcon.Error), null);
        }
    }

    private static void SaveSettings(AppConfig config)
    {
        using var run = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
        var previous = run.GetValue("ClipSync") as string;
        try
        {
            if (config.StartOnSignIn)
            {
                run.SetValue("ClipSync", BuildStartupCommand());
            }
            else if (previous is not null)
            {
                run.DeleteValue("ClipSync");
            }

            config.Save();
        }
        catch
        {
            if (previous is null)
                run.DeleteValue("ClipSync", throwOnMissingValue: false);
            else
                run.SetValue("ClipSync", previous);
            throw;
        }
    }

    // The app file a startup command runs: its first quoted path, or the dll after
    // "dotnet". Null when the command isn't in the form BuildStartupCommand writes.
    internal static string? RegisteredAppPath(string command)
    {
        var paths = System.Text.RegularExpressions.Regex.Matches(command, "\"([^\"]+)\"")
            .Select(match => match.Groups[1].Value)
            .ToList();
        if (paths.Count == 0)
            return null;

        var isDotnet = Path.GetFileNameWithoutExtension(paths[0]).Equals("dotnet", StringComparison.OrdinalIgnoreCase);
        return isDotnet ? paths.ElementAtOrDefault(1) : paths[0];
    }

    // The command Windows runs at sign-in: this executable, or "dotnet <app>.dll"
    // when started that way. The dll path comes from the app directory, since
    // Assembly.Location is empty in a single-file build.
    private static string BuildStartupCommand()
    {
        var executable = Environment.ProcessPath ?? throw new InvalidOperationException("実行ファイルが見つかりません。");
        var command = $"\"{executable}\"";
        if (Path.GetFileNameWithoutExtension(executable).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
        {
            var dll = Path.Combine(AppContext.BaseDirectory, $"{Assembly.GetExecutingAssembly().GetName().Name}.dll");
            command += $" \"{dll}\"";
        }

        return command;
    }

    private string GetDisplayAddressLabel()
    {
        var host = LocalNetworkInfo.GetLocalIPv4() ?? "不明";
        return $"リッスンアドレス: {host}:{_config.Port}";
    }

    private void OnLocalClipboardChanged(object? sender, ClipboardPayload payload)
    {
        if (!_config.AllowsClipboard(payload, local: true))
            return;

        _store.Set(payload);
        _ = _server.BroadcastMetaAsync(payload);
    }

    private void OnRemoteClipboardReceived(object? sender, ClipboardPayload payload)
    {
        // Fired from the server's async request handling, not the UI thread.
        _uiContext.Post(_ =>
        {
            // Shared items are written by OnSharedItemReceived, which needs the saved path.
            if (!payload.Shared && ReferenceEquals(sender, _server) && _config.AllowsClipboard(payload))
                _clipboardWatcher.SetClipboardPayloadWithoutNotifying(payload);
        }, null);
    }

    private void OnSharedItemReceived(object? sender, ClipboardPayload payload)
    {
        _uiContext.Post(_ =>
        {
            if (ReferenceEquals(sender, _server) && _config.AllowsClipboard(payload))
                NotifySharedItem(payload, _clipboardWatcher.SetClipboardPayloadWithoutNotifying(payload));
        }, null);
    }

    private void NotifySharedItem(ClipboardPayload payload, string? savedPath)
    {
        var isFile = payload.Type == ClipboardContentType.File;
        var title = isFile ? "iPhone からファイルを受け取りました" : "iPhone から URL を受け取りました";
        var content = isFile ? Path.GetFileName(savedPath) ?? payload.FileName ?? "file" : payload.Text!.Trim();

        try
        {
            var toast = new ToastContentBuilder().AddText(title).AddText(content);

            if (isFile)
            {
                if (savedPath is not null)
                    toast.AddArgument(SharedFileArgument, savedPath).AddText("クリックでフォルダーに表示");
            }
            else if (content.Length <= MaxToastUrlLength)
                toast.AddArgument(SharedUrlArgument, content).AddText("クリックで開く");

            toast.Show();
        }
        catch (Exception)
        {
            // Toasts unavailable: fall back to the tray balloon.
            _trayIcon.ShowBalloonTip(5000, title, content.Length <= 200 ? content : content[..200] + "…", ToolTipIcon.Info);
        }
    }

    private static void OpenSharedUrl(string url)
    {
        if (ClipSyncServer.IsWebAddress(url))
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }

    private static void ShowSharedFile(string path)
    {
        // Only selects the file in Explorer; nothing is opened or run.
        if (File.Exists(path))
            Process.Start("explorer.exe", $"/select,\"{path}\"");
    }

    // Several codes can arrive in one request; announce them in order, so the
    // popup left on screen is the newest one's.
    private readonly object _otpNotificationsLock = new();
    private Task _otpNotifications = Task.CompletedTask;

    private void OnOtpReceived(object? sender, string code)
    {
        lock (_otpNotificationsLock)
        {
            _otpNotifications = _otpNotifications
                .ContinueWith(_ => NotifyOtpAsync(code), TaskScheduler.Default)
                .Unwrap();
        }
    }

    private async Task NotifyOtpAsync(string code)
    {
        var config = _config;
        if (!config.DetectOtp)
            return;

        // Settings may be saved while this runs, so each step looks at the
        // current ones; the code is only dropped if detection was turned off.
        if (config.CopyOtpAutomatically)
            _uiContext.Post(_ =>
            {
                if (_config is { DetectOtp: true, CopyOtpAutomatically: true })
                    _clipboardWatcher.SetClipboardPayloadWithoutNotifying(ClipboardPayload.ForText(code));
            }, null);

        TextInputTarget? target = null;
        // Looking for the caret asks other apps, so don't wait on a hung one.
        if (config.OtpNotificationMode != 0)
        {
            var search = Task.Run(TextInputLocator.Find);
            target = await Task.WhenAny(search, Task.Delay(1500)) == search && search.IsCompletedSuccessfully
                ? search.Result
                : null;
        }

        if (target is not null)
        {
            _uiContext.Post(_ =>
            {
                var current = _config;
                if (!current.DetectOtp || current.OtpNotificationMode == 0)
                    return;

                _otpPopup?.Close();
                _otpPopup = OtpPopupForm.ShowFor(code, target, current.OtpPopupSeconds);
            }, null);
        }

        // A toast rather than a balloon tip: it stays in the Windows notification
        // center, and can still be clicked there. With the popup up it goes there
        // silently, as the record of the code.
        config = _config;
        if (!config.DetectOtp)
            return;

        new ToastContentBuilder()
            .AddArgument(OtpArgument, code)
            .AddText($"認証コード {code}")
            .AddText("クリックでコピー")
            .Show(toast => toast.SuppressPopup = config.OtpNotificationMode == 1 && target is not null);
    }

    // Copying only on click leaves the clipboard alone until the code is wanted.
    // The non-notifying write also keeps the code from syncing back to the phone.
    private void OnToastActivated(ToastNotificationActivatedEventArgsCompat e)
    {
        var arguments = ToastArguments.Parse(e.Argument);

        if (arguments.TryGetValue(UpdateArgument, out var releaseUrl))
        {
            if (releaseUrl.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase))
                Process.Start(new ProcessStartInfo(releaseUrl) { UseShellExecute = true });
            return;
        }

        if (arguments.TryGetValue(SharedUrlArgument, out var sharedUrl))
        {
            OpenSharedUrl(sharedUrl);
            return;
        }

        if (arguments.TryGetValue(SharedFileArgument, out var sharedFile))
        {
            ShowSharedFile(sharedFile);
            return;
        }

        if (!arguments.TryGetValue(OtpArgument, out var code))
        {
            return;
        }

        // Fired on a background thread, not the UI thread.
        _uiContext.Post(_ => _clipboardWatcher.SetClipboardPayloadWithoutNotifying(ClipboardPayload.ForText(code)), null);
    }

    private void ShowPairingQrCode()
    {
        if (_exitRequested)
            return;

        if (_qrCodeWindow is not null)
        {
            _qrCodeWindow.Activate();
            return;
        }

        var host = LocalNetworkInfo.GetLocalIPv4();

        if (host is null)
        {
            MessageBox.Show("ローカルネットワークの IP が見つかりません。Wi-Fi または有線ネットワークに接続されているか確認してください。", "ClipSync",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var serverUrl = $"http://{host}:{_config.Port}";
        var payload = PairingQrCode.BuildPayload(serverUrl, _config.SharedSecret);
        using var qrImage = PairingQrCode.GenerateImage(payload);

        var window = new QrCodeWindow(qrImage, _settingsWindow?.SelectedTheme ?? WindowTheme.Read(_config));
        if (_settingsWindow is { IsVisible: true })
        {
            window.Owner = _settingsWindow;
            window.WindowStartupLocation = System.Windows.WindowStartupLocation.CenterOwner;
        }

        try
        {
            _qrCodeWindow = window;
            window.ShowDialog();
        }
        finally
        {
            _qrCodeWindow = null;
        }

        // With settings still open, ShowSettings exits once its own loop ends.
        if (_exitRequested && _settingsWindow is null)
            ExitApplication();
        else if (_showSettingsAfterQr)
        {
            _showSettingsAfterQr = false;
            ShowSettings();
        }
    }

    private void ExitApplication()
    {
        _exitRequested = true;
        if (_exitInProgress)
            return;

        // The WPF windows run their own modal loops: close them first, and
        // whoever opened them comes back here once the loop has ended.
        if (_settingsWindow is not null || _qrCodeWindow is not null)
        {
            _qrCodeWindow?.Close();
            _settingsWindow?.CloseWithoutSaving();
            return;
        }

        _exitInProgress = true;
        _ = CompleteExitAsync();
    }

    private async Task CompleteExitAsync()
    {
        _connectionTimer.Dispose();
        _trayIcon.Visible = false;
        ToastNotificationManagerCompat.OnActivated -= OnToastActivated;
        _otpPopup?.Close();
        _clipboardWatcher.Dispose();

        // Finish using the current config and port before the next instance starts.
        await _settingsLock.WaitAsync();
        try
        {
            try { await _serverStart; }
            catch when (_serverStart.IsFaulted) { }

            await _server.StopAsync();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
        }
        finally
        {
            _settingsLock.Release();
            Application.Exit();
        }
    }
}
