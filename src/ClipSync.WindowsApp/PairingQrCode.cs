using System.Text.Json;
using QRCoder;

namespace ClipSync.WindowsApp;

internal static class PairingQrCode
{
    /// <summary>
    /// The iCloud link of the latest iPhone shortcut, shown in the settings window's
    /// about page. Keep it the same as the README's link (check_shortcut.py checks).
    /// </summary>
    public const string ShortcutShareLink = "https://www.icloud.com/shortcuts/22838cb2d2af4986be8675e53a603ad8";

    /// <summary>
    /// The Shortcuts setup shortcut scans this once: "Get Dictionary from Input"
    /// on the scanned text, then "Get Value for" url / key.
    /// </summary>
    public static string BuildPayload(string serverUrl, string pairingKey) =>
        JsonSerializer.Serialize(new { url = serverUrl, key = pairingKey });

    public static Bitmap GenerateImage(string payload)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.M);
        using var qrCode = new QRCode(data);
        return qrCode.GetGraphic(10);
    }
}
