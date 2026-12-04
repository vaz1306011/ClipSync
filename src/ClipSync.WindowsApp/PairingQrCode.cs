using System.Text.Json;
using QRCoder;

namespace ClipSync.WindowsApp;

internal static class PairingQrCode
{
    /// <summary>
    /// The iCloud link of the latest iPhone shortcut, shown in the settings window's
    /// about page. Keep it the same as the README's link (check_shortcut.py checks).
    /// </summary>
    public const string ShortcutShareLink = "https://www.icloud.com/shortcuts/4baf19eea8164e9da471c6d11fa74959";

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
