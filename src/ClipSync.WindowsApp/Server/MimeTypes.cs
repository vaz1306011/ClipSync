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

        // Source code and other plain-text formats the built-in list misses or
        // maps to something iOS doesn't treat as text.
        foreach (var extension in new[]
                 {
                     ".py", ".java", ".kt", ".kts", ".c", ".h", ".cpp", ".hpp", ".cc", ".cs", ".go", ".rs",
                     ".swift", ".m", ".rb", ".php", ".pl", ".lua", ".r", ".scala", ".dart", ".ts", ".tsx",
                     ".jsx", ".vue", ".sql", ".sh", ".bash", ".zsh", ".ps1", ".bat", ".cmd", ".ini", ".cfg",
                     ".conf", ".toml", ".yaml", ".yml", ".md", ".log", ".gradle", ".properties", ".csproj",
                     ".sln", ".slnx", ".gitignore", ".env"
                 })
            map[extension] = "text/plain";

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
}
