using PdfPro9000.Domain.Models;
using PdfPro9000.Platform.Pdfium;
using PdfPro9000.Platform.Security;

namespace PdfPro9000.Platform.Tests
{
    public class PdfSecurityEditorTests
    {
        [Fact]
        public async Task Protect_RequiresThePasswordAndRemoveSecurityLiftsIt()
        {
            var bytes = await TestDocuments.WithPagesAsync("Private");
            var protectedBytes = await new PdfSecurityEditor(new FixedClock()).ProtectAsync(bytes, new ProtectionOptions("open-sesame", "owner", true, false, false), null);

            var missing = await Assert.ThrowsAsync<PdfPasswordException>(() => PdfiumDocument.OpenAsync(protectedBytes));
            Assert.False(missing.PasswordWasGiven);
            await Assert.ThrowsAsync<PdfPasswordException>(() => PdfiumDocument.OpenAsync(protectedBytes, "wrong"));
            await using var document = await PdfiumDocument.OpenAsync(protectedBytes, "open-sesame");
            Assert.True(document.IsEncrypted);
            Assert.Contains("Private", (await new PdfTextReader(document).GetPageTextAsync(0)).Text);

            var unprotected = await document.SaveAsync(removeSecurity: true);

            await using var plain = await PdfiumDocument.OpenAsync(unprotected);
            Assert.False(plain.IsEncrypted);
        }

        [Fact]
        public async Task Limits_WithoutAPermissionsPassword_AreRefused()
        {
            var bytes = await TestDocuments.WithPagesAsync("A");
            var editor = new PdfSecurityEditor(new FixedClock());

            var error = await Assert.ThrowsAsync<PdfOperationException>(() => editor.ProtectAsync(bytes, new ProtectionOptions("open-sesame", string.Empty, true, false, true), null));

            Assert.Contains("permissions password", error.Message);
            var same = await Assert.ThrowsAsync<PdfOperationException>(() => editor.ProtectAsync(bytes, new ProtectionOptions("open-sesame", "open-sesame", true, false, true), null));
            Assert.Contains("must be different", same.Message);
            Assert.NotEmpty(await editor.ProtectAsync(bytes, new ProtectionOptions("open-sesame", string.Empty, true, true, true), null));
        }

        [Fact]
        public async Task SetMetadata_WritesDocumentInformation()
        {
            var bytes = await TestDocuments.WithPagesAsync("A");

            var updated = await new PdfSecurityEditor(new FixedClock()).SetMetadataAsync(bytes, new MetadataUpdate("Quarterly Report", "Jay", "Numbers", "q4, report"), null);

            await using var document = await PdfiumDocument.OpenAsync(updated);
            var properties = await new PdfNavigationReader(document).GetPropertiesAsync();
            Assert.Equal("Quarterly Report", properties.Title);
            Assert.Equal("Jay", properties.Author);
            Assert.Equal("q4, report", properties.Keywords);
        }
    }
}
