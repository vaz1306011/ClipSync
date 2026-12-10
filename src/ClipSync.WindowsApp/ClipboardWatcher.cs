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
    private const int ExifOrientationId = 0x0112;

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
            var mimeType = MimeTypes.FromFileName(path);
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
    /// Returns where a file payload was saved, even if the clipboard write failed.
    /// </summary>
    public string? SetClipboardPayloadWithoutNotifying(ClipboardPayload payload)
    {
        _lastWritten = payload;
        string? path = null;

        try
        {
            if (payload.Type == ClipboardContentType.Text)
            {
                Clipboard.SetText(payload.Text ?? string.Empty);
                return null;
            }

            var data = payload.Data ?? [];
            var fileName = payload.FileName ?? "file";

            // Always drop a real, correctly named file so Explorer pastes it.
            // Images also go on as a bitmap (and PNG, which keeps transparency)
            // in the same data object, so Paint and other image editors can
            // paste them too; each app picks the format it understands.
            path = WriteReceivedFile(payload.Shared, fileName, data);
            // It may have been saved under another name; reading it back has to match.
            _lastWritten = payload with { FileName = Path.GetFileName(path) };

            var dataObject = new DataObject();
            dataObject.SetFileDropList(new StringCollection { path });

            using var image = payload.MimeType?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) == true
                ? TryLoadImage(data)
                : null;
            if (image is not null)
            {
                dataObject.SetImage(image);
                using var png = new MemoryStream();
                image.Save(png, ImageFormat.Png);
                dataObject.SetData("PNG", false, new MemoryStream(png.ToArray()));
            }

            // copy: true renders every format now, so the image can be disposed.
            Clipboard.SetDataObject(dataObject, true);
        }
        catch (Exception)
        {
            // Malformed payload from a client (bad image bytes, clipboard locked by
            // another process, etc.) — never let this take down the whole app.
            _lastWritten = null;
        }

        return path;
    }

    /// <summary>
    /// Shared files are kept in the download folder. The sync loop's files are
    /// only there to be pasted, so they go to %TEMP%.
    /// </summary>
    private string WriteReceivedFile(bool shared, string fileName, byte[] data)
    {
        if (shared)
        {
            try
            {
                return SaveWithoutOverwriting(_getConfig().DownloadFolderPath, fileName, data);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                // The folder can't be written (unplugged drive, no permission):
                // %TEMP% still gets the file onto the clipboard.
            }
        }

        var path = Path.Combine(Path.GetTempPath(), fileName);
        File.WriteAllBytes(path, data);
        return path;
    }

    /// <summary>Writes the file as "name (1).ext" and so on if the name is taken.</summary>
    internal static string SaveWithoutOverwriting(string folder, string fileName, byte[] data)
    {
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, fileName);

        for (var n = 1; Path.Exists(path); n++)
            path = Path.Combine(folder, $"{Path.GetFileNameWithoutExtension(fileName)} ({n}){Path.GetExtension(fileName)}");

        File.WriteAllBytes(path, data);
        return path;
    }

    /// <summary>
    /// Decodes image bytes, or returns null for formats GDI+ can't read (e.g.
    /// HEIC that wasn't converted), which then go on as a file only.
    /// </summary>
    private static Image? TryLoadImage(byte[] data)
    {
        try
        {
            using var stream = new MemoryStream(data);
            using var decoded = Image.FromStream(stream);
            // Copy so the bitmap no longer depends on the stream.
            var bitmap = new Bitmap(decoded);
            // iPhone JPEGs are often stored sideways with the rotation in EXIF,
            // which a pasted bitmap loses; turn the pixels upright here.
            if (Array.IndexOf(decoded.PropertyIdList, ExifOrientationId) >= 0
                && decoded.GetPropertyItem(ExifOrientationId)?.Value is [var orientation, ..])
            {
                bitmap.RotateFlip(orientation switch
                {
                    2 => RotateFlipType.RotateNoneFlipX,
                    3 => RotateFlipType.Rotate180FlipNone,
                    4 => RotateFlipType.Rotate180FlipX,
                    5 => RotateFlipType.Rotate90FlipX,
                    6 => RotateFlipType.Rotate90FlipNone,
                    7 => RotateFlipType.Rotate270FlipX,
                    8 => RotateFlipType.Rotate270FlipNone,
                    _ => RotateFlipType.RotateNoneFlipNone,
                });
            }
            return bitmap;
        }
        catch (Exception)
        {
            return null;
        }
    }

    internal static bool HasSameContent(ClipboardPayload read, ClipboardPayload written)
    {
        if (read.Type != written.Type)
            return false;

        // The clipboard may hand text back with CRLF line endings.
        if (read.Type == ClipboardContentType.Text)
            return (read.Text ?? string.Empty).ReplaceLineEndings() == (written.Text ?? string.Empty).ReplaceLineEndings();

        // A file we wrote reads back under the name we wrote it with. The same
        // bytes under another name (the received file copied after a rename)
        // are the user's own copy and have to sync.
        return string.Equals(read.FileName, written.FileName ?? "file", StringComparison.OrdinalIgnoreCase)
            && (read.Data ?? []).AsSpan().SequenceEqual(written.Data ?? []);
    }

    public void Dispose()
    {
        RemoveClipboardFormatListener(Handle);
        DestroyHandle();
    }
}
