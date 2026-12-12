using System.Text;
using System.Text.Json;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Domain.Tests
{
    public sealed class BrowserHostTests : IDisposable
    {
        private static readonly byte[] SmallPdf = Encoding.ASCII.GetBytes("%PDF-1.7\n1 0 obj << >> endobj\n%%EOF\n");

        private readonly string _folder = Path.Combine(Path.GetTempPath(), "PdfPro9000.Tests", Guid.NewGuid().ToString("N"));
        private readonly List<string> _opened = [];

        public void Dispose()
        {
            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, recursive: true);
            }
        }

        [Fact]
        public async Task Messages_RoundTripWithTheLengthFirst()
        {
            using var stream = new MemoryStream();
            await NativeMessaging.WriteAsync(stream, "{\"ok\":true}");
            await NativeMessaging.WriteAsync(stream, "{\"é\":1}");

            Assert.Equal(11, BitConverter.ToInt32(stream.ToArray(), 0));
            stream.Position = 0;
            Assert.Equal("{\"ok\":true}", await NativeMessaging.ReadAsync(stream));
            Assert.Equal("{\"é\":1}", await NativeMessaging.ReadAsync(stream));
            Assert.Null(await NativeMessaging.ReadAsync(stream));
        }

        [Fact]
        public async Task CutOffOrOversizedMessages_AreRefused()
        {
            using var cut = new MemoryStream([10, 0, 0, 0, (byte)'{']);
            await Assert.ThrowsAsync<InvalidDataException>(() => NativeMessaging.ReadAsync(cut));

            using var huge = new MemoryStream(BitConverter.GetBytes(NativeMessaging.MaxMessageBytes + 1));
            await Assert.ThrowsAsync<InvalidDataException>(() => NativeMessaging.ReadAsync(huge));
        }

        [Theory]
        [InlineData(new[] { "chrome-extension://aigpphdnalihgcbljkhahkcpbooalhob/", "--parent-window=0" }, true)]
        [InlineData(new[] { @"C:\Program Files\PDF Pro 9000\BrowserHost\com.pdfpro9000.open.firefox.json", "open@pdfpro9000" }, true)]
        [InlineData(new[] { "/usr/lib/mozilla/native-messaging-hosts/com.pdfpro9000.open.json", "open@pdfpro9000" }, true)]
        [InlineData(new[] { @"C:\Docs\report.pdf" }, false)]
        [InlineData(new[] { @"C:\Docs\settings.json", "other" }, false)]
        [InlineData(new string[0], false)]
        public void HostLaunches_AreToldApartFromOpeningFiles(string[] args, bool expected)
        {
            Assert.Equal(expected, BrowserHostNames.IsHostLaunch(args));
        }

        [Theory]
        [InlineData("report.pdf", "report.pdf")]
        [InlineData("Annual Report", "Annual Report.pdf")]
        [InlineData("../../etc/passwd", "passwd.pdf")]
        [InlineData(@"C:\Windows\evil.PDF", "evil.pdf")]
        [InlineData("a<b>c:d\"e|f?g*h.pdf", "a_b_c_d_e_f_g_h.pdf")]
        [InlineData("CON.pdf", "_CON.pdf")]
        [InlineData("nul.txt", "_nul.txt.pdf")]
        [InlineData("  ...  ", "document.pdf")]
        [InlineData(null, "document.pdf")]
        public void SuggestedNames_BecomeSafePdfNames(string? suggested, string expected)
        {
            Assert.Equal(expected, DownloadNames.Safe(suggested));
        }

        [Fact]
        public void LongNames_AreShortened_AndTakenNamesNumbered()
        {
            Assert.Equal(DownloadNames.MaxStemLength + 4, DownloadNames.Safe(new string('x', 300)).Length);

            var taken = new HashSet<string> { "a.pdf", "a (2).pdf" };
            Assert.Equal("a (3).pdf", DownloadNames.Unique("a.pdf", taken.Contains));
            Assert.Equal("b.pdf", DownloadNames.Unique("b.pdf", taken.Contains));
        }

        [Fact]
        public async Task APdfSentInPieces_IsSavedAndOpened()
        {
            var replies = await RunAsync(
                Message(new { type = "begin", name = "Lease.pdf", size = SmallPdf.Length }),
                Message(new { type = "chunk", data = Convert.ToBase64String(SmallPdf[..10]) }),
                Message(new { type = "chunk", data = Convert.ToBase64String(SmallPdf[10..]) }),
                Message(new { type = "end" }));

            Assert.Equal(new[] { "{\"ok\":true}" }, replies);
            var path = Assert.Single(_opened);
            Assert.Equal(Path.Combine(_folder, "Lease.pdf"), path);
            Assert.Equal(SmallPdf, await File.ReadAllBytesAsync(path));
        }

        [Fact]
        public async Task AWebPageInsteadOfAPdf_IsRefusedAndDeleted()
        {
            var page = Encoding.UTF8.GetBytes("<!DOCTYPE html><title>Sign in</title>");
            var replies = await RunAsync(
                Message(new { type = "begin", name = "file.pdf", size = page.Length }),
                Message(new { type = "chunk", data = Convert.ToBase64String(page) }),
                Message(new { type = "end" }));

            Assert.False(Ok(Assert.Single(replies)));
            Assert.Contains("isn't a PDF", Error(replies[0]));
            Assert.Empty(_opened);
            Assert.Empty(Directory.GetFiles(_folder));
        }

        [Fact]
        public async Task ADownloadCutOffPartWay_IsDeleted()
        {
            var replies = await RunAsync(
                Message(new { type = "begin", name = "file.pdf", size = 100 }),
                Message(new { type = "chunk", data = Convert.ToBase64String(SmallPdf) }));

            Assert.Empty(replies);
            Assert.Empty(_opened);
            Assert.Empty(Directory.GetFiles(_folder));
        }

        [Fact]
        public async Task TooLargeDamagedOrOutOfOrderTransfers_AreRefused()
        {
            var replies = await RunAsync(
                Message(new { type = "begin", name = "big.pdf", size = BrowserHostSession.MaxBytes + 1 }),
                Message(new { type = "chunk", data = Convert.ToBase64String(SmallPdf) }),
                Message(new { type = "begin", name = "bad.pdf", size = 10 }),
                Message(new { type = "chunk", data = "not base64!" }),
                Message(new { type = "end" }),
                Message(new { type = "shutdown" }),
                "not json");

            Assert.Equal(6, replies.Count);
            Assert.All(replies, r => Assert.False(Ok(r)));
            Assert.Contains("too large", Error(replies[0]));
            Assert.Contains("out of order", Error(replies[1]));
            Assert.Contains("damaged", Error(replies[2]));
            Assert.Contains("out of order", Error(replies[3]));
            Assert.Empty(_opened);
        }

        [Fact]
        public async Task LocalFiles_OpenDirectly_ButOnlyFilesThatExist()
        {
            Directory.CreateDirectory(_folder);
            var local = Path.Combine(_folder, "local file.pdf");
            await File.WriteAllBytesAsync(local, SmallPdf);

            var replies = await RunAsync(
                Message(new { type = "open-file", url = new Uri(local).AbsoluteUri }),
                Message(new { type = "open-file", url = new Uri(Path.Combine(_folder, "missing.pdf")).AbsoluteUri }),
                Message(new { type = "open-file", url = "https://example.com/a.pdf" }));

            Assert.True(Ok(replies[0]));
            Assert.Contains("couldn't be found", Error(replies[1]));
            Assert.Contains("Only files on this computer", Error(replies[2]));
            Assert.Equal(new[] { local }, _opened);
        }

        [Fact]
        public async Task WhenTheAppCantBeStarted_TheLaunchersMessageIsReported()
        {
            Directory.CreateDirectory(_folder);
            var local = Path.Combine(_folder, "local.pdf");
            await File.WriteAllBytesAsync(local, SmallPdf);
            var session = new BrowserHostSession(_folder, _ => throw new IOException("PDF Pro 9000 couldn't be found. Reinstall it."));

            var reply = session.Handle(Message(new { type = "open-file", url = new Uri(local).AbsoluteUri }));

            Assert.Equal("PDF Pro 9000 couldn't be found. Reinstall it.", Error(reply!));
        }

        [Theory]
        [InlineData("file://attacker.example/share/x.pdf")]
        [InlineData("file:////attacker.example/share/x.pdf")]
        public void NetworkFileUrls_AreRefused_WithoutBeingTouched(string url)
        {
            var reply = new BrowserHostSession(_folder, _opened.Add).Handle(Message(new { type = "open-file", url }));

            Assert.Contains("Only files on this computer", Error(reply!));
            Assert.Empty(_opened);
        }

        [Theory]
        [InlineData("{\"type\":1}")]
        [InlineData("{\"type\":\"begin\",\"name\":\"a.pdf\",\"size\":\"x\"}")]
        [InlineData("[1,2]")]
        public async Task ValuesOfTheWrongKind_DontStopTheHost(string message)
        {
            var exception = await Record.ExceptionAsync(() => RunAsync(message));

            Assert.Null(exception);
            Assert.Empty(_opened);
        }

        [Fact]
        public void OnLinux_TheFolderIsTheOwnersOnly_AndALinkedFolderIsRefused()
        {
            if (OperatingSystem.IsWindows())
            {
                return;
            }

            var folder = Path.Combine(_folder, "PdfPro9000", "From browser");
            Assert.True(DownloadFolder.Prepare(folder));
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(folder));

            var elsewhere = Directory.CreateDirectory(Path.Combine(_folder, "elsewhere")).FullName;
            Directory.CreateDirectory(Path.Combine(_folder, "Linked"));
            var linked = Path.Combine(_folder, "Linked", "From browser");
            Directory.CreateSymbolicLink(linked, elsewhere);
            Assert.False(DownloadFolder.IsSafe(linked));

            File.WriteAllBytes(Path.Combine(elsewhere, "keep.pdf"), SmallPdf);
            File.SetLastWriteTimeUtc(Path.Combine(elsewhere, "keep.pdf"), DateTime.UtcNow.AddDays(-30));
            new BrowserHostSession(linked, _opened.Add).RemoveOldDownloads(DateTime.UtcNow);
            Assert.True(File.Exists(Path.Combine(elsewhere, "keep.pdf")));
        }

        [Fact]
        public void OldDownloads_AreRemoved_NewOnesKept()
        {
            // Made the way the host makes it: cleanup skips a folder other users could get into.
            Assert.True(DownloadFolder.Prepare(_folder));
            var old = Path.Combine(_folder, "old.pdf");
            var recent = Path.Combine(_folder, "recent.pdf");
            File.WriteAllBytes(old, SmallPdf);
            File.WriteAllBytes(recent, SmallPdf);
            var now = DateTime.UtcNow;
            File.SetLastWriteTimeUtc(old, now - BrowserHostSession.KeepDownloads - TimeSpan.FromHours(1));

            new BrowserHostSession(_folder, _opened.Add).RemoveOldDownloads(now);

            Assert.Equal(new[] { recent }, Directory.GetFiles(_folder));
        }

        private async Task<List<string>> RunAsync(params string[] messages)
        {
            using var input = new MemoryStream();
            foreach (var message in messages)
            {
                await NativeMessaging.WriteAsync(input, message);
            }

            input.Position = 0;
            using var output = new MemoryStream();
            await new BrowserHostSession(_folder, _opened.Add).RunAsync(input, output);

            output.Position = 0;
            var replies = new List<string>();
            while (await NativeMessaging.ReadAsync(output) is { } reply)
            {
                replies.Add(reply);
            }

            return replies;
        }

        private static string Message(object value) => JsonSerializer.Serialize(value);

        private static bool Ok(string reply) => JsonDocument.Parse(reply).RootElement.GetProperty("ok").GetBoolean();

        private static string Error(string reply) => JsonDocument.Parse(reply).RootElement.GetProperty("error").GetString() ?? string.Empty;
    }
}
