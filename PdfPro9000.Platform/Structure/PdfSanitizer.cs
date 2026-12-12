using PdfPro9000.Domain.Models;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Advanced;

namespace PdfPro9000.Platform.Structure
{
    /// <summary>
    /// Removes information a reader doesn't see but a file still carries: properties and metadata, scripts and
    /// automatic actions, attachments, comments and other programs' private data. Works on complete file bytes; objects
    /// nothing refers to any more are left out when the file is saved.
    /// </summary>
    public static class PdfSanitizer
    {
        private static readonly string[] KeptAnnotations = { "/Widget", "/Link" };

        /// <summary>Returns the cleaned file and a short description of each kind of thing that was removed.</summary>
        public static Task<(byte[] Bytes, IReadOnlyList<string> Removed)> SanitizeAsync(byte[] bytes, string? password, SanitizeOptions options) => Task.Run(() =>
        {
            ArgumentNullException.ThrowIfNull(options);
            using var document = PdfSharpFiles.Open(bytes, password);
            var removed = new SortedSet<string>(StringComparer.Ordinal);
            var catalog = document.Internals.Catalog;
            var names = Deref(catalog.Elements["/Names"]) as PdfDictionary;

            if (options.Metadata)
            {
                var info = document.Info;
                if (info.Elements.Count > 0)
                {
                    info.Elements.Clear();
                    removed.Add("document properties");
                }

                if (RemoveFromAll(document, "/Metadata"))
                {
                    removed.Add("XMP metadata");
                }
            }

            if (options.Scripts)
            {
                var scripts = Remove(names, "/JavaScript") | RemoveFromAll(document, "/AA");
                if (Deref(catalog.Elements["/OpenAction"]) is PdfDictionary { } open && IsScript(open))
                {
                    catalog.Elements.Remove("/OpenAction");
                    scripts = true;
                }

                foreach (var action in AllDictionaries(document).Where(d => d.Elements.ContainsKey("/A") && Deref(d.Elements["/A"]) is PdfDictionary a && IsScript(a)).ToList())
                {
                    action.Elements.Remove("/A");
                    scripts = true;
                }

                if (scripts)
                {
                    removed.Add("scripts");
                }
            }

            if (options.Attachments)
            {
                var attachments = Remove(names, "/EmbeddedFiles") | Remove(catalog, "/AF");
                attachments |= RemoveAnnotations(document, subtype => subtype == "/FileAttachment");
                if (attachments)
                {
                    removed.Add("attached files");
                }
            }

            if (options.Comments && RemoveAnnotations(document, subtype => !KeptAnnotations.Contains(subtype)))
            {
                removed.Add("comments");
            }

            if (options.PrivateData && RemoveFromAll(document, "/PieceInfo"))
            {
                removed.Add("private application data");
            }

            return removed.Count == 0
                ? (bytes, (IReadOnlyList<string>)Array.Empty<string>())
                : (PdfSharpFiles.Save(document), removed.ToList());
        });

        /// <summary>True for JavaScript actions, including any reached through /Next.</summary>
        private static bool IsScript(PdfDictionary action)
        {
            for (var depth = 0; depth < 16 && action is not null; depth++)
            {
                if (action.Elements.GetName("/S") is "/JavaScript" or "/Launch")
                {
                    return true;
                }

                action = (Deref(action.Elements["/Next"]) as PdfDictionary)!;
            }

            return false;
        }

        private static bool RemoveAnnotations(PdfDocument document, Func<string, bool> remove)
        {
            var any = false;
            foreach (var page in document.Pages)
            {
                if (Deref(page.Elements["/Annots"]) is not PdfArray annotations)
                {
                    continue;
                }

                for (var i = annotations.Elements.Count - 1; i >= 0; i--)
                {
                    if (Deref(annotations.Elements[i]) is PdfDictionary annotation && remove(annotation.Elements.GetName("/Subtype")))
                    {
                        annotations.Elements.RemoveAt(i);
                        any = true;
                    }
                }
            }

            return any;
        }

        private static bool RemoveFromAll(PdfDocument document, string key)
        {
            var any = false;
            foreach (var dictionary in AllDictionaries(document))
            {
                any |= Remove(dictionary, key);
            }

            return any;
        }

        private static IEnumerable<PdfDictionary> AllDictionaries(PdfDocument document) =>
            document.Internals.GetAllObjects().OfType<PdfDictionary>()
                .Concat(document.Pages.Cast<PdfDictionary>())
                .Append(document.Internals.Catalog)
                .Distinct();

        private static bool Remove(PdfDictionary? dictionary, string key)
        {
            if (dictionary is null || !dictionary.Elements.ContainsKey(key))
            {
                return false;
            }

            dictionary.Elements.Remove(key);
            return true;
        }

        private static PdfItem? Deref(PdfItem? item) => item is PdfReference reference ? reference.Value : item;
    }
}
