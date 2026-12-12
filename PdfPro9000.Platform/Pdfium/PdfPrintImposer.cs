using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>
    /// Builds the PDF a printer receives for a laid-out print job: one page per printed side, with the document's
    /// pages drawn where the plan puts them. Used where the print system takes PDF files (CUPS).
    /// </summary>
    public static class PdfPrintImposer
    {
        /// <summary>
        /// Lays <paramref name="source"/>'s pages out on new pages as <paramref name="plan"/> says. Form fields and
        /// comments are flattened first, so their print appearances come along with the page content.
        /// </summary>
        /// <param name="source">The document, saved with its current form values and without a password.</param>
        /// <param name="plan">The sides to print.</param>
        /// <param name="thread">The PDFium thread; the shared one when null.</param>
        public static Task<byte[]> ImposeAsync(byte[] source, PrintPlan plan, PdfiumThread? thread = null) =>
            (thread ?? PdfiumThread.Shared).InvokeAsync(() =>
            {
                ArgumentNullException.ThrowIfNull(source);
                ArgumentNullException.ThrowIfNull(plan);
                if (plan.Sides.Count == 0)
                {
                    throw new PdfOperationException("There are no pages to print.");
                }

                using var input = NativeDocument.Load(source, null);
                var used = plan.Sides.SelectMany(side => side.Placements).Select(placement => placement.PageIndex).Distinct().ToArray();
                var pages = new Dictionary<int, PageInfo>(used.Length);
                foreach (var index in used)
                {
                    pages[index] = FlattenAndMeasure(input, index);
                }

                using var output = NativeDocument.CreateEmpty();
                var xobjects = new Dictionary<int, IntPtr>(used.Length);
                try
                {
                    for (var i = 0; i < plan.Sides.Count; i++)
                    {
                        AddSide(output, input, plan.Sides[i], i, pages, xobjects);
                    }

                    return PdfFileWriter.Save(output.Handle, PdfiumNative.SaveNoIncremental);
                }
                finally
                {
                    foreach (var xobject in xobjects.Values)
                    {
                        PdfiumNative.FPDF_CloseXObject(xobject);
                    }
                }
            });

        private static PageInfo FlattenAndMeasure(NativeDocument document, int index)
        {
            if (index < 0 || index >= document.PageCount)
            {
                throw new PdfOperationException($"Page {index + 1} isn't in the document.");
            }

            var page = PdfiumNative.FPDF_LoadPage(document.Handle, index);
            if (page == IntPtr.Zero)
            {
                throw new PdfOperationException($"Page {index + 1} couldn't be read.");
            }

            try
            {
                PdfiumNative.FPDFPage_Flatten(page, PdfiumNative.FlattenForPrint);
                PdfiumNative.FPDF_GetPageBoundingBox(page, out var box);
                var rotation = PdfiumNative.FPDFPage_GetRotation(page);
                return new PageInfo(index, box.Left, box.Bottom, box.Right - box.Left, box.Top - box.Bottom, rotation);
            }
            finally
            {
                PdfiumNative.FPDF_ClosePage(page);
            }
        }

        private static void AddSide(NativeDocument output, NativeDocument input, PrintSheetSide side, int sideIndex, Dictionary<int, PageInfo> pages, Dictionary<int, IntPtr> xobjects)
        {
            var sheet = PdfiumNative.FPDFPage_New(output.Handle, sideIndex, side.Width, side.Height);
            if (sheet == IntPtr.Zero)
            {
                throw new PdfOperationException("A printed sheet couldn't be created.");
            }

            try
            {
                foreach (var placement in side.Placements)
                {
                    if (!xobjects.TryGetValue(placement.PageIndex, out var xobject))
                    {
                        // NOTE: PDFium gives the XObject the page's display matrix, so its space is the page as
                        // displayed: (0, 0) to (display width, display height), y up, /Rotate already applied.
                        xobject = PdfiumNative.FPDF_NewXObjectFromPage(output.Handle, input.Handle, placement.PageIndex);
                        if (xobject == IntPtr.Zero)
                        {
                            throw new PdfOperationException($"Page {placement.PageIndex + 1} couldn't be laid out for printing.");
                        }

                        xobjects[placement.PageIndex] = xobject;
                    }

                    var form = PdfiumNative.FPDF_NewFormObjectFromXObject(xobject);
                    if (form == IntPtr.Zero)
                    {
                        throw new PdfOperationException($"Page {placement.PageIndex + 1} couldn't be laid out for printing.");
                    }

                    var page = pages[placement.PageIndex];
                    var displayed = new PageInfo(page.Index, 0, 0, page.DisplayWidth, page.DisplayHeight, 0);
                    var m = PlacementMatrix.Compute(displayed, placement, side.Height);
                    var matrix = new FsMatrix { A = (float)m.A, B = (float)m.B, C = (float)m.C, D = (float)m.D, E = (float)m.E, F = (float)m.F };
                    if (PdfiumNative.FPDFPageObj_SetMatrix(form, matrix) == 0)
                    {
                        PdfiumNative.FPDFPageObj_Destroy(form);
                        throw new PdfOperationException($"Page {placement.PageIndex + 1} couldn't be laid out for printing.");
                    }

                    PdfiumNative.FPDFPage_InsertObject(sheet, form);
                }

                PdfiumNative.FPDFPage_GenerateContent(sheet);
            }
            finally
            {
                PdfiumNative.FPDF_ClosePage(sheet);
            }
        }
    }
}
