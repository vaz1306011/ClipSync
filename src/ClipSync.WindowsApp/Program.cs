namespace ClipSync.WindowsApp;

static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        var iconUri = new Uri("/ClipSync.WindowsApp;component/Assets/ClipSync.ico", UriKind.Relative);
        using var iconStream = System.Windows.Application.GetResourceStream(iconUri).Stream;
        using var trayIcon = new Icon(iconStream, SystemInformation.SmallIconSize);
        Application.Run(new TrayApplicationContext(trayIcon));
    }
}
