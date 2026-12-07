using System.Diagnostics;
using System.IO.Pipes;
using System.Text;

namespace ClipSync.WindowsApp;

internal enum LaunchReply : byte
{
    OpenSettings = 1,
    WaitForExit,
    SettingsBusy
}

/// <summary>Coordinates launches within a Windows session without starting a second tray app.</summary>
internal sealed class ApplicationInstance : IDisposable
{
    private const string InstanceName = "ClipSync.WindowsApp.SingleInstance";
    // A version has up to four Int32 components, plus separators. Use a fixed
    // size so an invalid client cannot leave the listener reading unbounded input.
    internal const int VersionBytes = 43;
    private const PipeOptions PipeFlags = PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly;
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan ShutdownTimeout = TimeSpan.FromSeconds(45);

    private readonly Mutex _lifetime = new(false, @"Local\" + InstanceName);
    private readonly CancellationTokenSource _stop = new();
    private readonly Version _version;
    private readonly string _pipeName;
    private bool _ownsLifetime;
    private Task? _listener;

    public ApplicationInstance(Version version)
    {
        _version = version;
        using var process = Process.GetCurrentProcess();
        _pipeName = $"{InstanceName}.{process.SessionId}";
    }

    public bool TryStart()
    {
        // Only one launcher at a time asks the running instance to exit. The
        // next one compares itself with the new owner once the handoff is over.
        using var launchGate = new Mutex(false, @"Local\" + InstanceName + ".Launch");
        if (!TryAcquire(launchGate, ShutdownTimeout + RequestTimeout))
            return ShowUnavailable();

        LaunchReply? reply;
        try
        {
            if (AcquireLifetime(TimeSpan.Zero))
                return true;

            reply = ForwardAsync(_pipeName, _version).GetAwaiter().GetResult();
            if (reply == LaunchReply.WaitForExit && AcquireLifetime(ShutdownTimeout))
                return true;
            // The owner may have closed while the launcher was connecting.
            if (reply is null && AcquireLifetime(TimeSpan.Zero))
                return true;
        }
        finally
        {
            launchGate.ReleaseMutex();
        }

        if (reply == LaunchReply.OpenSettings)
            return false;
        if (reply != LaunchReply.SettingsBusy)
            return ShowUnavailable();

        MessageBox.Show("設定の編集を終えてから、新しいバージョンを起動してください。", "ClipSync",
            MessageBoxButtons.OK, MessageBoxIcon.Information);
        return false;
    }

    public void Listen(Func<bool, CancellationToken, Task<LaunchReply>> getReply, Action<LaunchReply> applyReply)
    {
        _listener = Task.Run(() => ListenAsync(_pipeName, _version, getReply, applyReply, _stop.Token));
    }

    internal static async Task ListenAsync(string pipeName, Version version,
        Func<bool, CancellationToken, Task<LaunchReply>> getReply, Action<LaunchReply> applyReply,
        CancellationToken stopping)
    {
        while (!stopping.IsCancellationRequested)
        {
            NamedPipeServerStream pipe;
            try
            {
                // A pipe instance lasts until both ends close, and the previous
                // launcher may not have closed its end yet. A limit of one would
                // then fail here and end the listener for good.
                pipe = new NamedPipeServerStream(pipeName, PipeDirection.InOut,
                    NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte, PipeFlags);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Debug.WriteLine(ex);
                return;
            }

            using var connection = pipe;
            try
            {
                await pipe.WaitForConnectionAsync(stopping).ConfigureAwait(false);

                using var request = CancellationTokenSource.CreateLinkedTokenSource(stopping);
                request.CancelAfter(RequestTimeout);
                var frame = new byte[VersionBytes];
                await pipe.ReadExactlyAsync(frame, request.Token).ConfigureAwait(false);
                if (!Version.TryParse(Encoding.ASCII.GetString(frame).TrimEnd('\0'), out var requested))
                    continue;

                var reply = await getReply(requested > version, request.Token).ConfigureAwait(false);
                await pipe.WriteAsync(new[] { (byte)reply }, request.Token).ConfigureAwait(false);
                applyReply(reply);
            }
            catch (OperationCanceledException) when (stopping.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex) when (ex is IOException or OperationCanceledException)
            {
                // A disconnected or stalled launcher must not stop later requests.
            }
        }
    }

    internal static async Task<LaunchReply?> ForwardAsync(string pipeName, Version version)
    {
        using var timeout = new CancellationTokenSource(RequestTimeout);
        try
        {
            using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeFlags);
            await pipe.ConnectAsync(timeout.Token).ConfigureAwait(false);
            NativeMethods.AllowPipeServerToActivate(pipe.SafePipeHandle);

            var frame = new byte[VersionBytes];
            Encoding.ASCII.GetBytes(version.ToString(), frame);
            await pipe.WriteAsync(frame, timeout.Token).ConfigureAwait(false);

            var response = new byte[1];
            await pipe.ReadExactlyAsync(response, timeout.Token).ConfigureAwait(false);
            return Enum.IsDefined((LaunchReply)response[0]) ? (LaunchReply)response[0] : null;
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private bool AcquireLifetime(TimeSpan timeout) => _ownsLifetime = TryAcquire(_lifetime, timeout);

    private static bool TryAcquire(Mutex mutex, TimeSpan timeout)
    {
        try { return mutex.WaitOne(timeout); }
        catch (AbandonedMutexException) { return true; }
    }

    private static bool ShowUnavailable()
    {
        MessageBox.Show("起動中の ClipSync を切り替えられませんでした。通知領域から終了して、もう一度起動してください。",
            "ClipSync", MessageBoxButtons.OK, MessageBoxIcon.Error);
        return false;
    }

    public void Dispose()
    {
        _stop.Cancel();
        try { _listener?.GetAwaiter().GetResult(); }
        finally
        {
            if (_ownsLifetime)
                _lifetime.ReleaseMutex();
            _lifetime.Dispose();
            _stop.Dispose();
        }
    }
}
