using System.Collections.Concurrent;
using SkiaSharp;

namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>
    /// Fonts for text added to pages. Latin text uses the built-in Helvetica, which is not embedded. Other text embeds
    /// the first installed Unicode font that has every letter: Arial on Windows; on Linux, where Arial is rarely
    /// installed, Liberation Sans, DejaVu Sans, Noto Sans or FreeSans.
    /// </summary>
    internal static class PdfFontLoader
    {
        private static readonly string[] UnicodeFamilies = ["Arial", "Liberation Sans", "DejaVu Sans", "Noto Sans", "FreeSans"];

        private static readonly ConcurrentDictionary<string, InstalledFont?> Installed = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Loads a font suitable for <paramref name="text"/> into the document. The caller passes it to
        /// <see cref="PdfiumDocument.ReleaseFont"/> once the text objects are created. Must be called on the PDFium
        /// thread.
        /// </summary>
        public static IntPtr Load(PdfiumDocument document, string text) => Load(document, text, "Helvetica");

        /// <summary>The named standard font when it can show the text, otherwise an embedded Unicode font.</summary>
        public static IntPtr Load(PdfiumDocument document, string text, string standardFont)
        {
            ArgumentNullException.ThrowIfNull(document);
            if (Domain.Services.WinAnsiText.CanEncode(text) || UnicodeFont(text) is not { } data)
            {
                return PdfiumNative.FPDFText_LoadStandardFont(document.Handle, standardFont);
            }

            var font = document.EmbeddedFont(data);
            return font != IntPtr.Zero ? font : PdfiumNative.FPDFText_LoadStandardFont(document.Handle, standardFont);
        }

        /// <summary>The first installed Unicode font with every letter of the text, else the first one installed.</summary>
        internal static byte[]? UnicodeFont(string text)
        {
            var letters = string.Concat(text.Where(c => !char.IsWhiteSpace(c) && !char.IsControl(c)));
            InstalledFont? first = null;
            foreach (var family in UnicodeFamilies)
            {
                if (Installed.GetOrAdd(family, Find) is not { } font)
                {
                    continue;
                }

                first ??= font;
                if (font.Typeface.ContainsGlyphs(letters))
                {
                    return font.Data;
                }
            }

            return first?.Data;
        }

        private static InstalledFont? Find(string family)
        {
            if (family == "Arial" && OperatingSystem.IsWindows())
            {
                // Read from the file, as before, so Windows embeds exactly the font it always has.
                var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "arial.ttf");
                if (File.Exists(path))
                {
                    var data = File.ReadAllBytes(path);
                    var fromFile = SKTypeface.FromData(SKData.CreateCopy(data));
                    return fromFile is null ? null : new InstalledFont(fromFile, data);
                }
            }

            // Font managers substitute a similar font for a missing family; only the family asked for will do.
            var typeface = SKFontManager.Default.MatchFamily(family);
            if (typeface is null || !string.Equals(typeface.FamilyName, family, StringComparison.OrdinalIgnoreCase))
            {
                typeface?.Dispose();
                return null;
            }

            using var stream = typeface.OpenStream(out var collectionIndex);
            if (stream is null || collectionIndex != 0 || !stream.HasLength)
            {
                // PDFium loads a single font, not one from inside a font collection.
                typeface.Dispose();
                return null;
            }

            var bytes = new byte[stream.Length];
            if (stream.Read(bytes, bytes.Length) != bytes.Length)
            {
                typeface.Dispose();
                return null;
            }

            return new InstalledFont(typeface, bytes);
        }
    }
}
