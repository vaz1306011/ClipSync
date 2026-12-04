using System.Collections.Specialized;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using ClipSync.WindowsApp.Server;

namespace ClipSync.WindowsApp;

/// <summary>
/// Monitors the Windows clipboard via a hidden message-only window, so it works
/// without any visible UI (AddClipboardFormatListener requires a real HWND).
/// Handles text, images, and single-file copies.
/// </summary>
internal sealed class ClipboardWatcher : NativeWindow, IDisposable
{
    private const int WM_CLIPBOARDUPDATE = 0x031D;
    private static readonly IntPtr HWND_MESSAGE = new(-3);

    private static readonly Dictionary<string, string> MimeTypesByExtension = new(StringComparer.OrdinalIgnoreCase)
    {
        [".heic"] = "image/heic",
        [".png"] = "image/png",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".gif"] = "image/gif",
        [".bmp"] = "image/bmp",
        [".pdf"] = "application/pdf",
        [".txt"] = "text/plain",
        [".zip"] = "application/zip",
        [".doc"] = "application/msword",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".xls"] = "application/vnd.ms-excel",
        [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
    };

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool AddClipboardFormatListener(IntPtr hwnd);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RemoveClipboardFormatListener(IntPtr hwnd);

    // What we last wrote for a remote client. Setting the clipboard can raise
    // WM_CLIPBOARDUPDATE more than once (Clipboard.SetText flushes the OLE data
    // object, which counts as another update), so a one-shot flag let the
    // later ones through as local copies: they got a new updatedAt, and the
    // device that sent the content downloaded it back (as plain text, for
    // formatted text). Updates are ignored while the clipboard still holds it.
    private ClipboardPayload? _lastWritten;
    private readonly Func<AppConfig> _getConfig;

    public event EventHandler<ClipboardPayload>? ClipboardChanged;

    public ClipboardWatcher(Func<AppConfig> getConfig)
    {
        _getConfig = getConfig;
        CreateHandle(new CreateParams
        {
            Caption = "ClipSyncClipboardListener",
            Parent = HWND_MESSAGE
        });

        AddClipboardFormatListener(Handle);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_CLIPBOARDUPDATE)
        {
            HandleClipboardUpdate();
        }

        base.WndProc(ref m);
    }

    private void HandleClipboardUpdate()
    {
        ClipboardPayload? payload;

        try
        {
            var config = _getConfig();
            if (config.SyncEnabled && !config.SyncPaused)
                payload = ReadClipboard(config);
            else
                return;
        }
        catch (Exception ex) when (ex is ExternalException or IOException or UnauthorizedAccessException)
        {
            // Clipboard was locked by another process at the moment of the event; skip it.
            return;
        }

        if (payload is null)
        {
            // Something the filters drop was copied, so the clipboard no longer
            // holds what we wrote; a later copy of that same content is the
            // user's own and has to sync.
            _lastWritten = null;
            return;
        }

        if (_lastWritten is { } written)
        {
            if (HasSameContent(payload, written))
                return;

            _lastWritten = null;
        }

        ClipboardChanged?.Invoke(this, payload);
    }

    private static ClipboardPayload? ReadClipboard(AppConfig config)
    {
        // Check file/image before text: a copied file or screenshot often also
        // carries a text representation (e.g. its path), which isn't what we want.
        if (Clipboard.ContainsFileDropList())
        {
            var files = Clipboard.GetFileDropList();

            if (files.Count == 0 || files[0] is not { } path || !File.Exists(path))
            {
                return null;
            }

            var fileName = Path.GetFileName(path);
            var mimeType = MimeTypesByExtension.GetValueOrDefault(Path.GetExtension(path), "application/octet-stream");
            bool isImage = mimeType.StartsWith("image/", StringComparison.OrdinalIgnoreCase);
            if (config.IgnoreLocalFiles || !(isImage ? config.SyncImages : config.SyncFiles)
                || (config.FileLimitMb > 0 && new FileInfo(path).Length > config.FileLimitMb * 1024L * 1024L))
                return null;

            var data = File.ReadAllBytes(path);

            return ClipboardPayload.ForFile(fileName, mimeType, data);
        }

        if (Clipboard.ContainsImage())
        {
            if (!config.SyncImages)
                return null;
            using var image = Clipboard.GetImage();

            if (image is null)
            {
                return null;
            }

            using var stream = new MemoryStream();
            image.Save(stream, ImageFormat.Png);

            return ClipboardPayload.ForFile("clipboard-image.png", "image/png", stream.ToArray());
        }

        if (config.SyncText && Clipboard.ContainsText())
        {
            var text = Clipboard.GetText();
            return string.IsNullOrEmpty(text) ? null : ClipboardPayload.ForText(text);
        }

        return null;
    }

    /// <summary>
    /// Writes a payload to the clipboard without re-triggering ClipboardChanged,
    /// so content synced in from another device doesn't get echoed back out.
    /// </summary>
    public void SetClipboardPayloadWithoutNotifying(ClipboardPayload payload)
    {
        _lastWritten = payload;

        try
        {
            if (payload.Type == ClipboardContentType.Text)
            {
                Clipboard.SetText(payload.Text ?? string.Empty);
                return;
            }

            var data = payload.Data ?? [];
            var fileName = payload.FileName ?? "file";

            // Always drop a real file — never try to paste as an inline bitmap.
            // Windows only exposes ONE clipboard "winner" when both an image and
            // a file-drop format are present (it prefers the bitmap and throws
            // away the file name), and on machines with extra codecs installed
            // (e.g. a HEIF extension) that silently swallows even formats we'd
            // want to keep as real, named files. Explorer-pasteable and
            // correctly named beats being directly pasteable as an image.
            var tempPath = ReceivedFilePath(fileName);
            File.WriteAllBytes(tempPath, data);

            var dropList = new StringCollection { tempPath };
            Clipboard.SetFileDropList(dropList);
        }
        catch (Exception)
        {
            // Malformed payload from a client (bad image bytes, clipboard locked by
            // another process, etc.) — never let this take down the whole app.
            _lastWritten = null;
        }
    }

    /// <summary>Where a received file is written to be put on the clipboard.</summary>
    internal static string ReceivedFilePath(string fileName) => Path.Combine(Path.GetTempPath(), fileName);

    internal static bool HasSameContent(ClipboardPayload read, ClipboardPayload written)
    {
        if (read.Type != written.Type)
            return false;

        // The clipboard may hand text back with CRLF line endings.
        return read.Type == ClipboardContentType.Text
            ? (read.Text ?? string.Empty).ReplaceLineEndings() == (written.Text ?? string.Empty).ReplaceLineEndings()
            : (read.Data ?? []).AsSpan().SequenceEqual(written.Data ?? []);
    }

    public void Dispose()
    {
        RemoveClipboardFormatListener(Handle);
        DestroyHandle();
    }
}
