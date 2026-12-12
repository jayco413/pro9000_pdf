using PdfSharp.Pdf;
using PdfSharp.Pdf.Advanced;

namespace PdfPro9000.Platform.Structure
{
    /// <summary>
    /// Removes form fields that no longer have a widget on any page, after redaction took their widgets away. Their
    /// values would otherwise stay in the file, listed in the form; once unlisted, PDFsharp leaves them out on saving.
    /// </summary>
    internal static class PdfFormPruner
    {
        /// <summary>The document with every widget-less field removed from the form.</summary>
        public static byte[] DropFieldsWithoutWidgets(byte[] bytes, string? password)
        {
            var document = PdfSharpFiles.Open(bytes, password);
            var form = document.Internals.Catalog.Elements.GetDictionary("/AcroForm");
            if (form?.Elements.GetArray("/Fields") is not { } fields)
            {
                return bytes;
            }

            var onPages = new HashSet<PdfObjectID>();
            foreach (var page in document.Pages)
            {
                if (page.Elements.GetArray("/Annots") is { } annotations)
                {
                    foreach (var item in annotations.Elements.OfType<PdfReference>())
                    {
                        onPages.Add(item.ObjectID);
                    }
                }
            }

            Prune(fields, onPages);
            return PdfSharpFiles.Save(document);
        }

        /// <summary>Drops the entries with no widget left beneath them; says whether any entry is left.</summary>
        private static bool Prune(PdfArray entries, HashSet<PdfObjectID> onPages)
        {
            for (var i = entries.Elements.Count - 1; i >= 0; i--)
            {
                if (entries.Elements[i] is not PdfReference reference || reference.Value is not PdfDictionary field)
                {
                    continue;
                }

                var keep = onPages.Contains(reference.ObjectID);
                if (field.Elements.GetArray("/Kids") is { } kids)
                {
                    keep |= Prune(kids, onPages);
                }

                if (!keep)
                {
                    entries.Elements.RemoveAt(i);
                }
            }

            return entries.Elements.Count > 0;
        }
    }
}
