namespace ClipSync.WindowsApp;

static class Program
{
    private const string InstanceMutexName = @"Local\ClipSync.WindowsApp.SingleInstance";

    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        using var instanceMutex = new Mutex(false, InstanceMutexName);
        if (!TryAcquireInstance(instanceMutex))
        {
            MessageBox.Show("ClipSync はすでに起動しています。", "ClipSync",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        try
        {
            var iconUri = new Uri("/ClipSync.WindowsApp;component/Assets/ClipSync.ico", UriKind.Relative);
            using var iconStream = System.Windows.Application.GetResourceStream(iconUri).Stream;
            using var trayIcon = new Icon(iconStream, SystemInformation.SmallIconSize);
            Application.Run(new TrayApplicationContext(trayIcon));
        }
        finally
        {
            instanceMutex.ReleaseMutex();
        }
    }

    private static bool TryAcquireInstance(Mutex instanceMutex)
    {
        try
        {
            return instanceMutex.WaitOne(0);
        }
        catch (AbandonedMutexException)
        {
            // The previous process exited unexpectedly. This thread now owns the mutex.
            return true;
        }
    }
}
