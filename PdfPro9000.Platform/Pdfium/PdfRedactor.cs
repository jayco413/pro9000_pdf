using System.Runtime.InteropServices;
using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>
    /// Removes what lies under redaction marks while keeping the rest of the page as it was: characters under a mark
    /// are taken out of their text (the rest is rebuilt in place, still selectable), image pixels under a mark are
    /// blacked out, shapes inside a mark are dropped, and comments touching a mark are deleted. Black boxes are drawn
    /// over the marks. A page whose content can't be edited exactly (content in shared forms, masked images, text
    /// that doesn't rebuild identically) is turned into an image instead, as before.
    /// </summary>
    public sealed class PdfRedactor
    {
        /// <summary>How far, in points, a rebuilt character may move before the rebuild is not trusted.</summary>
        private const double OriginTolerance = 0.75;

        /// <summary>The largest page PDF allows; scratch pages use it so any text position fits.</summary>
        private const double ScratchSize = 14400;

        /// <summary>How far up a field's parents the value is cleared; real forms nest a few levels at most.</summary>
        private const int MaxFieldDepth = 8;

        private readonly PdfiumDocument _document;

        /// <param name="document">The open document to redact.</param>
        public PdfRedactor(PdfiumDocument document)
        {
            _document = document;
        }

        /// <summary>Form field widgets removed so far; their fields are still listed in the form until it is pruned.</summary>
        public int RemovedFields { get; private set; }

        /// <summary>
        /// Redacts a whole file as one change: a separate copy is redacted and saved in full (no earlier revision kept),
        /// then, if form fields were under the marks, the fields left without a widget are dropped from the form, since
        /// a field's value can live on a parent PDFium can't reach.
        /// </summary>
        /// <param name="bytes">The document as it is now.</param>
        /// <param name="password">The password it opens with.</param>
        /// <param name="marks">Areas to remove, by zero-based page.</param>
        /// <param name="fallbackDpi">Resolution for a page that has to become an image.</param>
        public static async Task<RedactionResult> ApplyToFileAsync(byte[] bytes, string? password, IReadOnlyDictionary<int, IReadOnlyList<PdfRect>> marks, int fallbackDpi)
        {
            ArgumentNullException.ThrowIfNull(marks);
            await using var copy = await PdfiumDocument.OpenAsync(bytes, password);
            var redactor = new PdfRedactor(copy);
            copy.RequireFullSave();
            var asImages = 0;
            foreach (var (page, areas) in marks.OrderBy(m => m.Key))
            {
                asImages += await redactor.RedactAsync(page, areas, fallbackDpi) == RedactionMethod.PageImage ? 1 : 0;
            }

            var redacted = await copy.SaveAsync();
            if (redactor.RemovedFields > 0)
            {
                redacted = Structure.PdfFormPruner.DropFieldsWithoutWidgets(redacted, password);
            }

            return new RedactionResult(redacted, asImages);
        }

        /// <summary>Redacts one page and says whether its text was kept or the page became an image.</summary>
        /// <param name="pageIndex">Zero-based page.</param>
        /// <param name="areas">Areas to remove, in page space.</param>
        /// <param name="fallbackDpi">Resolution for a page that has to become an image.</param>
        public async Task<RedactionMethod> RedactAsync(int pageIndex, IReadOnlyList<PdfRect> areas, int fallbackDpi)
        {
            ArgumentNullException.ThrowIfNull(areas);
            if (areas.Count == 0)
            {
                return RedactionMethod.KeptText;
            }

            // An incremental save would keep the redacted content in the earlier revision; the signatures this would
            // protect are broken by the redaction anyway.
            _document.RequireFullSave();
            if (await _document.Thread.InvokeAsync(() => TryRedactObjects(pageIndex, areas)))
            {
                return RedactionMethod.KeptText;
            }

            await new PdfContentWriter(_document).RedactAsync(pageIndex, areas, fallbackDpi);
            return RedactionMethod.PageImage;
        }

        /// <summary>
        /// Plans and checks every change first, and only then edits the page, so a false return leaves it untouched.
        /// </summary>
        private bool TryRedactObjects(int pageIndex, IReadOnlyList<PdfRect> areas)
        {
            var page = _document.GetPage(pageIndex);
            var objects = Enumerable.Range(0, PdfiumNative.FPDFPage_CountObjects(page))
                .Select(i => PdfiumNative.FPDFPage_GetObject(page, i))
                .ToList();
            PdfiumNative.FPDF_GetPageBoundingBox(page, out var pageBox);
            var pageWidth = Math.Abs(pageBox.Right - pageBox.Left);
            var pageHeight = Math.Abs(pageBox.Top - pageBox.Bottom);
            var blackedImages = new Dictionary<IntPtr, IntPtr>();
            var replacements = new Dictionary<IntPtr, List<IntPtr>>();
            try
            {
                foreach (var item in objects)
                {
                    var bounds = Bounds(item);
                    var type = PdfiumNative.FPDFPageObj_GetType(item);
                    if (!RedactionGeometry.Touches(bounds, areas) || RedactionGeometry.Covers(bounds, areas))
                    {
                        continue;
                    }

                    // Vector art can't be cut at the mark's edge, and a part under the box could be uncovered again.
                    if (type == PdfiumNative.PageObjShading
                        || (type == PdfiumNative.PageObjPath && !RedactionGeometry.PathCanStay(bounds, PdfiumNative.FPDFPath_CountSegments(item), pageWidth, pageHeight)))
                    {
                        return false;
                    }

                    // A form's content may be shared with other pages, so editing it in place could change them too.
                    if (type == PdfiumNative.PageObjForm)
                    {
                        return false;
                    }

                    if (type == PdfiumNative.PageObjImage)
                    {
                        if (BlackOut(page, item, areas) is not { } bitmap)
                        {
                            return false;
                        }

                        blackedImages[item] = bitmap;
                    }
                }

                var characters = ReadTextObjects(page, areas);
                foreach (var (textObject, chars) in characters.Where(entry => entry.Value.Any(c => c.Removed)))
                {
                    if (!objects.Contains(textObject))
                    {
                        // Text inside a form: see above.
                        return false;
                    }

                    if (BuildReplacements(textObject, chars) is not { } built)
                    {
                        return false;
                    }

                    replacements[textObject] = built;
                }

                Apply(page, objects, areas, replacements, blackedImages);
                replacements.Clear();
                return true;
            }
            finally
            {
                foreach (var bitmap in blackedImages.Values)
                {
                    PdfiumNative.FPDFBitmap_Destroy(bitmap);
                }

                // Replacements still here were never placed on the page.
                foreach (var created in replacements.Values.SelectMany(list => list))
                {
                    PdfiumNative.FPDFPageObj_Destroy(created);
                }
            }
        }

        private void Apply(IntPtr page, List<IntPtr> objects, IReadOnlyList<PdfRect> areas, Dictionary<IntPtr, List<IntPtr>> replacements, Dictionary<IntPtr, IntPtr> blackedImages)
        {
            // From the top of the stack down, so inserting replacements never shifts an index still to be visited.
            for (var i = objects.Count - 1; i >= 0; i--)
            {
                var item = objects[i];
                if (replacements.TryGetValue(item, out var words))
                {
                    Remove(page, item);
                    for (var k = 0; k < words.Count; k++)
                    {
                        PdfiumNative.FPDFPage_InsertObjectAtIndex(page, words[k], (nuint)(i + k));
                    }

                    continue;
                }

                if (blackedImages.TryGetValue(item, out var bitmap))
                {
                    PdfiumNative.FPDFImageObj_SetBitmap(IntPtr.Zero, 0, item, bitmap);
                    continue;
                }

                if (RedactionGeometry.Covers(Bounds(item), areas))
                {
                    Remove(page, item);
                }
            }

            foreach (var area in areas)
            {
                var box = PdfiumNative.FPDFPageObj_CreateNewRect((float)area.Left, (float)area.Bottom, (float)area.Width, (float)area.Height);
                PdfiumNative.FPDFPageObj_SetFillColor(box, 0, 0, 0, 255);
                PdfiumNative.FPDFPath_SetDrawMode(box, PdfiumNative.FillModeWinding, 0);
                PdfiumNative.FPDFPage_InsertObject(page, box);
            }

            // Comments and fields over the marks could still show or hold what was removed.
            for (var a = PdfiumNative.FPDFPage_GetAnnotCount(page) - 1; a >= 0; a--)
            {
                var annotation = PdfiumNative.FPDFPage_GetAnnot(page, a);
                var touches = PdfiumNative.FPDFAnnot_GetRect(annotation, out var rect) != 0
                    && RedactionGeometry.Touches(new PdfRect(rect.Left, Math.Min(rect.Bottom, rect.Top), rect.Right, Math.Max(rect.Bottom, rect.Top)), areas);
                if (touches && PdfiumNative.FPDFAnnot_GetSubtype(annotation) == PdfiumNative.AnnotWidget)
                {
                    ClearFieldValue(annotation);
                    RemovedFields++;
                }

                PdfiumNative.FPDFPage_CloseAnnot(annotation);
                if (touches)
                {
                    PdfiumNative.FPDFPage_RemoveAnnot(page, a);
                }
            }

            if (PdfiumNative.FPDFPage_GenerateContent(page) == 0)
            {
                throw new PdfOperationException("The page couldn't be redacted.");
            }
        }

        /// <summary>
        /// Empties a form field whose widget is being removed. The field stays listed in the form (PDFium can't remove
        /// it from there), so its value and drawn appearance are cleared, on the widget and on the parent fields the
        /// value may be inherited from.
        /// </summary>
        private static void ClearFieldValue(IntPtr widget)
        {
            for (var mode = 0; mode <= 2; mode++)
            {
                PdfiumNative.FPDFAnnot_SetAP(widget, mode, IntPtr.Zero);
            }

            if (PdfiumNative.FPDFAnnot_HasKey(widget, "V") != 0)
            {
                PdfiumNative.FPDFAnnot_SetStringValue(widget, "V", string.Empty);
            }

            var opened = new List<IntPtr>();
            try
            {
                var current = widget;
                for (var depth = 0; depth < MaxFieldDepth; depth++)
                {
                    var parent = PdfiumNative.FPDFAnnot_GetLinkedAnnot(current, "Parent");
                    if (parent == IntPtr.Zero)
                    {
                        break;
                    }

                    opened.Add(parent);
                    if (PdfiumNative.FPDFAnnot_HasKey(parent, "V") != 0)
                    {
                        PdfiumNative.FPDFAnnot_SetStringValue(parent, "V", string.Empty);
                    }

                    current = parent;
                }
            }
            finally
            {
                foreach (var handle in opened)
                {
                    PdfiumNative.FPDFPage_CloseAnnot(handle);
                }
            }
        }

        /// <summary>Every text object's characters, with which ones <paramref name="areas"/> remove.</summary>
        private static Dictionary<IntPtr, List<RedactedChar>> ReadTextObjects(IntPtr page, IReadOnlyList<PdfRect> areas)
        {
            var result = new Dictionary<IntPtr, List<RedactedChar>>();
            var textPage = PdfiumNative.FPDFText_LoadPage(page);
            if (textPage == IntPtr.Zero)
            {
                return result;
            }

            try
            {
                var count = PdfiumNative.FPDFText_CountChars(textPage);
                for (var i = 0; i < count; i++)
                {
                    var owner = PdfiumNative.FPDFText_GetTextObject(textPage, i);
                    if (owner == IntPtr.Zero || PdfiumNative.FPDFText_IsGenerated(textPage, i) == 1)
                    {
                        continue;
                    }

                    var value = (char)PdfiumNative.FPDFText_GetUnicode(textPage, i);
                    PdfiumNative.FPDFText_GetCharOrigin(textPage, i, out var x, out var y);
                    var removed = false;
                    if (areas.Count > 0)
                    {
                        PdfiumNative.FPDFText_GetLooseCharBox(textPage, i, out var box);
                        removed = RedactionGeometry.RemovesChar(new PdfRect(box.Left, Math.Min(box.Bottom, box.Top), box.Right, Math.Max(box.Bottom, box.Top)), areas);
                    }

                    if (!result.TryGetValue(owner, out var list))
                    {
                        result[owner] = list = new List<RedactedChar>();
                    }

                    list.Add(new RedactedChar(value, new PdfPoint(x, y), removed));
                }
            }
            finally
            {
                PdfiumNative.FPDFText_ClosePage(textPage);
            }

            return result;
        }

        /// <summary>
        /// New text objects holding the kept characters of <paramref name="original"/>, one per word, or one per
        /// character for words whose spacing doesn't come back exactly. Null when the text can't be rebuilt faithfully.
        /// </summary>
        private List<IntPtr>? BuildReplacements(IntPtr original, List<RedactedChar> chars)
        {
            var words = RedactionGeometry.KeptWords(chars.Select(c => c.Value).ToArray(), chars.Select(c => c.Removed).ToArray())
                .Select(word => chars.GetRange(word.Start, word.End - word.Start))
                .ToList();
            var built = words.Select(word => CreateText(original, word)).ToList();
            var drifted = Check(built.Zip(words).ToList(), out var wrongText);
            if (wrongText || built.Contains(IntPtr.Zero))
            {
                built.Where(item => item != IntPtr.Zero).ToList().ForEach(PdfiumNative.FPDFPageObj_Destroy);
                return null;
            }

            if (drifted.Count == 0)
            {
                return built;
            }

            // Character or word spacing in the original moves glyphs a plain rebuild doesn't; place those one by one.
            var result = new List<IntPtr>();
            var singles = new List<(IntPtr, List<RedactedChar>)>();
            for (var w = 0; w < words.Count; w++)
            {
                if (!drifted.Contains(w))
                {
                    result.Add(built[w]);
                    continue;
                }

                PdfiumNative.FPDFPageObj_Destroy(built[w]);
                foreach (var c in words[w])
                {
                    var single = CreateText(original, new List<RedactedChar> { c });
                    result.Add(single);
                    singles.Add((single, new List<RedactedChar> { c }));
                }
            }

            if (result.Contains(IntPtr.Zero) || Check(singles, out wrongText).Count > 0 || wrongText)
            {
                result.Where(item => item != IntPtr.Zero).ToList().ForEach(PdfiumNative.FPDFPageObj_Destroy);
                return null;
            }

            return result;
        }

        /// <summary>A text object like <paramref name="original"/> holding <paramref name="word"/>, starting at its first origin.</summary>
        private IntPtr CreateText(IntPtr original, List<RedactedChar> word)
        {
            var font = PdfiumNative.FPDFTextObj_GetFont(original);
            if (font == IntPtr.Zero || PdfiumNative.FPDFTextObj_GetFontSize(original, out var size) == 0
                || PdfiumNative.FPDFPageObj_GetMatrix(original, out var matrix) == 0)
            {
                return IntPtr.Zero;
            }

            var text = PdfiumNative.FPDFPageObj_CreateTextObj(_document.Handle, font, size);
            if (text == IntPtr.Zero)
            {
                return IntPtr.Zero;
            }

            if (PdfiumNative.FPDFText_SetText(text, new string(word.Select(c => c.Value).ToArray())) == 0)
            {
                PdfiumNative.FPDFPageObj_Destroy(text);
                return IntPtr.Zero;
            }

            matrix.E = (float)word[0].Origin.X;
            matrix.F = (float)word[0].Origin.Y;
            PdfiumNative.FPDFPageObj_SetMatrix(text, matrix);
            if (PdfiumNative.FPDFPageObj_GetFillColor(original, out var r, out var g, out var b, out var a) != 0)
            {
                PdfiumNative.FPDFPageObj_SetFillColor(text, r, g, b, a);
            }

            if (PdfiumNative.FPDFPageObj_GetStrokeColor(original, out r, out g, out b, out a) != 0)
            {
                PdfiumNative.FPDFPageObj_SetStrokeColor(text, r, g, b, a);
            }

            var mode = PdfiumNative.FPDFTextObj_GetTextRenderMode(original);
            if (mode >= 0)
            {
                PdfiumNative.FPDFTextObj_SetTextRenderMode(text, mode);
            }

            return text;
        }

        /// <summary>
        /// Places the new objects on a scratch page and reads them back as text. Returns the indexes of objects whose
        /// characters landed away from where they were; <paramref name="wrongText"/> is set when any character came back
        /// as different text (a glyph the font can't map back), which no rebuild can fix.
        /// </summary>
        private HashSet<int> Check(List<(IntPtr Object, List<RedactedChar> Expected)> built, out bool wrongText)
        {
            wrongText = false;
            var drifted = new HashSet<int>();
            if (built.Count == 0)
            {
                return drifted;
            }

            var index = PdfiumNative.FPDF_GetPageCount(_document.Handle);
            var scratch = PdfiumNative.FPDFPage_New(_document.Handle, index, ScratchSize, ScratchSize);
            if (scratch == IntPtr.Zero)
            {
                wrongText = true;
                return drifted;
            }

            try
            {
                foreach (var (item, _) in built.Where(entry => entry.Object != IntPtr.Zero))
                {
                    PdfiumNative.FPDFPage_InsertObject(scratch, item);
                }

                var actual = ReadTextObjects(scratch, Array.Empty<PdfRect>());
                for (var k = 0; k < built.Count; k++)
                {
                    var (item, expected) = built[k];
                    var got = actual.TryGetValue(item, out var list) ? list.Where(c => !char.IsWhiteSpace(c.Value)).ToList() : new List<RedactedChar>();
                    if (got.Count != expected.Count || got.Zip(expected).Any(pair => pair.First.Value != pair.Second.Value))
                    {
                        wrongText = true;
                    }
                    else if (got.Zip(expected).Any(pair => Distance(pair.First.Origin, pair.Second.Origin) > OriginTolerance))
                    {
                        drifted.Add(k);
                    }
                }
            }
            finally
            {
                // Take the objects back before the scratch page goes, so they survive it.
                foreach (var (item, _) in built.Where(entry => entry.Object != IntPtr.Zero))
                {
                    PdfiumNative.FPDFPage_RemoveObject(scratch, item);
                }

                PdfiumNative.FPDF_ClosePage(scratch);
                PdfiumNative.FPDFPage_Delete(_document.Handle, index);
            }

            return drifted;
        }

        /// <summary>
        /// A copy of an image's pixels with the parts under the marks painted black, or null for images that can't be
        /// changed without losing how they look (masks and transparency).
        /// </summary>
        private static IntPtr? BlackOut(IntPtr page, IntPtr image, IReadOnlyList<PdfRect> areas)
        {
            if (PdfiumNative.FPDFImageObj_GetImageMetadata(image, page, out var metadata) == 0 || metadata.BitsPerPixel <= 1
                || PdfiumNative.FPDFPageObj_HasTransparency(image) != 0 || PdfiumNative.FPDFPageObj_GetMatrix(image, out var m) == 0)
            {
                return null;
            }

            var determinant = ((double)m.A * m.D) - ((double)m.B * m.C);
            if (Math.Abs(determinant) < 1e-9)
            {
                return null;
            }

            var bitmap = PdfiumNative.FPDFImageObj_GetBitmap(image);
            if (bitmap == IntPtr.Zero)
            {
                return null;
            }

            var bytesPerPixel = PdfiumNative.FPDFBitmap_GetFormat(bitmap) switch
            {
                1 => 1,
                2 => 3,
                3 or 4 => 4,
                _ => 0,
            };
            if (bytesPerPixel == 0)
            {
                PdfiumNative.FPDFBitmap_Destroy(bitmap);
                return null;
            }

            var width = PdfiumNative.FPDFBitmap_GetWidth(bitmap);
            var height = PdfiumNative.FPDFBitmap_GetHeight(bitmap);
            var stride = PdfiumNative.FPDFBitmap_GetStride(bitmap);
            var buffer = PdfiumNative.FPDFBitmap_GetBuffer(bitmap);
            var row = new byte[stride];

            // The image fills the unit square: (u, v) = (0, 0) is its bottom-left, and pixel row 0 is its top.
            PdfPoint ToPage(double u, double v) => new((m.A * u) + (m.C * v) + m.E, (m.B * u) + (m.D * v) + m.F);
            (double U, double V) ToImage(double x, double y)
            {
                x -= m.E;
                y -= m.F;
                return (((m.D * x) - (m.C * y)) / determinant, ((m.A * y) - (m.B * x)) / determinant);
            }

            foreach (var area in areas)
            {
                var corners = new[] { ToImage(area.Left, area.Bottom), ToImage(area.Right, area.Bottom), ToImage(area.Left, area.Top), ToImage(area.Right, area.Top) };
                var x0 = Math.Max(0, (int)Math.Floor(corners.Min(c => c.U) * width));
                var x1 = Math.Min(width, (int)Math.Ceiling(corners.Max(c => c.U) * width));
                var y0 = Math.Max(0, (int)Math.Floor((1 - corners.Max(c => c.V)) * height));
                var y1 = Math.Min(height, (int)Math.Ceiling((1 - corners.Min(c => c.V)) * height));
                for (var y = y0; y < y1; y++)
                {
                    var rowAddress = buffer + (y * stride);
                    Marshal.Copy(rowAddress, row, 0, stride);
                    var changed = false;
                    for (var x = x0; x < x1; x++)
                    {
                        // Any pixel the mark touches goes, so nothing of the content survives at the mark's edge.
                        var inside = Enumerable.Range(0, 4).Any(corner =>
                            area.Contains(ToPage((x + (corner % 2)) / (double)width, 1 - ((y + (corner / 2)) / (double)height))))
                            || area.Contains(ToPage((x + 0.5) / width, 1 - ((y + 0.5) / height)));
                        if (!inside)
                        {
                            continue;
                        }

                        var at = x * bytesPerPixel;
                        Array.Clear(row, at, Math.Min(bytesPerPixel, 3));
                        if (bytesPerPixel == 4)
                        {
                            row[at + 3] = 255;
                        }

                        changed = true;
                    }

                    if (changed)
                    {
                        Marshal.Copy(row, 0, rowAddress, stride);
                    }
                }
            }

            return bitmap;
        }

        private static void Remove(IntPtr page, IntPtr item)
        {
            if (PdfiumNative.FPDFPage_RemoveObject(page, item) != 0)
            {
                PdfiumNative.FPDFPageObj_Destroy(item);
            }
        }

        private static PdfRect Bounds(IntPtr item) =>
            PdfiumNative.FPDFPageObj_GetBounds(item, out var left, out var bottom, out var right, out var top) != 0
                ? new PdfRect(left, bottom, right, top)
                : default;

        private static double Distance(PdfPoint a, PdfPoint b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));
    }
}
