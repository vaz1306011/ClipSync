using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using ClipSync.WindowsApp.Server;

namespace ClipSync.WindowsApp.Tests;

// Drives the server over HTTP the way the iPhone shortcut does, on loopback.
public sealed class ServerApiTests : IAsyncLifetime
{
    private const string Key = "test-key";
    private readonly AppConfig _config = new() { SharedSecret = Key };
    private readonly ClipboardStore _store = new();
    private ClipSyncServer _server = null!;
    private HttpClient _http = null!;
    private readonly List<ClipboardPayload> _received = [];
    private readonly List<ClipboardPayload> _shared = [];

    public async Task InitializeAsync()
    {
        // The free port can be taken by someone else before the server binds it,
        // so try a few ports instead of failing the whole class.
        for (var attempt = 1; ; attempt++)
        {
            _config.Port = FreePort();
            var server = new ClipSyncServer(_config, _store, new DeviceStore()) { ListenHost = "127.0.0.1" };
            server.RemoteClipboardReceived += (_, payload) => _received.Add(payload);
            server.SharedItemReceived += (_, payload) => _shared.Add(payload);
            try
            {
                await server.StartAsync();
                _server = server;
                break;
            }
            catch (IOException) when (attempt < 5)
            {
                try
                {
                    await server.StopAsync();
                }
                catch (Exception)
                {
                    // It never started; nothing to stop.
                }
            }
        }

        _http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{_config.Port}") };
    }

    public async Task DisposeAsync()
    {
        _http.Dispose();
        await _server.StopAsync();
    }

    private static int FreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private HttpRequestMessage Request(HttpMethod method, string path, string? key = Key)
    {
        var request = new HttpRequestMessage(method, path);
        if (key is not null)
            request.Headers.Add("X-ClipSync-Key", key);
        return request;
    }

    private Task<HttpResponseMessage> UploadText(string text) =>
        _http.SendAsync(WithBody(Request(HttpMethod.Post, "/clipboard"), Encoding.UTF8.GetBytes(text), ("X-Content-Type", "text")));

    private Task<HttpResponseMessage> UploadFile(byte[] bytes, params (string Name, string Value)[] headers) =>
        _http.SendAsync(WithBody(Request(HttpMethod.Post, "/clipboard"), bytes, [("X-Content-Type", "file"), .. headers]));

    private static HttpRequestMessage WithBody(HttpRequestMessage request, byte[] body, params (string Name, string Value)[] headers)
    {
        request.Content = new ByteArrayContent(body);
        foreach (var (name, value) in headers)
            request.Headers.Add(name, value);
        return request;
    }

    private async Task<JsonElement> Meta()
    {
        var response = await _http.SendAsync(Request(HttpMethod.Get, "/clipboard/meta"));
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    [Fact]
    public async Task Wrong_key_gets_401_with_unauthorized_body()
    {
        // The shortcut compares the body with "unauthorized" to ask for pairing again.
        foreach (var key in new[] { "wrong", null })
        {
            var response = await _http.SendAsync(Request(HttpMethod.Get, "/clipboard/meta", key));
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal("unauthorized", await response.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task Meta_reports_the_minimum_shortcut_version()
    {
        var meta = await Meta();
        Assert.Equal(ClipSyncServer.MinShortcutVersion, meta.GetProperty("minShortcutVersion").GetInt32());
    }

    [Fact]
    public async Task Upload_returns_the_same_updatedAt_that_meta_reports()
    {
        // The shortcut records this updatedAt so it doesn't download its own upload back.
        var response = await UploadText("hello");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var uploaded = await response.Content.ReadFromJsonAsync<JsonElement>();

        var meta = await Meta();
        Assert.Equal(uploaded.GetProperty("updatedAt").GetString(), meta.GetProperty("updatedAt").GetString());
        Assert.Equal("text", meta.GetProperty("type").GetString());
        Assert.Equal(ClipSyncServer.MinShortcutVersion, uploaded.GetProperty("minShortcutVersion").GetInt32());
    }

    [Fact]
    public async Task Uploaded_text_is_handed_to_windows_and_served_back()
    {
        await UploadText("こんにちは\nworld");

        Assert.Equal("こんにちは\nworld", Assert.Single(_received).Text);
        var data = await _http.SendAsync(Request(HttpMethod.Get, "/clipboard/data"));
        Assert.Equal("こんにちは\nworld", await data.Content.ReadAsStringAsync());
        Assert.StartsWith("text/plain", data.Content.Headers.ContentType!.ToString());
    }

    [Fact]
    public async Task Probe_is_discarded_and_leaves_clipboard_and_otp_alone()
    {
        await UploadText("before");
        var before = (await Meta()).GetProperty("updatedAt").GetString();
        var codes = new List<string>();
        _server.OtpReceived += (_, code) => codes.Add(code);

        foreach (var body in new[] { "copied on the phone", "Your code is 123456" })
        {
            var response = await _http.SendAsync(WithBody(Request(HttpMethod.Post, "/probe"), Encoding.UTF8.GetBytes(body)));
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }

        Assert.Equal(before, (await Meta()).GetProperty("updatedAt").GetString());
        Assert.Single(_received);
        Assert.Empty(codes);
    }

    [Fact]
    public async Task Probe_needs_the_key()
    {
        var response = await _http.SendAsync(WithBody(Request(HttpMethod.Post, "/probe", "wrong"), [1]));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Paused_upload_is_not_accepted_and_meta_does_not_move()
    {
        await UploadText("before");
        var before = (await Meta()).GetProperty("updatedAt").GetString();

        var paused = _config.Copy();
        paused.SyncPaused = true;
        _server.UpdateConfig(paused);
        var response = await UploadText("while paused");

        // 204 with no body: the shortcut reads no updatedAt and tells the user it wasn't accepted.
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync());
        Assert.Equal(before, (await Meta()).GetProperty("updatedAt").GetString());
        Assert.Single(_received);
    }

    [Fact]
    public async Task Share_sheet_uploads_of_files_and_web_addresses_are_announced()
    {
        // A file name is enough, as shortcuts without the share header send it.
        await UploadFile("%PDF"u8.ToArray(), ("X-Extension", "pdf"), ("X-File-Name", "a.pdf"));
        await _http.SendAsync(WithBody(Request(HttpMethod.Post, "/clipboard"), "https://example.com/page"u8.ToArray(),
            ("X-Content-Type", "text"), ("X-ClipSync-Share", "1")));

        Assert.Equal(["a.pdf", "https://example.com/page"], _shared.Select(p => p.FileName ?? p.Text));
        Assert.All(_received, p => Assert.True(p.Shared));
    }

    [Fact]
    public async Task Sync_loop_uploads_and_shared_plain_text_are_not_announced()
    {
        await UploadText("https://example.com/page");
        await UploadFile("%PDF"u8.ToArray(), ("X-Extension", "pdf"));
        await _http.SendAsync(WithBody(Request(HttpMethod.Post, "/clipboard"), "see https://example.com"u8.ToArray(),
            ("X-Content-Type", "text"), ("X-ClipSync-Share", "1")));

        Assert.Equal(3, _received.Count);
        Assert.All(_received, p => Assert.False(p.Shared));
        Assert.Empty(_shared);
    }

    [Fact]
    public async Task Share_header_other_than_1_does_not_announce()
    {
        await _http.SendAsync(WithBody(Request(HttpMethod.Post, "/clipboard"), "https://example.com/page"u8.ToArray(),
            ("X-Content-Type", "text"), ("X-ClipSync-Share", "0")));

        Assert.Single(_received);
        Assert.Empty(_shared);
    }

    [Fact]
    public async Task Shared_file_keeps_its_percent_encoded_name()
    {
        await UploadFile("%PDF"u8.ToArray(), ("X-Extension", "pdf"), ("X-File-Name", Uri.EscapeDataString("日本語の資料.pdf")));

        var meta = await Meta();
        Assert.Equal("file", meta.GetProperty("type").GetString());
        Assert.Equal("日本語の資料.pdf", meta.GetProperty("fileName").GetString());
        Assert.Equal("application/pdf", meta.GetProperty("mimeType").GetString());
    }

    [Theory]
    [InlineData("main.py", "application/octet-stream")]
    [InlineData("Main.java", "application/octet-stream")]
    [InlineData("data.csv", "application/octet-stream")]
    [InlineData("notes.txt", "text/plain")]
    [InlineData("slides.pptx", "application/vnd.openxmlformats-officedocument.presentationml.presentation")]
    public async Task Downloaded_file_is_typed_and_named_for_ios(string name, string mime)
    {
        await UploadFile("x"u8.ToArray(), ("X-Extension", Path.GetExtension(name)[1..]), ("X-File-Name", name));

        var data = await _http.SendAsync(Request(HttpMethod.Get, "/clipboard/data"));
        Assert.Equal(mime, data.Content.Headers.ContentType!.MediaType);
        Assert.Equal(name, data.Content.Headers.ContentDisposition!.FileName!.Trim('"'));
    }

    [Fact]
    public async Task Downloaded_file_with_a_non_ascii_name_keeps_it_in_filename_star()
    {
        await UploadFile("x"u8.ToArray(), ("X-Extension", "py"), ("X-File-Name", Uri.EscapeDataString("資料.py")));

        var data = await _http.SendAsync(Request(HttpMethod.Get, "/clipboard/data"));
        Assert.Equal(HttpStatusCode.OK, data.StatusCode);
        Assert.Equal("資料.py", data.Content.Headers.ContentDisposition!.FileNameStar);
    }

    [Fact]
    public async Task File_over_kestrels_default_30_mb_limit_is_accepted()
    {
        var response = await UploadFile(new byte[40 * 1024 * 1024], ("X-Extension", "abc"));

        response.EnsureSuccessStatusCode();
        Assert.Equal("clipboard.abc", (await Meta()).GetProperty("fileName").GetString());
    }

    [Fact]
    public async Task Copied_file_without_a_name_is_called_clipboard()
    {
        await UploadFile([1, 2, 3], ("X-Extension", "zip"));
        Assert.Equal("clipboard.zip", (await Meta()).GetProperty("fileName").GetString());
    }

    [Fact]
    public async Task Shared_file_with_a_device_name_is_renamed()
    {
        await UploadFile("x"u8.ToArray(), ("X-Extension", "txt"), ("X-File-Name", "nul.txt"));
        Assert.Equal("_nul.txt", (await Meta()).GetProperty("fileName").GetString());
    }

    [Fact]
    public async Task Web_page_shared_as_html_becomes_its_address()
    {
        var page = "<html><head><link rel=\"canonical\" href=\"https://example.com/page\"></head><body>x</body></html>";
        await UploadFile(Encoding.UTF8.GetBytes(page), ("X-Extension", "html"));

        Assert.Equal("text", (await Meta()).GetProperty("type").GetString());
        Assert.Equal("https://example.com/page", Assert.Single(_received).Text);
    }

    [Fact]
    public async Task Empty_upload_is_rejected()
    {
        var response = await UploadText("");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(_received);
    }
}
