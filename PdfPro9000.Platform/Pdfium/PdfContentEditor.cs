using System.Runtime.InteropServices;
using System.Text;
using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>
    /// Edits what is drawn on a page: lines of text and images. Changes go into the page's own content (not
    /// annotations), the way a PDF editor works. Only objects directly on the page are offered; content inside form
    /// XObjects (reused drawings) is left alone.
    /// </summary>
    public sealed class PdfContentEditor
    {
        private const float GlyphTestSize = 12;
        private const double SameBounds = 1.0;
        private const int FixedPitchFlag = 1 << 0;
        private const int SerifFlag = 1 << 1;
        private const int ItalicFlag = 1 << 6;
        private const int BoldWeight = 600;
        private readonly PdfiumDocument _document;

        /// <summary>Edits the text and images of <paramref name="document"/>'s pages, on its PDFium thread.</summary>
        public PdfContentEditor(PdfiumDocument document)
        {
            _document = document ?? throw new ArgumentNullException(nameof(document));
        }

        /// <summary>The page's editable lines of text and images.</summary>
        public Task<IReadOnlyList<ContentItem>> GetItemsAsync(int pageIndex) => _document.Thread.InvokeAsync<IReadOnlyList<ContentItem>>(() =>
        {
            var page = _document.GetPage(pageIndex);
            var textPage = PdfiumNative.FPDFText_LoadPage(page);
            try
            {
                var texts = new List<PageTextObject>();
                var images = new List<ContentItem>();
                var count = PdfiumNative.FPDFPage_CountObjects(page);
                for (var i = 0; i < count; i++)
                {
                    var obj = PdfiumNative.FPDFPage_GetObject(page, i);
                    var type = PdfiumNative.FPDFPageObj_GetType(obj);
                    if (Bounds(obj) is not { } bounds)
                    {
                        continue;
                    }

                    if (type == PdfiumNative.PageObjImage)
                    {
                        images.Add(new ContentItem(pageIndex, ContentItemKind.Image, new[] { i }, bounds, string.Empty));
                    }
                    else if (type == PdfiumNative.PageObjText && textPage != IntPtr.Zero && PdfiumNative.FPDFTextObj_GetTextRenderMode(obj) != PdfiumNative.TextRenderInvisible)
                    {
                        // Invisible text (a scan's recognized text) isn't offered: there is nothing to see to edit.
                        PdfiumNative.FPDFPageObj_GetMatrix(obj, out var m);
                        PdfiumNative.FPDFTextObj_GetFontSize(obj, out var size);
                        var scale = Math.Sqrt(Math.Abs((m.A * m.D) - (m.B * m.C)));
                        var upright = Math.Abs(m.B) < 1e-3 && Math.Abs(m.C) < 1e-3 && m.A > 0 && m.D > 0;
                        texts.Add(new PageTextObject(i, bounds, ReadText(obj, textPage), size * (scale > 0 ? scale : 1), new PdfPoint(m.E, m.F), upright));
                    }
                }

                return TextLineGrouper.Group(pageIndex, texts).Concat(images).ToList();
            }
            finally
            {
                if (textPage != IntPtr.Zero)
                {
                    PdfiumNative.FPDFText_ClosePage(textPage);
                }
            }
        });

        /// <summary>
        /// Replaces a line of text. The line keeps its font when that font can show every new letter; otherwise the
        /// closest standard font (or Arial, for other scripts) is used. Returns true when the original font was kept.
        /// Empty text removes the line.
        /// </summary>
        public Task<bool> ReplaceTextAsync(ContentItem item, string text) => _document.Thread.InvokeAsync(() =>
        {
            ArgumentNullException.ThrowIfNull(item);
            ArgumentNullException.ThrowIfNull(text);
            var page = _document.GetPage(item.PageIndex);
            var objects = Resolve(page, item, ContentItemKind.Text);
            var first = objects[0];
            var index = item.ObjectIndices[0];
            PdfiumNative.FPDFTextObj_GetFontSize(first, out var size);
            var font = PdfiumNative.FPDFTextObj_GetFont(first);

            // The old line comes off the page but stays alive: it is the model for the new line's look, and it goes
            // back if the new text can't be shown.
            foreach (var obj in objects)
            {
                PdfiumNative.FPDFPage_RemoveObject(page, obj);
            }

            var done = false;
            try
            {
                if (text.Trim().Length == 0)
                {
                    Commit(page);
                    done = true;
                    return true;
                }

                if (font != IntPtr.Zero && CanDraw(font, text) && TryPlace(page, item.PageIndex, index, first, font, size, text))
                {
                    done = true;
                    return true;
                }

                var standard = PdfFontLoader.Load(_document, text, Closest(font));
                try
                {
                    if (!TryPlace(page, item.PageIndex, index, first, standard, size, text))
                    {
                        throw new PdfOperationException("Some of these letters or symbols can't be shown with the fonts available. Try other characters.");
                    }
                }
                finally
                {
                    _document.ReleaseFont(standard);
                }

                done = true;
                return false;
            }
            finally
            {
                if (done)
                {
                    foreach (var obj in objects)
                    {
                        PdfiumNative.FPDFPageObj_Destroy(obj);
                    }
                }
                else
                {
                    for (var i = 0; i < objects.Count; i++)
                    {
                        PdfiumNative.FPDFPage_InsertObjectAtIndex(page, objects[i], (nuint)item.ObjectIndices[i]);
                    }

                    PdfiumNative.FPDFPage_GenerateContent(page);
                }
            }
        });

        /// <summary>
        /// Puts the new line on the page in the font given and keeps it only if the page, read afresh from its
        /// rewritten content, says the new text: what is shown must also be what is copied and searched.
        /// </summary>
        private bool TryPlace(IntPtr page, int pageIndex, int index, IntPtr model, IntPtr font, float size, string text)
        {
            var obj = Insert(page, index, model, font, size, text);
            if (obj == IntPtr.Zero)
            {
                return false;
            }

            if (ReadsBack(page, obj, text) && PdfiumNative.FPDFPageObj_GetBounds(obj, out var left, out var bottom, out var right, out var top) != 0)
            {
                Commit(page);
                if (SavedPageSays(pageIndex, new PdfRect(left, bottom, right, top), text))
                {
                    return true;
                }
            }

            PdfiumNative.FPDFPage_RemoveObject(page, obj);
            PdfiumNative.FPDFPageObj_Destroy(obj);
            Commit(page);
            return false;
        }

        /// <summary>
        /// Whether a fresh copy of the page, parsed from its content as it would be saved, reads the text where the new
        /// line is. Only letters inside <paramref name="where"/> count, so the same words elsewhere on the page don't.
        /// </summary>
        private bool SavedPageSays(int pageIndex, PdfRect where, string text)
        {
            var fresh = PdfiumNative.FPDF_LoadPage(_document.Handle, pageIndex);
            if (fresh == IntPtr.Zero)
            {
                return false;
            }

            var textPage = PdfiumNative.FPDFText_LoadPage(fresh);
            try
            {
                if (textPage == IntPtr.Zero)
                {
                    return false;
                }

                var read = new StringBuilder();
                var count = PdfiumNative.FPDFText_CountChars(textPage);
                for (var i = 0; i < count; i++)
                {
                    var c = (char)PdfiumNative.FPDFText_GetUnicode(textPage, i);
                    if (!char.IsWhiteSpace(c)
                        && PdfiumNative.FPDFText_GetLooseCharBox(textPage, i, out var box) != 0
                        && where.Contains(new PdfPoint((box.Left + box.Right) / 2, (box.Top + box.Bottom) / 2)))
                    {
                        read.Append(c);
                    }
                }

                return read.ToString().Contains(string.Concat(text.Where(c => !char.IsWhiteSpace(c))), StringComparison.Ordinal);
            }
            finally
            {
                if (textPage != IntPtr.Zero)
                {
                    PdfiumNative.FPDFText_ClosePage(textPage);
                }

                PdfiumNative.FPDF_ClosePage(fresh);
            }
        }

        /// <summary>Removes a line of text or an image from the page.</summary>
        public Task DeleteAsync(ContentItem item) => _document.Thread.InvokeAsync(() =>
        {
            ArgumentNullException.ThrowIfNull(item);
            var page = _document.GetPage(item.PageIndex);
            Remove(page, Resolve(page, item, item.Kind));
            Commit(page);
        });

        /// <summary>Moves (and resizes) a line of text or an image so it fills <paramref name="target"/>.</summary>
        public Task MoveAsync(ContentItem item, PdfRect target) => _document.Thread.InvokeAsync(() =>
        {
            ArgumentNullException.ThrowIfNull(item);
            var page = _document.GetPage(item.PageIndex);
            var m = ContentPlacement.Map(item.Bounds, target);
            foreach (var obj in Resolve(page, item, item.Kind))
            {
                // The clip (a cropped image's crop) moves with the object; left behind, it would cut the object off.
                PdfiumNative.FPDFPageObj_Transform(obj, m.A, m.B, m.C, m.D, m.E, m.F);
                if (PdfiumNative.FPDFPageObj_GetClipPath(obj) != IntPtr.Zero)
                {
                    PdfiumNative.FPDFPageObj_TransformClipPath(obj, m.A, m.B, m.C, m.D, m.E, m.F);
                }
            }

            Commit(page);
        });

        /// <summary>Puts a new picture in an image's place, as large as fits in its box without stretching.</summary>
        public Task ReplaceImageAsync(ContentItem item, PageImage image) => _document.Thread.InvokeAsync(() =>
        {
            ArgumentNullException.ThrowIfNull(item);
            ArgumentNullException.ThrowIfNull(image);
            var page = _document.GetPage(item.PageIndex);
            var old = Resolve(page, item, ContentItemKind.Image);
            var box = ContentPlacement.FitInside(item.Bounds, image.Image.Width / Math.Max(1, image.DpiX), image.Image.Height / Math.Max(1, image.DpiY));
            var matrix = new FsMatrix { A = (float)box.Width, D = (float)box.Height, E = (float)box.Left, F = (float)box.Bottom };
            PdfContentWriter.WithImageObject(_document.Handle, image.Image, matrix, obj =>
            {
                if (PdfiumNative.FPDFPage_InsertObjectAtIndex(page, obj, (nuint)item.ObjectIndices[0]) == 0)
                {
                    throw new PdfOperationException("The image couldn't be replaced.");
                }
            });
            Remove(page, old);
            Commit(page);
        });

        /// <summary>
        /// The item's page objects, checked against what was read: if the page changed since, editing the wrong
        /// object must not happen.
        /// </summary>
        private static List<IntPtr> Resolve(IntPtr page, ContentItem item, ContentItemKind kind)
        {
            var count = PdfiumNative.FPDFPage_CountObjects(page);
            var objects = new List<IntPtr>();
            PdfRect? union = null;
            var wanted = kind == ContentItemKind.Image ? PdfiumNative.PageObjImage : PdfiumNative.PageObjText;
            foreach (var index in item.ObjectIndices)
            {
                var obj = index < count ? PdfiumNative.FPDFPage_GetObject(page, index) : IntPtr.Zero;
                if (obj == IntPtr.Zero || PdfiumNative.FPDFPageObj_GetType(obj) != wanted || Bounds(obj) is not { } bounds)
                {
                    throw new PdfOperationException("The page has changed. Choose the text or image again.");
                }

                union = union is { } u ? PageWords.Union(u, bounds) : bounds;
                objects.Add(obj);
            }

            if (union is not { } all || Math.Abs(all.Left - item.Bounds.Left) > SameBounds || Math.Abs(all.Bottom - item.Bounds.Bottom) > SameBounds
                || Math.Abs(all.Right - item.Bounds.Right) > SameBounds || Math.Abs(all.Top - item.Bounds.Top) > SameBounds)
            {
                throw new PdfOperationException("The page has changed. Choose the text or image again.");
            }

            return objects;
        }

        /// <summary>A new text object styled like <paramref name="model"/>, put in front of the original at its place in the content.</summary>
        private IntPtr Insert(IntPtr page, int index, IntPtr model, IntPtr font, float size, string text)
        {
            var obj = PdfiumNative.FPDFPageObj_CreateTextObj(_document.Handle, font, size);
            if (obj == IntPtr.Zero)
            {
                return IntPtr.Zero;
            }

            if (PdfiumNative.FPDFText_SetText(obj, text) == 0)
            {
                PdfiumNative.FPDFPageObj_Destroy(obj);
                return IntPtr.Zero;
            }

            PdfiumNative.FPDFPageObj_GetMatrix(model, out var matrix);
            PdfiumNative.FPDFPageObj_SetMatrix(obj, matrix);
            if (PdfiumNative.FPDFPageObj_GetFillColor(model, out var r, out var g, out var b, out var a) != 0)
            {
                PdfiumNative.FPDFPageObj_SetFillColor(obj, r, g, b, a);
            }

            if (PdfiumNative.FPDFPageObj_GetStrokeColor(model, out r, out g, out b, out a) != 0)
            {
                PdfiumNative.FPDFPageObj_SetStrokeColor(obj, r, g, b, a);
            }

            PdfiumNative.FPDFTextObj_SetTextRenderMode(obj, PdfiumNative.FPDFTextObj_GetTextRenderMode(model));
            if (PdfiumNative.FPDFPage_InsertObjectAtIndex(page, obj, (nuint)index) == 0)
            {
                PdfiumNative.FPDFPageObj_Destroy(obj);
                return IntPtr.Zero;
            }

            return obj;
        }

        /// <summary>
        /// Whether the font has a drawing for every letter. Embedded fonts often hold only the letters the document
        /// used, so a new letter would print as nothing, or as the font's .notdef box: a letter drawn exactly like
        /// that box counts as missing.
        /// </summary>
        internal static bool CanDraw(IntPtr font, string text)
        {
            // U+0378 is unassigned in Unicode, so no font has it and its outline is the .notdef glyph's. (U+FFFF
            // would seem the obvious choice, but PDFium maps it to a real glyph.)
            var notDef = Outline(font, '\u0378');
            foreach (var c in text)
            {
                if (char.IsWhiteSpace(c))
                {
                    continue;
                }

                if (char.IsSurrogate(c))
                {
                    return false;
                }

                var outline = Outline(font, c);
                if (outline is null || (notDef is not null && outline.SequenceEqual(notDef)))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>The points of a letter's outline, or null when the font draws nothing for it.</summary>
        private static List<(float X, float Y)>? Outline(IntPtr font, char c)
        {
            var path = PdfiumNative.FPDFFont_GetGlyphPath(font, c, GlyphTestSize);
            var count = path == IntPtr.Zero ? 0 : PdfiumNative.FPDFGlyphPath_CountGlyphSegments(path);
            if (count <= 0)
            {
                return null;
            }

            var points = new List<(float X, float Y)>(count);
            for (var i = 0; i < count; i++)
            {
                var segment = PdfiumNative.FPDFGlyphPath_GetGlyphPathSegment(path, i);
                if (segment != IntPtr.Zero && PdfiumNative.FPDFPathSegment_GetPoint(segment, out var x, out var y) != 0)
                {
                    points.Add((x, y));
                }
            }

            return points;
        }

        /// <summary>
        /// Whether the page now reads the new text from the object: the font's letter codes map back to the same
        /// letters, so copying and searching still work.
        /// </summary>
        private static bool ReadsBack(IntPtr page, IntPtr obj, string text)
        {
            var textPage = PdfiumNative.FPDFText_LoadPage(page);
            if (textPage == IntPtr.Zero)
            {
                return false;
            }

            try
            {
                var read = new StringBuilder();
                var count = PdfiumNative.FPDFText_CountChars(textPage);
                for (var i = 0; i < count; i++)
                {
                    if (PdfiumNative.FPDFText_GetTextObject(textPage, i) == obj && PdfiumNative.FPDFText_IsGenerated(textPage, i) == 0)
                    {
                        read.Append((char)PdfiumNative.FPDFText_GetUnicode(textPage, i));
                    }
                }

                return string.Concat(read.ToString().Where(c => !char.IsWhiteSpace(c))) == string.Concat(text.Where(c => !char.IsWhiteSpace(c)));
            }
            finally
            {
                PdfiumNative.FPDFText_ClosePage(textPage);
            }
        }

        private static string Closest(IntPtr font)
        {
            if (font == IntPtr.Zero)
            {
                return "Helvetica";
            }

            var flags = PdfiumNative.FPDFFont_GetFlags(font);
            var weight = PdfiumNative.FPDFFont_GetWeight(font);
            var named = StandardFonts.FromName(BaseFontName(font));
            return StandardFonts.Closest(
                named.Serif || (flags > 0 && (flags & SerifFlag) != 0),
                named.FixedPitch || (flags > 0 && (flags & FixedPitchFlag) != 0),
                named.Bold || weight >= BoldWeight,
                named.Italic || (flags > 0 && (flags & ItalicFlag) != 0));
        }

        private static string BaseFontName(IntPtr font)
        {
            var length = PdfiumNative.FPDFFont_GetBaseFontName(font, null, 0);
            if (length <= 1)
            {
                return string.Empty;
            }

            var buffer = new byte[(int)length];
            PdfiumNative.FPDFFont_GetBaseFontName(font, buffer, length);
            return Encoding.UTF8.GetString(buffer).TrimEnd('\0');
        }

        private static string ReadText(IntPtr obj, IntPtr textPage)
        {
            var bytes = (int)PdfiumNative.FPDFTextObj_GetText(obj, textPage, null, new CULong(0)).Value;
            if (bytes <= 2)
            {
                return string.Empty;
            }

            var buffer = new byte[bytes];
            PdfiumNative.FPDFTextObj_GetText(obj, textPage, buffer, new CULong((nuint)bytes));
            return Encoding.Unicode.GetString(buffer).TrimEnd('\0');
        }

        /// <summary>
        /// The part of the object that shows: its bounds cut to its clip path, so a cropped image is outlined (and
        /// replaced) where it is visible, not where its uncropped picture would be.
        /// </summary>
        private static PdfRect? Bounds(IntPtr obj)
        {
            if (PdfiumNative.FPDFPageObj_GetBounds(obj, out var left, out var bottom, out var right, out var top) == 0)
            {
                return null;
            }

            var rect = new PdfRect(left, bottom, right, top);
            if (ClipBounds(obj) is { } clip)
            {
                // Entirely clipped away: nothing shows, so there is nothing to edit. (PdfRect would turn a negative
                // overlap into the gap between the two boxes.)
                if (clip.Left >= rect.Right || clip.Right <= rect.Left || clip.Bottom >= rect.Top || clip.Top <= rect.Bottom)
                {
                    return null;
                }

                rect = new PdfRect(Math.Max(rect.Left, clip.Left), Math.Max(rect.Bottom, clip.Bottom), Math.Min(rect.Right, clip.Right), Math.Min(rect.Top, clip.Top));
            }

            return rect.IsEmpty || rect.Width <= 0 || rect.Height <= 0 ? null : rect;
        }

        /// <summary>
        /// The box the object's clip limits it to: the overlap of each clip path's box (the paths intersect). Null
        /// when there is no clip or it can't be measured, such as a clip made from text.
        /// </summary>
        private static PdfRect? ClipBounds(IntPtr obj)
        {
            var clip = PdfiumNative.FPDFPageObj_GetClipPath(obj);
            var paths = clip == IntPtr.Zero ? 0 : PdfiumNative.FPDFClipPath_CountPaths(clip);
            PdfRect? result = null;
            for (var p = 0; p < paths; p++)
            {
                var segments = PdfiumNative.FPDFClipPath_CountPathSegments(clip, p);
                if (segments <= 0)
                {
                    return null;
                }

                double left = double.MaxValue, bottom = double.MaxValue, right = double.MinValue, top = double.MinValue;
                for (var s = 0; s < segments; s++)
                {
                    var segment = PdfiumNative.FPDFClipPath_GetPathSegment(clip, p, s);
                    if (segment == IntPtr.Zero || PdfiumNative.FPDFPathSegment_GetPoint(segment, out var x, out var y) == 0)
                    {
                        return null;
                    }

                    left = Math.Min(left, x);
                    bottom = Math.Min(bottom, y);
                    right = Math.Max(right, x);
                    top = Math.Max(top, y);
                }

                result = result is { } r
                    ? new PdfRect(Math.Max(r.Left, left), Math.Max(r.Bottom, bottom), Math.Min(r.Right, right), Math.Min(r.Top, top))
                    : new PdfRect(left, bottom, right, top);
            }

            return result;
        }

        private static void Remove(IntPtr page, List<IntPtr> objects)
        {
            foreach (var obj in objects)
            {
                if (PdfiumNative.FPDFPage_RemoveObject(page, obj) != 0)
                {
                    PdfiumNative.FPDFPageObj_Destroy(obj);
                }
            }
        }

        private static void Commit(IntPtr page)
        {
            if (PdfiumNative.FPDFPage_GenerateContent(page) == 0)
            {
                throw new PdfOperationException("The page couldn't be updated.");
            }
        }
    }
}
