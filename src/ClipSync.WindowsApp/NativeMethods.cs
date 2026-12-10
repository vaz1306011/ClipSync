using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace ClipSync.WindowsApp;

/// <summary>Windows calls for launch activation, caret detection, the code popup and typing.</summary>
internal static class NativeMethods
{
    private static readonly IntPtr PerMonitorAwareV2 = new(-4);

    [StructLayout(LayoutKind.Sequential)]
    public struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    private static readonly Guid DownloadsFolderId = new("374DE290-123F-4565-9164-39C4925E467B");

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    private static extern string SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token);

    /// <summary>The user's Downloads folder, wherever they moved it. Environment.SpecialFolder lacks it.</summary>
    public static string DownloadsFolder() => SHGetKnownFolderPath(DownloadsFolderId, 0, IntPtr.Zero);

    [DllImport("kernel32.dll")]
    private static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe, out uint serverProcessId);

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(uint processId);

    public static void AllowPipeServerToActivate(SafePipeHandle pipe)
    {
        if (GetNamedPipeServerProcessId(pipe, out var serverProcessId))
            AllowSetForegroundWindow(serverProcessId);
    }

    [DllImport("user32.dll")]
    private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);

    /// <summary>
    /// Switches this thread to physical screen pixels until disposed. The rest of
    /// the app stays system DPI aware, which its fixed-size dialogs rely on.
    /// </summary>
    public static IDisposable UsePhysicalPixels() =>
        new DpiScope(SetThreadDpiAwarenessContext(PerMonitorAwareV2));

    private sealed class DpiScope(IntPtr previous) : IDisposable
    {
        public void Dispose() => SetThreadDpiAwarenessContext(previous);
    }
}
