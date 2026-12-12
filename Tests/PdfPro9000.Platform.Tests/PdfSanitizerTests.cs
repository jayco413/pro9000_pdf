using PdfPro9000.Domain.Models;
using PdfPro9000.Platform.Pdfium;
using PdfPro9000.Platform.Structure;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Advanced;
using PdfSharp.Pdf.IO;

namespace PdfPro9000.Platform.Tests
{
    public class PdfSanitizerTests
    {
        [Fact]
        public async Task RemovesHiddenInformation()
        {
            var source = Loaded();

            var (bytes, removed) = await PdfSanitizer.SanitizeAsync(source, null, new SanitizeOptions(Comments: true));

            Assert.Equal(new[] { "XMP metadata", "attached files", "comments", "document properties", "private application data", "scripts" }, removed);
            using var document = PdfReader.Open(new MemoryStream(bytes), PdfDocumentOpenMode.Import);
            Assert.True(string.IsNullOrEmpty(document.Info.Author));
            Assert.True(string.IsNullOrEmpty(document.Info.Title));
            var catalog = document.Internals.Catalog;

            // PDFsharp writes a fresh XMP packet from the (now empty) properties when it saves; the old one is gone.
            Assert.DoesNotContain("Hidden title", System.Text.Encoding.UTF8.GetString(catalog.Elements.GetDictionary("/Metadata")?.Stream?.UnfilteredValue ?? Array.Empty<byte>()));
            Assert.False(catalog.Elements.ContainsKey("/OpenAction"));
            Assert.False(catalog.Elements.ContainsKey("/PieceInfo"));
            var names = catalog.Elements.GetDictionary("/Names");
            Assert.False(names?.Elements.ContainsKey("/JavaScript") ?? false);
            Assert.False(names?.Elements.ContainsKey("/EmbeddedFiles") ?? false);
            var annotations = document.Pages[0].Elements.GetArray("/Annots")!;
            var link = Assert.IsType<PdfDictionary>(Assert.Single(annotations.Elements.Select(e => ((PdfReference)e).Value)));
            Assert.Equal("/Link", link.Elements.GetName("/Subtype"));

            // The file is still a working PDF with its page.
            await using var reopened = await PdfiumDocument.OpenAsync(bytes);
            Assert.Equal(1, reopened.PageCount);

            // And nothing removed is still in the file's bytes.
            var text = System.Text.Encoding.Latin1.GetString(bytes);
            Assert.DoesNotContain("Jay Secret", text);
            Assert.DoesNotContain("app.alert", text);
            Assert.DoesNotContain("attached-secret", text);
        }

        [Fact]
        public async Task KeepsWhatWasNotChosen()
        {
            var source = Loaded();

            var (bytes, removed) = await PdfSanitizer.SanitizeAsync(source, null, new SanitizeOptions(Metadata: false, Scripts: false, Attachments: false, Comments: false, PrivateData: false));

            Assert.Empty(removed);
            Assert.Same(source, bytes);
        }

        /// <summary>A page with properties, XMP, a script on open, an attachment, a comment, a link and private data.</summary>
        private static byte[] Loaded()
        {
            using var document = new PdfDocument();
            document.Info.Author = "Jay Secret";
            document.Info.Title = "Hidden title";
            var page = document.AddPage();
            var catalog = document.Internals.Catalog;

            var xmp = new PdfDictionary(document);
            xmp.Elements["/Type"] = new PdfName("/Metadata");
            xmp.Elements["/Subtype"] = new PdfName("/XML");
            xmp.CreateStream(System.Text.Encoding.ASCII.GetBytes("<x:xmpmeta>Jay Secret</x:xmpmeta>"));
            document.Internals.AddObject(xmp);
            catalog.Elements["/Metadata"] = xmp.Reference!;

            var script = new PdfDictionary(document);
            script.Elements["/S"] = new PdfName("/JavaScript");
            script.Elements["/JS"] = new PdfString("app.alert('hi');");
            catalog.Elements["/OpenAction"] = script;

            var file = new PdfDictionary(document);
            file.Elements["/Type"] = new PdfName("/EmbeddedFile");
            file.CreateStream(System.Text.Encoding.ASCII.GetBytes("attached-secret"));
            document.Internals.AddObject(file);
            var spec = new PdfDictionary(document);
            spec.Elements["/Type"] = new PdfName("/Filespec");
            spec.Elements["/F"] = new PdfString("notes.txt");
            var ef = new PdfDictionary(document);
            ef.Elements["/F"] = file.Reference!;
            spec.Elements["/EF"] = ef;
            var embedded = new PdfDictionary(document);
            embedded.Elements["/Names"] = new PdfArray(document, new PdfString("notes.txt"), spec);
            var javaScripts = new PdfDictionary(document);
            javaScripts.Elements["/Names"] = new PdfArray(document);
            var names = new PdfDictionary(document);
            names.Elements["/EmbeddedFiles"] = embedded;
            names.Elements["/JavaScript"] = javaScripts;
            catalog.Elements["/Names"] = names;

            var piece = new PdfDictionary(document);
            piece.Elements["/Private"] = new PdfString("app data");
            catalog.Elements["/PieceInfo"] = piece;

            var annotations = new PdfArray(document);
            foreach (var subtype in new[] { "/Text", "/Link" })
            {
                var annotation = new PdfDictionary(document);
                annotation.Elements["/Type"] = new PdfName("/Annot");
                annotation.Elements["/Subtype"] = new PdfName(subtype);
                annotation.Elements["/Rect"] = new PdfArray(document, new PdfInteger(10), new PdfInteger(10), new PdfInteger(50), new PdfInteger(50));
                document.Internals.AddObject(annotation);
                annotations.Elements.Add(annotation.Reference!);
            }

            page.Elements["/Annots"] = annotations;
            using var output = new MemoryStream();
            document.Save(output, false);
            return output.ToArray();
        }
    }
}
