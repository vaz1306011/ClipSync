using Microsoft.AspNetCore.StaticFiles;

namespace ClipSync.WindowsApp.Server;

/// <summary>
/// Guesses a file's MIME type from its extension. iOS decides what a
/// downloaded file is from its Content-Type, and a generic
/// application/octet-stream leaves it a typeless blob that the phone can't
/// paste anywhere, so the list has to cover the files people actually copy.
/// </summary>
internal static class MimeTypes
{
    private static readonly FileExtensionContentTypeProvider Provider = CreateProvider();

    private static FileExtensionContentTypeProvider CreateProvider()
    {
        var provider = new FileExtensionContentTypeProvider();
        var map = provider.Mappings;

        map[".heic"] = "image/heic";
        map[".heif"] = "image/heif";

        return provider;
    }

    /// <summary>The MIME type for <paramref name="extension"/> (with or without the dot).</summary>
    public static string FromExtension(string extension)
    {
        if (extension.Length == 0)
            return "application/octet-stream";

        var withDot = extension[0] == '.' ? extension : "." + extension;
        return Provider.Mappings.TryGetValue(withDot, out var mime) ? mime : "application/octet-stream";
    }

    public static string FromFileName(string fileName) => FromExtension(Path.GetExtension(fileName));

    /// <summary>
    /// The Content-Type to send a file to iOS with. Shortcuts turns anything
    /// text-like (source code, csv, html, json, xml...) into plain text and
    /// drops its name, so a copied .java pastes on the phone as a nameless
    /// .txt. Sent as a generic blob instead, iOS keeps it a file and types it
    /// from the name in Content-Disposition. Only .txt stays text, as before.
    /// </summary>
    public static string ForDownload(string fileName, string mimeType)
    {
        if (Path.GetExtension(fileName).Equals(".txt", StringComparison.OrdinalIgnoreCase))
            return mimeType;

        var textLike = mimeType.StartsWith("text/", StringComparison.OrdinalIgnoreCase)
            || mimeType.EndsWith("/json", StringComparison.OrdinalIgnoreCase)
            || mimeType.EndsWith("+json", StringComparison.OrdinalIgnoreCase)
            || mimeType.EndsWith("/xml", StringComparison.OrdinalIgnoreCase)
            || mimeType.EndsWith("+xml", StringComparison.OrdinalIgnoreCase) && !mimeType.StartsWith("image/", StringComparison.OrdinalIgnoreCase);

        return textLike ? "application/octet-stream" : mimeType;
    }
}
