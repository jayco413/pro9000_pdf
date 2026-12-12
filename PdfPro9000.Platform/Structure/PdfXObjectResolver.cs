using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Advanced;
using PdfSharp.Pdf.Content;
using PdfSharp.Pdf.Content.Objects;

namespace PdfPro9000.Platform.Structure
{
    /// <summary>
    /// Resolves the XObject names of one resource dictionary for <see cref="ImageUsageScanner"/>, reading form content
    /// once per document, and remembers every image it hands out.
    /// </summary>
    internal sealed class PdfXObjectResolver : IXObjectResolver
    {
        private readonly PdfDictionary? _xObjects;
        private readonly IXObjectResolver? _inherited;
        private readonly ImageCatalog _catalog;

        public PdfXObjectResolver(PdfDictionary? resources, IXObjectResolver? inherited, ImageCatalog catalog)
        {
            _xObjects = Deref(resources?.Elements["/XObject"]) as PdfDictionary;
            _inherited = inherited;
            _catalog = catalog;
            if (_xObjects is not null)
            {
                catalog.XObjectDictionaries.Add(_xObjects);
            }
        }

        public XObjectInfo? Resolve(string name)
        {
            var key = name.StartsWith('/') ? name : "/" + name;
            if (_xObjects?.Elements[key] is not PdfReference { Value: PdfDictionary target } reference)
            {
                return _inherited?.Resolve(name);
            }

            var id = reference.ObjectNumber;
            if (_catalog.Known.TryGetValue(id, out var known))
            {
                return known;
            }

            XObjectInfo info;
            if (target.Elements.GetName("/Subtype") == "/Form")
            {
                // Record the form before reading it, so a form that draws itself stops instead of recursing.
                _catalog.Known[id] = new XObjectInfo(id, true, Array.Empty<ContentOperator>(), AffineMatrix.Identity, null);
                var resources = Deref(target.Elements["/Resources"]) as PdfDictionary;

                // Old files may leave a form's /Resources out and rely on the page's.
                IXObjectResolver inner = resources is null ? this : new PdfXObjectResolver(resources, null, _catalog);
                info = new XObjectInfo(id, true, ReadContent(target.Stream?.UnfilteredValue, _catalog), ReadMatrix(target), inner);
            }
            else
            {
                _catalog.Images[id] = target;
                info = new XObjectInfo(id, false, Array.Empty<ContentOperator>(), AffineMatrix.Identity, null);
            }

            _catalog.Known[id] = info;
            return info;
        }

        /// <summary>
        /// The operators of a content stream. Content PDFsharp can't parse makes the scan unsafe, because images could
        /// be drawn larger than it knows, so the catalog is told to change nothing.
        /// </summary>
        internal static IReadOnlyList<ContentOperator> ReadContent(byte[]? bytes, ImageCatalog catalog)
        {
            if (bytes is null || bytes.Length == 0)
            {
                return Array.Empty<ContentOperator>();
            }

            try
            {
                return Convert(ContentReader.ReadContent(bytes));
            }
            catch (Exception ex) when (ex is ContentReaderException or InvalidOperationException or ArgumentException or IndexOutOfRangeException or FormatException)
            {
                catalog.ScanIncomplete = true;
                return Array.Empty<ContentOperator>();
            }
        }

        internal static IReadOnlyList<ContentOperator> Convert(CSequence sequence)
        {
            var result = new List<ContentOperator>();
            foreach (var item in sequence)
            {
                if (item is not COperator op || op.Name is not ("q" or "Q" or "cm" or "Do"))
                {
                    continue;
                }

                var numbers = new List<double>();
                string? operand = null;
                foreach (var value in op.Operands)
                {
                    switch (value)
                    {
                        case CInteger integer:
                            numbers.Add(integer.Value);
                            break;
                        case CReal real:
                            numbers.Add(real.Value);
                            break;
                        case CName cName:
                            operand = cName.Name;
                            break;
                    }
                }

                result.Add(new ContentOperator(op.Name, numbers, operand));
            }

            return result;
        }

        private static AffineMatrix ReadMatrix(PdfDictionary form)
        {
            if (Deref(form.Elements["/Matrix"]) is not PdfArray { Elements.Count: 6 } m)
            {
                return AffineMatrix.Identity;
            }

            return new AffineMatrix(m.Elements.GetReal(0), m.Elements.GetReal(1), m.Elements.GetReal(2), m.Elements.GetReal(3), m.Elements.GetReal(4), m.Elements.GetReal(5));
        }

        private static PdfItem? Deref(PdfItem? item) => item is PdfReference reference ? reference.Value : item;
    }
}
