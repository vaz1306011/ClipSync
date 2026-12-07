namespace ClipSync.WindowsApp;

static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        using var instance = new ApplicationInstance(typeof(Program).Assembly.GetName().Version
            ?? UpdateChecker.UnstampedVersion);
        if (!instance.TryStart())
            return;

        var iconUri = new Uri("/ClipSync.WindowsApp;component/Assets/ClipSync.ico", UriKind.Relative);
        using var iconStream = System.Windows.Application.GetResourceStream(iconUri).Stream;
        using var trayIcon = new Icon(iconStream, SystemInformation.SmallIconSize);
        using var context = new TrayApplicationContext(trayIcon);
        instance.Listen(context.GetLaunchReplyAsync, context.ApplyLaunchReply);
        Application.Run(context);
    }
}
