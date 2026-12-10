using System.Net;
using System.Text;
using ClipSync.WindowsApp.Server;
using Microsoft.AspNetCore.Http;

namespace ClipSync.WindowsApp.Tests;

// The echo guard: what Windows reads back after writing a phone's content
// must count as the same, or it is sent back to the phone as a new copy.
public class EchoGuardTests
{
    [Fact]
    public void Same_text_with_other_line_endings_is_the_same() =>
        Assert.True(ClipboardWatcher.HasSameContent(
            ClipboardPayload.ForText("a\r\nb"), ClipboardPayload.ForText("a\nb")));

    [Fact]
    public void Different_text_is_not_the_same() =>
        Assert.False(ClipboardWatcher.HasSameContent(
            ClipboardPayload.ForText("a"), ClipboardPayload.ForText("b")));

    [Fact]
    public void Same_file_bytes_and_name_are_the_same() =>
        Assert.True(ClipboardWatcher.HasSameContent(
            ClipboardPayload.ForFile("a.png", "image/png", [1, 2, 3]),
            ClipboardPayload.ForFile("a.png", "image/png", [1, 2, 3])));

    [Fact]
    public void Same_file_bytes_under_another_name_are_not_the_same() =>
        Assert.False(ClipboardWatcher.HasSameContent(
            ClipboardPayload.ForFile("a.aaa", "application/octet-stream", [1, 2, 3]),
            ClipboardPayload.ForFile("a.abc", "application/octet-stream", [1, 2, 3])));

    [Fact]
    public void Text_and_file_are_never_the_same() =>
        Assert.False(ClipboardWatcher.HasSameContent(
            ClipboardPayload.ForText("abc"),
            ClipboardPayload.ForFile("abc.txt", "text/plain", "abc"u8.ToArray())));
}

public class SaveSharedFileTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "ClipSyncTests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void Creates_a_missing_folder_and_keeps_the_name()
    {
        var path = ClipboardWatcher.SaveWithoutOverwriting(_folder, "a.pdf", [1]);

        Assert.Equal(Path.Combine(_folder, "a.pdf"), path);
        Assert.Equal([1], File.ReadAllBytes(path));
    }

    [Fact]
    public void Numbers_a_taken_name_instead_of_overwriting()
    {
        var first = ClipboardWatcher.SaveWithoutOverwriting(_folder, "a.pdf", [1]);
        var second = ClipboardWatcher.SaveWithoutOverwriting(_folder, "a.pdf", [2]);
        var third = ClipboardWatcher.SaveWithoutOverwriting(_folder, "a.pdf", [3]);

        Assert.Equal(["a.pdf", "a (1).pdf", "a (2).pdf"], new[] { first, second, third }.Select(Path.GetFileName));
        Assert.Equal([1], File.ReadAllBytes(first));
    }

    [Fact]
    public void Empty_setting_means_the_downloads_folder()
    {
        Assert.True(Path.IsPathFullyQualified(new AppConfig().DownloadFolderPath));
        Assert.Equal(_folder, new AppConfig { DownloadFolder = _folder }.DownloadFolderPath);
    }
}

public class UpdateCheckerTests
{
    [Theory]
    [InlineData("v3.0.1", "3.0.0.0", true)]
    [InlineData("v3.1.0", "3.0.9.0", true)]
    [InlineData("v3.0.1", "3.0.1.0", false)]
    [InlineData("v3.0.0", "3.0.1.0", false)]
    [InlineData("3.0.2", "3.0.1.0", true)]
    [InlineData("v3.1.0-beta", "3.0.0.0", false)]
    [InlineData("latest", "3.0.0.0", false)]
    public void Compares_tag_with_installed_version(string tag, string installed, bool newer) =>
        Assert.Equal(newer, UpdateChecker.IsNewer(tag, Version.Parse(installed)));
}

public class AppConfigTests
{
    private static readonly ClipboardPayload Text = ClipboardPayload.ForText("x");
    private static readonly ClipboardPayload Image = ClipboardPayload.ForFile("a.png", "image/png", new byte[10]);
    private static readonly ClipboardPayload File = ClipboardPayload.ForFile("a.pdf", "application/pdf", new byte[10]);

    [Fact]
    public void Paused_allows_nothing()
    {
        var config = new AppConfig { SyncPaused = true };
        Assert.False(config.AllowsClipboard(Text));
        Assert.False(config.AllowsClipboard(Image));
        Assert.False(config.AllowsClipboard(File));
    }

    [Fact]
    public void Each_kind_follows_its_own_switch()
    {
        var config = new AppConfig { SyncText = false, SyncImages = true, SyncFiles = false };
        Assert.False(config.AllowsClipboard(Text));
        Assert.True(config.AllowsClipboard(Image));
        Assert.False(config.AllowsClipboard(File));
    }

    [Fact]
    public void Ignoring_local_files_only_blocks_local_ones()
    {
        var config = new AppConfig { IgnoreLocalFiles = true };
        Assert.False(config.AllowsClipboard(File, local: true));
        Assert.True(config.AllowsClipboard(File));
    }

    [Fact]
    public void Size_limit_is_in_megabytes()
    {
        var config = new AppConfig { FileLimitMb = 1 };
        Assert.True(config.AllowsClipboard(ClipboardPayload.ForFile("a.pdf", "application/pdf", new byte[1024 * 1024])));
        Assert.False(config.AllowsClipboard(ClipboardPayload.ForFile("a.pdf", "application/pdf", new byte[1024 * 1024 + 1])));
    }
}

public class OtpTests
{
    private static readonly AppConfig Config = new();

    [Theory]
    [InlineData("Your verification code is 482913.", "482913")]
    [InlineData("【Example】認証コード：123456（10分間有効）", "123456")]
    [InlineData("驗證碼 5821，請勿告知他人", "5821")]
    [InlineData("Your code is 123456\n\n@example.com #654321", "654321")]
    public void Finds_the_code(string message, string code) =>
        Assert.Equal(code, OtpExtractor.Extract(message, Config));

    [Theory]
    [InlineData("明日 2026/12/01 10:30 にお届けします")]
    [InlineData("お支払い 12345円 ありがとうございました")]
    public void Ignores_messages_that_are_not_verification(string message) =>
        Assert.Null(OtpExtractor.Extract(message, Config));

    [Fact]
    public void Url_digits_are_not_taken_as_the_code() =>
        Assert.Equal("112233", OtpExtractor.Extract("code 112233 https://example.com/r/998877", Config));

    [Fact]
    public void Inbox_reports_each_message_once()
    {
        var inbox = new OtpInbox();
        var now = DateTimeOffset.UtcNow;
        var body = "code 111111" + OtpInbox.Separator + "code 222222";

        // Newest first in the body, so the older one is announced first.
        Assert.Equal(["222222", "111111"], inbox.TakeNewCodes(body, now, Config));
        Assert.Empty(inbox.TakeNewCodes(body, now.AddSeconds(1), Config));
        Assert.Equal(["333333"], inbox.TakeNewCodes("code 333333" + OtpInbox.Separator + body, now.AddSeconds(2), Config));
    }
}

public class RtfConverterTests
{
    [Fact]
    public void Extracts_plain_text() =>
        Assert.Equal("Hello world", RtfConverter.TryConvertToText(
            "{\\rtf1\\ansi{\\fonttbl\\f0 Helvetica;}\\f0 Hello \\b world\\b0}"u8.ToArray()));

    // A link copied from Safari: the field instruction must not end up in the text.
    private const string LinkRtf =
        "{\\rtf1\\ansi{\\fonttbl\\f0 Helvetica;}\\f0 Star it on "
        + "{\\field{\\*\\fldinst{HYPERLINK \"https://github.com/example\"}}{\\fldrslt GitHub}} please}";

    [Fact]
    public void Removes_field_instructions() =>
        Assert.Equal(
            "{\\rtf1\\ansi{\\fonttbl\\f0 Helvetica;}\\f0 Star it on {\\field{\\fldrslt GitHub}} please}",
            RtfConverter.RemoveFieldInstructions(LinkRtf));

    [Fact]
    public void Keeps_escaped_braces_and_text_without_fields() =>
        Assert.Equal("{\\rtf1 a \\{fldinst\\} b}", RtfConverter.RemoveFieldInstructions("{\\rtf1 a \\{fldinst\\} b}"));

    [Fact]
    public void Link_becomes_its_shown_text() =>
        Assert.Equal("Star it on GitHub please", RtfConverter.TryConvertToText(Encoding.Latin1.GetBytes(LinkRtf)));

    [Fact]
    public void Rejects_non_rtf() =>
        Assert.Null(RtfConverter.TryConvertToText("plain"u8.ToArray()));
}

// Which file a saved sign-in command runs, to compare its version with this build.
public class StartupEntryTests
{
    [Theory]
    [InlineData("\"C:\\Apps\\ClipSync.WindowsApp.exe\"", "C:\\Apps\\ClipSync.WindowsApp.exe")]
    [InlineData("\"C:\\Program Files\\dotnet\\dotnet.exe\" \"C:\\src\\bin\\ClipSync.WindowsApp.dll\"", "C:\\src\\bin\\ClipSync.WindowsApp.dll")]
    [InlineData("C:\\Apps\\ClipSync.WindowsApp.exe", null)]
    [InlineData("\"C:\\Program Files\\dotnet\\dotnet.exe\"", null)]
    public void Finds_the_app_file(string command, string? expected) =>
        Assert.Equal(expected, TrayApplicationContext.RegisteredAppPath(command));
}

// Which requests count as the phone syncing, for the connection status and the
// disconnect notification. 192.0.2.x is a documentation range, never this PC.
public class ContactTests
{
    private static HttpContext Request(string address, params (string Name, string Value)[] headers)
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse(address);
        foreach (var (name, value) in headers)
            context.Request.Headers[name] = value;
        return context;
    }

    [Fact]
    public void Sync_loop_upload_counts() =>
        Assert.Equal(IPAddress.Parse("192.0.2.10"),
            ClipSyncServer.ContactAddress(Request("192.0.2.10", ("X-Content-Type", "file"), ("X-Extension", "png"))));

    [Fact]
    public void Ipv4_mapped_address_is_recorded_as_ipv4() =>
        Assert.Equal(IPAddress.Parse("192.0.2.10"),
            ClipSyncServer.ContactAddress(Request("::ffff:192.0.2.10")));

    [Theory]
    [InlineData("text")]
    [InlineData("file")]
    public void Marked_share_sheet_upload_does_not_count(string contentType) =>
        Assert.Null(ClipSyncServer.ContactAddress(
            Request("192.0.2.10", ("X-Content-Type", contentType), ("X-ClipSync-Share", "1"))));

    [Fact]
    public void Shared_file_from_an_older_shortcut_does_not_count() =>
        Assert.Null(ClipSyncServer.ContactAddress(
            Request("192.0.2.10", ("X-Content-Type", "file"), ("X-File-Name", "a.pdf"))));

    [Fact]
    public void Request_from_this_pc_does_not_count() =>
        Assert.Null(ClipSyncServer.ContactAddress(Request("127.0.0.1")));
}
