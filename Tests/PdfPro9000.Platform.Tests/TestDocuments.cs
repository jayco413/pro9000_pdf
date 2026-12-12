using System.Globalization;
using System.Text;
using PdfPro9000.Platform.Pdfium;

namespace PdfPro9000.Platform.Tests
{
    /// <summary>
    /// Builds small PDFs for tests: blank Letter pages with text written through the app's own content writer,
    /// and a hand-written one-field form.
    /// </summary>
    public static class TestDocuments
    {
        public const double LetterWidth = 612;
        public const double LetterHeight = 792;

        /// <summary>
        /// A document with one Letter page per string, each string written near the top-left of its page.
        /// </summary>
        public static async Task<byte[]> WithPagesAsync(params string[] pageTexts)
        {
            // A white 8.5 x 11 inch image at 72 dpi gives a Letter page.
            var blank = new byte[612 * 792 * 4];
            Array.Fill(blank, (byte)255);
            var image = new PageImage(new RenderedPage(blank, 612, 792, 612 * 4), 72, 72);
            var bytes = await PdfDocumentBuilder.FromImagesAsync(Enumerable.Repeat(image, pageTexts.Length).ToArray());
            await using var document = await PdfiumDocument.OpenAsync(bytes);
            var writer = new PdfContentWriter(document);
            for (var i = 0; i < pageTexts.Length; i++)
            {
                await writer.AddTextAsync(i, 72, 72, pageTexts[i], 24, Domain.Models.MarkupColor.Black);
            }

            return await document.SaveAsync();
        }

        /// <summary>
        /// A one-page PDF with a single text field named "Name" at (100, 600)-(300, 630).
        /// </summary>
        public static byte[] SimpleForm() => Build(new[]
        {
            "<< /Type /Catalog /Pages 2 0 R /AcroForm << /Fields [4 0 R] /DA (/Helv 12 Tf 0 g) /DR << /Font << /Helv 5 0 R >> >> >> >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Annots [4 0 R] >>",
            "<< /Type /Annot /Subtype /Widget /FT /Tx /T (Name) /Rect [100 600 300 630] /P 3 0 R /F 4 /DA (/Helv 12 Tf 0 g) >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
        });

        /// <summary>
        /// A form with an unsigned signature field "Signature" at (100, 100)-(300, 150) and a push button "Print" at
        /// (400, 100)-(500, 130), neither of which the field list shows.
        /// </summary>
        public static byte[] ButtonAndSignatureFields() => Build(new[]
        {
            "<< /Type /Catalog /Pages 2 0 R /AcroForm << /Fields [4 0 R 5 0 R] >> >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Annots [4 0 R 5 0 R] >>",
            "<< /Type /Annot /Subtype /Widget /FT /Sig /T (Signature) /Rect [100 100 300 150] /P 3 0 R /F 4 >>",
            "<< /Type /Annot /Subtype /Widget /FT /Btn /Ff 65536 /T (Print) /Rect [400 100 500 130] /P 3 0 R /F 4 >>",
        });

        /// <summary>
        /// A filled-in form: field "Ssn" (value Secret123, with a drawn appearance) is its own widget at
        /// (100, 600)-(300, 630); field "Acct" (value Hidden456) keeps its value on the parent of a widget at
        /// (100, 500)-(300, 530).
        /// </summary>
        public static byte[] FilledFields()
        {
            const string Appearance = "/Tx BMC BT /Helv 12 Tf 2 8 Td (Secret123) Tj ET EMC";
            return Build(new[]
            {
                "<< /Type /Catalog /Pages 2 0 R /AcroForm << /Fields [4 0 R 7 0 R] /DA (/Helv 12 Tf 0 g) /DR << /Font << /Helv 5 0 R >> >> >> >>",
                "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
                "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Annots [4 0 R 8 0 R] >>",
                "<< /Type /Annot /Subtype /Widget /FT /Tx /T (Ssn) /V (Secret123) /Rect [100 600 300 630] /P 3 0 R /F 4 /DA (/Helv 12 Tf 0 g) /AP << /N 6 0 R >> >>",
                "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
                string.Create(CultureInfo.InvariantCulture, $"<< /Type /XObject /Subtype /Form /BBox [0 0 200 30] /Resources << /Font << /Helv 5 0 R >> >> /Length {Appearance.Length} >>\nstream\n{Appearance}\nendstream"),
                "<< /FT /Tx /T (Acct) /V (Hidden456) /Kids [8 0 R] >>",
                "<< /Type /Annot /Subtype /Widget /Parent 7 0 R /Rect [100 500 300 530] /P 3 0 R /F 4 /DA (/Helv 12 Tf 0 g) >>",
            });
        }

        /// <summary>
        /// A one-page form like a tax form: fields "A" at (100, 600)-(300, 630) and "B" at (100, 550)-(300, 580), and a
        /// read-only "Total" whose JavaScript calculation adds them and formats the result with two decimals.
        /// </summary>
        public static byte[] CalculatingForm() => Build(new[]
        {
            "<< /Type /Catalog /Pages 2 0 R /AcroForm << /Fields [4 0 R 5 0 R 6 0 R] /CO [6 0 R] /DA (/Helv 12 Tf 0 g) /DR << /Font << /Helv 7 0 R >> >> >> >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Annots [4 0 R 5 0 R 6 0 R] >>",
            "<< /Type /Annot /Subtype /Widget /FT /Tx /T (A) /Rect [100 600 300 630] /P 3 0 R /F 4 /DA (/Helv 12 Tf 0 g) >>",
            "<< /Type /Annot /Subtype /Widget /FT /Tx /T (B) /Rect [100 550 300 580] /P 3 0 R /F 4 /DA (/Helv 12 Tf 0 g) >>",
            "<< /Type /Annot /Subtype /Widget /FT /Tx /T (Total) /Ff 1 /Rect [100 500 300 530] /P 3 0 R /F 4 /DA (/Helv 12 Tf 0 g) "
                + "/AA << /C << /S /JavaScript /JS (event.value = Number\\(this.getField\\(\"A\"\\).value\\) + Number\\(this.getField\\(\"B\"\\).value\\);) >> "
                + "/F << /S /JavaScript /JS (AFNumber_Format\\(2, 0, 0, 0, \"\", true\\);) >> >> >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
        });

        /// <summary>
        /// A one-page PDF with the given media box and /Rotate, painted with a black square filling the top-left
        /// quarter-width, half-height corner of the box in page space (before rotation).
        /// </summary>
        public static byte[] MarkedPage(double left, double bottom, double width, double height, int rotate = 0)
        {
            var content = string.Create(CultureInfo.InvariantCulture, $"0 g {left} {bottom + (height / 2)} {width / 4} {height / 2} re f");
            return Build(new[]
            {
                "<< /Type /Catalog /Pages 2 0 R >>",
                "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
                string.Create(CultureInfo.InvariantCulture, $"<< /Type /Page /Parent 2 0 R /MediaBox [{left} {bottom} {left + width} {bottom + height}] /Rotate {rotate * 90} /Contents 4 0 R >>"),
                string.Create(CultureInfo.InvariantCulture, $"<< /Length {content.Length} >>\nstream\n{content}\nendstream"),
            });
        }

        /// <summary>
        /// A Letter page drawn by <paramref name="content"/>, whose resources name Helvetica as /F1, a 100 x 100 mid-gray
        /// RGB image as /Im1, and a form as /Fm1 that writes "Inside" at its origin.
        /// </summary>
        public static byte[] ContentPage(string content, int rotate = 0)
        {
            var pixels = string.Concat(Enumerable.Repeat("808080", 100 * 100)) + ">";
            const string FormContent = "BT /F1 12 Tf 0 0 Td (Inside) Tj ET";
            return Build(new[]
            {
                "<< /Type /Catalog /Pages 2 0 R >>",
                "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
                string.Create(CultureInfo.InvariantCulture, $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Rotate {rotate * 90} /Resources << /Font << /F1 5 0 R >> /XObject << /Im1 6 0 R /Fm1 7 0 R >> >> /Contents 4 0 R >>"),
                string.Create(CultureInfo.InvariantCulture, $"<< /Length {content.Length} >>\nstream\n{content}\nendstream"),
                "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
                string.Create(CultureInfo.InvariantCulture, $"<< /Type /XObject /Subtype /Image /Width 100 /Height 100 /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /ASCIIHexDecode /Length {pixels.Length} >>\nstream\n{pixels}\nendstream"),
                string.Create(CultureInfo.InvariantCulture, $"<< /Type /XObject /Subtype /Form /BBox [0 -5 60 15] /Resources << /Font << /F1 5 0 R >> >> /Length {FormContent.Length} >>\nstream\n{FormContent}\nendstream"),
            });
        }

        private static byte[] Build(string[] objects)
        {
            var pdf = new StringBuilder("%PDF-1.7\n");
            var offsets = new List<int>();
            for (var i = 0; i < objects.Length; i++)
            {
                offsets.Add(Encoding.ASCII.GetByteCount(pdf.ToString()));
                pdf.Append(CultureInfo.InvariantCulture, $"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
            }

            var xref = Encoding.ASCII.GetByteCount(pdf.ToString());
            pdf.Append(CultureInfo.InvariantCulture, $"xref\n0 {objects.Length + 1}\n0000000000 65535 f \n");
            foreach (var offset in offsets)
            {
                pdf.Append(CultureInfo.InvariantCulture, $"{offset:D10} 00000 n \n");
            }

            pdf.Append(CultureInfo.InvariantCulture, $"trailer\n<< /Size {objects.Length + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
            return Encoding.ASCII.GetBytes(pdf.ToString());
        }
    }
}
