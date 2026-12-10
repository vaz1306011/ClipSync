using ClipSync.WindowsApp.Server;

namespace ClipSync.WindowsApp.Tests;

// X-File-Name from the shortcut's share sheet: percent-encoded, and used as the
// saved file's name, so it must decode correctly and never escape its folder.
public class FileNameTests
{
    [Theory]
    [InlineData("", "")]
    [InlineData("photo.png", "photo.png")]
    [InlineData("%E6%97%A5%E6%9C%AC%E8%AA%9E.pdf", "日本語.pdf")]
    [InlineData("IMG%201234.heic", "IMG 1234.heic")]
    public void Decodes_percent_encoded_names(string header, string expected) =>
        Assert.Equal(expected, ClipSyncServer.DecodeFileName(header));

    [Theory]
    [InlineData("..%2F..%2Fevil.exe", "evil.exe")]
    [InlineData("..\\..\\evil.exe", "evil.exe")]
    [InlineData("a/b/c.txt", "c.txt")]
    [InlineData("..", "")]
    [InlineData("%2E%2E", "")]
    public void Keeps_only_the_last_path_segment(string header, string expected) =>
        Assert.Equal(expected, ClipSyncServer.DecodeFileName(header));

    [Fact]
    public void Replaces_characters_windows_does_not_allow() =>
        Assert.Equal("a_b_c.txt", ClipSyncServer.DecodeFileName("a%3Ab%2Ac.txt"));

    [Theory]
    [InlineData("nul.txt", "_nul.txt")]
    [InlineData("CON", "_CON")]
    [InlineData("com1.png", "_com1.png")]
    [InlineData("console.txt", "console.txt")]
    [InlineData("nullable.txt", "nullable.txt")]
    public void Prefixes_reserved_device_names(string header, string expected) =>
        Assert.Equal(expected, ClipSyncServer.DecodeFileName(header));
}
