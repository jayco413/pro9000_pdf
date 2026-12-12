using System.Runtime.InteropServices;

namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>
    /// P/Invoke declarations for the parts of PDFium the app uses. Every call must run on the PDFium thread
    /// (<see cref="PdfiumThread"/>), because the library is not thread-safe.
    /// </summary>
    /// <remarks>
    /// NOTE: PDFium's <c>unsigned long</c> is 32 bits on Windows and 64 on Linux, so imports declare it as
    /// <see cref="CULong"/>. Where callers work in <see cref="uint"/>, a private import is wrapped by a public method
    /// that converts; the values (lengths, flags, action types) always fit in 32 bits.
    /// </remarks>
    internal static partial class PdfiumNative
    {
        private const string Lib = "pdfium";

        public const int BitmapBgra = 4;
        public const int RenderAnnotations = 0x01;
        public const int RenderLcdText = 0x02;
        public const int RenderGrayscale = 0x08;
        public const int FlattenForPrint = 1;
        public const int RenderPrinting = 0x800;
        public const uint SaveIncremental = 1;
        public const uint SaveNoIncremental = 2;
        public const uint SaveRemoveSecurity = 3;
        public const int FontTrueType = 2;
        public const int TextRenderInvisible = 3;
        public const int PageObjText = 1;
        public const int PageObjPath = 2;
        public const int PageObjImage = 3;
        public const int PageObjShading = 4;
        public const int PageObjForm = 5;
        public const int SegmentLineTo = 0;
        public const int SegmentBezierTo = 1;
        public const int SegmentMoveTo = 2;
        public const int FillModeWinding = 2;
        public const int AnnotFlagPrint = 4;

        public const int ErrorPassword = 4;

        public const int AnnotText = 1;
        public const int AnnotLink = 2;
        public const int AnnotSquare = 5;
        public const int AnnotCircle = 6;
        public const int AnnotPolygon = 7;
        public const int AnnotHighlight = 9;
        public const int AnnotUnderline = 10;
        public const int AnnotStrikeOut = 12;
        public const int AnnotInk = 15;
        public const int AnnotPopup = 16;
        public const int AnnotWidget = 20;
        public const int AnnotStamp = 13;

        public const uint ActionGoTo = 1;
        public const uint ActionUri = 3;

        [LibraryImport(Lib)]
        public static partial void FPDF_InitLibraryWithConfig(in LibraryConfig config);

        [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)]
        public static partial IntPtr FPDF_LoadMemDocument64(IntPtr data, nuint size, string? password);

        [LibraryImport(Lib, EntryPoint = "FPDF_GetLastError")]
        private static partial CULong FPDF_GetLastErrorNative();

        public static uint FPDF_GetLastError() => (uint)FPDF_GetLastErrorNative().Value;

        [LibraryImport(Lib)]
        public static partial void FPDF_CloseDocument(IntPtr document);

        [LibraryImport(Lib)]
        public static partial IntPtr FPDF_CreateNewDocument();

        [LibraryImport(Lib)]
        public static partial int FPDF_GetPageCount(IntPtr document);

        [LibraryImport(Lib)]
        public static partial IntPtr FPDF_LoadPage(IntPtr document, int index);

        [LibraryImport(Lib)]
        public static partial void FPDF_ClosePage(IntPtr page);

        [LibraryImport(Lib)]
        public static partial int FPDF_GetPageBoundingBox(IntPtr page, out FsRectF rect);

        [LibraryImport(Lib)]
        public static partial int FPDFPage_GetRotation(IntPtr page);

        [LibraryImport(Lib)]
        public static partial void FPDFPage_SetRotation(IntPtr page, int rotation);

        [LibraryImport(Lib)]
        public static partial IntPtr FPDFBitmap_CreateEx(int width, int height, int format, IntPtr firstScan, int stride);

        [LibraryImport(Lib, EntryPoint = "FPDFBitmap_FillRect")]
        private static partial int FPDFBitmap_FillRectNative(IntPtr bitmap, int left, int top, int width, int height, CULong color);

        public static int FPDFBitmap_FillRect(IntPtr bitmap, int left, int top, int width, int height, uint color) => FPDFBitmap_FillRectNative(bitmap, left, top, width, height, new CULong(color));

        [LibraryImport(Lib)]
        public static partial void FPDFBitmap_Destroy(IntPtr bitmap);

        [LibraryImport(Lib)]
        public static partial void FPDF_RenderPageBitmap(IntPtr bitmap, IntPtr page, int startX, int startY, int sizeX, int sizeY, int rotate, int flags);

        [LibraryImport(Lib, EntryPoint = "FPDF_SaveAsCopy")]
        private static partial int FPDF_SaveAsCopyNative(IntPtr document, IntPtr fileWrite, CULong flags);

        public static int FPDF_SaveAsCopy(IntPtr document, IntPtr fileWrite, uint flags) => FPDF_SaveAsCopyNative(document, fileWrite, new CULong(flags));

        [LibraryImport(Lib, EntryPoint = "FPDF_ImportPagesByIndex")]
        private static partial int FPDF_ImportPagesByIndexNative(IntPtr dest, IntPtr src, int[] pageIndices, CULong length, int index);

        public static int FPDF_ImportPagesByIndex(IntPtr dest, IntPtr src, int[] pageIndices, uint length, int index) => FPDF_ImportPagesByIndexNative(dest, src, pageIndices, new CULong(length), index);

        [LibraryImport(Lib, EntryPoint = "FPDF_MovePages")]
        private static partial int FPDF_MovePagesNative(IntPtr document, int[] pageIndices, CULong length, int destPageIndex);

        public static int FPDF_MovePages(IntPtr document, int[] pageIndices, uint length, int destPageIndex) => FPDF_MovePagesNative(document, pageIndices, new CULong(length), destPageIndex);

        [LibraryImport(Lib)]
        public static partial void FPDFPage_Delete(IntPtr document, int index);

        [LibraryImport(Lib)]
        public static partial IntPtr FPDFPage_New(IntPtr document, int index, double width, double height);

        [LibraryImport(Lib)]
        public static partial int FPDFPage_GenerateContent(IntPtr page);

        [LibraryImport(Lib)]
        public static partial int FPDFPage_Flatten(IntPtr page, int flag);

        [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)]
        public static partial int FPDFAnnot_HasKey(IntPtr annotation, string key);

        [LibraryImport(Lib, EntryPoint = "FPDF_GetPageLabel")]
        private static partial CULong FPDF_GetPageLabelNative(IntPtr document, int pageIndex, IntPtr buffer, CULong length);

        public static uint FPDF_GetPageLabel(IntPtr document, int pageIndex, IntPtr buffer, uint length) => (uint)FPDF_GetPageLabelNative(document, pageIndex, buffer, new CULong(length)).Value;

        [LibraryImport(Lib)]
        public static partial IntPtr FPDF_NewXObjectFromPage(IntPtr destDocument, IntPtr sourceDocument, int sourcePageIndex);

        [LibraryImport(Lib)]
        public static partial void FPDF_CloseXObject(IntPtr xobject);

        [LibraryImport(Lib)]
        public static partial IntPtr FPDF_NewFormObjectFromXObject(IntPtr xobject);

        [LibraryImport(Lib)]
        public static partial IntPtr FPDFText_LoadPage(IntPtr page);

        [LibraryImport(Lib)]
        public static partial void FPDFText_ClosePage(IntPtr textPage);

        [LibraryImport(Lib)]
        public static partial int FPDFText_CountChars(IntPtr textPage);

        [LibraryImport(Lib)]
        public static partial uint FPDFText_GetUnicode(IntPtr textPage, int index);

        [LibraryImport(Lib)]
        public static partial int FPDFText_GetLooseCharBox(IntPtr textPage, int index, out FsRectF rect);

        [LibraryImport(Lib)]
        public static partial int FPDFLink_Enumerate(IntPtr page, ref int startPos, out IntPtr link);

        [LibraryImport(Lib)]
        public static partial int FPDFLink_GetAnnotRect(IntPtr link, out FsRectF rect);

        [LibraryImport(Lib)]
        public static partial IntPtr FPDFLink_GetDest(IntPtr document, IntPtr link);

        [LibraryImport(Lib)]
        public static partial IntPtr FPDFLink_GetAction(IntPtr link);

        [LibraryImport(Lib, EntryPoint = "FPDFAction_GetType")]
        private static partial CULong FPDFAction_GetTypeNative(IntPtr action);

        public static uint FPDFAction_GetType(IntPtr action) => (uint)FPDFAction_GetTypeNative(action).Value;

        [LibraryImport(Lib)]
        public static partial IntPtr FPDFAction_GetDest(IntPtr document, IntPtr action);

        [LibraryImport(Lib, EntryPoint = "FPDFAction_GetURIPath")]
        private static partial CULong FPDFAction_GetURIPathNative(IntPtr document, IntPtr action, IntPtr buffer, CULong length);

        public static uint FPDFAction_GetURIPath(IntPtr document, IntPtr action, IntPtr buffer, uint length) => (uint)FPDFAction_GetURIPathNative(document, action, buffer, new CULong(length)).Value;

        [LibraryImport(Lib)]
        public static partial int FPDFDest_GetDestPageIndex(IntPtr document, IntPtr dest);

        [LibraryImport(Lib)]
        public static partial IntPtr FPDFBookmark_GetFirstChild(IntPtr document, IntPtr bookmark);

        [LibraryImport(Lib)]
        public static partial IntPtr FPDFBookmark_GetNextSibling(IntPtr document, IntPtr bookmark);

        [LibraryImport(Lib, EntryPoint = "FPDFBookmark_GetTitle")]
        private static partial CULong FPDFBookmark_GetTitleNative(IntPtr bookmark, IntPtr buffer, CULong length);

        public static uint FPDFBookmark_GetTitle(IntPtr bookmark, IntPtr buffer, uint length) => (uint)FPDFBookmark_GetTitleNative(bookmark, buffer, new CULong(length)).Value;

        [LibraryImport(Lib)]
        public static partial IntPtr FPDFBookmark_GetDest(IntPtr document, IntPtr bookmark);

        [LibraryImport(Lib)]
        public static partial IntPtr FPDFBookmark_GetAction(IntPtr bookmark);

        [LibraryImport(Lib, EntryPoint = "FPDF_GetMetaText", StringMarshalling = StringMarshalling.Utf8)]
        private static partial CULong FPDF_GetMetaTextNative(IntPtr document, string tag, IntPtr buffer, CULong length);

        public static uint FPDF_GetMetaText(IntPtr document, string tag, IntPtr buffer, uint length) => (uint)FPDF_GetMetaTextNative(document, tag, buffer, new CULong(length)).Value;

        [LibraryImport(Lib)]
        public static partial int FPDF_GetFileVersion(IntPtr document, out int version);

        [LibraryImport(Lib)]
        public static partial int FPDF_GetSecurityHandlerRevision(IntPtr document);

        [LibraryImport(Lib)]
        public static partial int FPDF_GetFormType(IntPtr document);

        [LibraryImport(Lib)]
        public static partial int FPDFPage_GetAnnotCount(IntPtr page);

        [LibraryImport(Lib)]
        public static partial IntPtr FPDFPage_GetAnnot(IntPtr page, int index);

        [LibraryImport(Lib)]
        public static partial IntPtr FPDFPage_CreateAnnot(IntPtr page, int subtype);

        [LibraryImport(Lib)]
        public static partial int FPDFPage_RemoveAnnot(IntPtr page, int index);

        [LibraryImport(Lib)]
        public static partial void FPDFPage_CloseAnnot(IntPtr annotation);

        [LibraryImport(Lib)]
        public static partial int FPDFAnnot_GetSubtype(IntPtr annotation);

        [LibraryImport(Lib)]
        public static partial int FPDFAnnot_SetRect(IntPtr annotation, in FsRectF rect);

        [LibraryImport(Lib)]
        public static partial int FPDFAnnot_GetRect(IntPtr annotation, out FsRectF rect);

        [LibraryImport(Lib)]
        public static partial int FPDFAnnot_AppendObject(IntPtr annotation, IntPtr pageObject);

        [LibraryImport(Lib)]
        public static partial int FPDFAnnot_SetColor(IntPtr annotation, int type, uint r, uint g, uint b, uint a);

        [LibraryImport(Lib)]
        public static partial int FPDFAnnot_AppendAttachmentPoints(IntPtr annotation, in FsQuadPointsF quad);

        [LibraryImport(Lib)]
        public static partial int FPDFAnnot_AddInkStroke(IntPtr annotation, FsPointF[] points, nuint count);

        [LibraryImport(Lib)]
        public static partial int FPDFAnnot_SetBorder(IntPtr annotation, float horizontalRadius, float verticalRadius, float width);

        [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)]
        public static partial IntPtr FPDFAnnot_GetLinkedAnnot(IntPtr annotation, string key);

        /// <summary>With a null value, removes the appearance stream for the mode (0 normal, 1 rollover, 2 down).</summary>
        [LibraryImport(Lib)]
        public static partial int FPDFAnnot_SetAP(IntPtr annotation, int appearanceMode, IntPtr value);

        [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)]
        public static partial int FPDFAnnot_SetStringValue(IntPtr annotation, string key, [MarshalAs(UnmanagedType.LPWStr)] string value);

        [LibraryImport(Lib, EntryPoint = "FPDFAnnot_GetStringValue", StringMarshalling = StringMarshalling.Utf8)]
        private static partial CULong FPDFAnnot_GetStringValueNative(IntPtr annotation, string key, IntPtr buffer, CULong length);

        public static uint FPDFAnnot_GetStringValue(IntPtr annotation, string key, IntPtr buffer, uint length) => (uint)FPDFAnnot_GetStringValueNative(annotation, key, buffer, new CULong(length)).Value;

        [LibraryImport(Lib)]
        public static partial int FPDFAnnot_SetFlags(IntPtr annotation, int flags);

        [LibraryImport(Lib)]
        public static partial IntPtr FPDFPageObj_NewImageObj(IntPtr document);

        [LibraryImport(Lib)]
        public static partial int FPDFImageObj_SetBitmap(IntPtr pages, int count, IntPtr imageObject, IntPtr bitmap);

        [LibraryImport(Lib)]
        public static partial int FPDFPageObj_SetMatrix(IntPtr pageObject, in FsMatrix matrix);

        [LibraryImport(Lib)]
        public static partial void FPDFPage_InsertObject(IntPtr page, IntPtr pageObject);

        [LibraryImport(Lib)]
        public static partial void FPDFPageObj_Destroy(IntPtr pageObject);

        [LibraryImport(Lib)]
        public static partial IntPtr FPDFText_LoadFont(IntPtr document, byte[] data, uint size, int fontType, int cid);

        [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)]
        public static partial IntPtr FPDFText_LoadStandardFont(IntPtr document, string font);

        [LibraryImport(Lib)]
        public static partial void FPDFFont_Close(IntPtr font);

        [LibraryImport(Lib)]
        public static partial IntPtr FPDFPageObj_CreateTextObj(IntPtr document, IntPtr font, float size);

        [LibraryImport(Lib)]
        public static partial int FPDFText_SetText(IntPtr textObject, [MarshalAs(UnmanagedType.LPWStr)] string text);

        [LibraryImport(Lib)]
        public static partial int FPDFTextObj_SetTextRenderMode(IntPtr textObject, int mode);

        [LibraryImport(Lib)]
        public static partial int FPDFPageObj_SetFillColor(IntPtr pageObject, uint r, uint g, uint b, uint a);

        [LibraryImport(Lib)]
        public static partial int FPDFPageObj_GetBounds(IntPtr pageObject, out float left, out float bottom, out float right, out float top);

        [LibraryImport(Lib)]
        public static partial IntPtr FPDFDOC_InitFormFillEnvironment(IntPtr document, IntPtr formInfo);

        [LibraryImport(Lib)]
        public static partial void FPDFDOC_ExitFormFillEnvironment(IntPtr form);

        [LibraryImport(Lib)]
        public static partial void FORM_OnAfterLoadPage(IntPtr page, IntPtr form);

        [LibraryImport(Lib)]
        public static partial void FORM_DoDocumentJSAction(IntPtr form);

        [LibraryImport(Lib)]
        public static partial void FORM_OnBeforeClosePage(IntPtr page, IntPtr form);

        [LibraryImport(Lib)]
        public static partial void FPDF_FFLDraw(IntPtr form, IntPtr bitmap, IntPtr page, int startX, int startY, int sizeX, int sizeY, int rotate, int flags);

        [LibraryImport(Lib, EntryPoint = "FPDF_SetFormFieldHighlightColor")]
        private static partial void FPDF_SetFormFieldHighlightColorNative(IntPtr form, int fieldType, CULong color);

        public static void FPDF_SetFormFieldHighlightColor(IntPtr form, int fieldType, uint color) => FPDF_SetFormFieldHighlightColorNative(form, fieldType, new CULong(color));

        [LibraryImport(Lib)]
        public static partial void FPDF_SetFormFieldHighlightAlpha(IntPtr form, byte alpha);

        [LibraryImport(Lib)]
        public static partial int FPDFPage_HasFormFieldAtPoint(IntPtr form, IntPtr page, double x, double y);

        [LibraryImport(Lib)]
        public static partial int FORM_OnMouseMove(IntPtr form, IntPtr page, int modifier, double x, double y);

        [LibraryImport(Lib)]
        public static partial int FORM_OnLButtonDown(IntPtr form, IntPtr page, int modifier, double x, double y);

        [LibraryImport(Lib)]
        public static partial int FORM_OnLButtonUp(IntPtr form, IntPtr page, int modifier, double x, double y);

        [LibraryImport(Lib)]
        public static partial int FORM_OnLButtonDoubleClick(IntPtr form, IntPtr page, int modifier, double x, double y);

        [LibraryImport(Lib)]
        public static partial int FORM_OnKeyDown(IntPtr form, IntPtr page, int keyCode, int modifier);

        [LibraryImport(Lib)]
        public static partial int FORM_OnKeyUp(IntPtr form, IntPtr page, int keyCode, int modifier);

        [LibraryImport(Lib)]
        public static partial int FORM_OnChar(IntPtr form, IntPtr page, int character, int modifier);

        [LibraryImport(Lib)]
        public static partial int FORM_ForceToKillFocus(IntPtr form);

        [LibraryImport(Lib)]
        public static partial int FPDFPage_CountObjects(IntPtr page);

        [LibraryImport(Lib)]
        public static partial IntPtr FPDFPage_GetObject(IntPtr page, int index);

        [LibraryImport(Lib)]
        public static partial int FPDFPage_RemoveObject(IntPtr page, IntPtr pageObject);

        [LibraryImport(Lib)]
        public static partial int FPDFPage_InsertObjectAtIndex(IntPtr page, IntPtr pageObject, nuint index);

        [LibraryImport(Lib)]
        public static partial int FPDFPageObj_GetType(IntPtr pageObject);

        [LibraryImport(Lib)]
        public static partial int FPDFPageObj_GetMatrix(IntPtr pageObject, out FsMatrix matrix);

        [LibraryImport(Lib)]
        public static partial CULong FPDFTextObj_GetText(IntPtr textObject, IntPtr textPage, byte[]? buffer, CULong length);

        [LibraryImport(Lib)]
        public static partial IntPtr FPDFFont_GetGlyphPath(IntPtr font, uint glyph, float fontSize);

        [LibraryImport(Lib)]
        public static partial int FPDFGlyphPath_CountGlyphSegments(IntPtr glyphPath);

        [LibraryImport(Lib)]
        public static partial IntPtr FPDFGlyphPath_GetGlyphPathSegment(IntPtr glyphPath, int index);

        [LibraryImport(Lib)]
        public static partial int FPDFFont_GetFlags(IntPtr font);

        [LibraryImport(Lib)]
        public static partial int FPDFFont_GetWeight(IntPtr font);

        [LibraryImport(Lib)]
        public static partial nuint FPDFFont_GetBaseFontName(IntPtr font, byte[]? buffer, nuint length);

        [LibraryImport(Lib)]
        public static partial void FPDFPageObj_Transform(IntPtr pageObject, double a, double b, double c, double d, double e, double f);

        [LibraryImport(Lib)]
        public static partial void FPDFPageObj_TransformClipPath(IntPtr pageObject, double a, double b, double c, double d, double e, double f);

        /// <summary>The object's clip path, in page coordinates, or zero when it has none. Owned by the object.</summary>
        [LibraryImport(Lib)]
        public static partial IntPtr FPDFPageObj_GetClipPath(IntPtr pageObject);

        [LibraryImport(Lib)]
        public static partial int FPDFClipPath_CountPaths(IntPtr clipPath);

        [LibraryImport(Lib)]
        public static partial int FPDFClipPath_CountPathSegments(IntPtr clipPath, int pathIndex);

        [LibraryImport(Lib)]
        public static partial IntPtr FPDFClipPath_GetPathSegment(IntPtr clipPath, int pathIndex, int segmentIndex);

        [LibraryImport(Lib)]
        public static partial int FPDFPath_CountSegments(IntPtr path);

        [LibraryImport(Lib)]
        public static partial IntPtr FPDFPath_GetPathSegment(IntPtr path, int index);

        [LibraryImport(Lib)]
        public static partial int FPDFPathSegment_GetPoint(IntPtr segment, out float x, out float y);

        [LibraryImport(Lib)]
        public static partial int FPDFPathSegment_GetType(IntPtr segment);

        [LibraryImport(Lib)]
        public static partial int FPDFPathSegment_GetClose(IntPtr segment);

        [LibraryImport(Lib)]
        public static partial int FPDFPath_GetDrawMode(IntPtr path, out int fillMode, out int stroke);

        [LibraryImport(Lib)]
        public static partial int FPDFFormObj_CountObjects(IntPtr formObject);

        [LibraryImport(Lib)]
        public static partial IntPtr FPDFFormObj_GetObject(IntPtr formObject, CULong index);

        [LibraryImport(Lib)]
        public static partial int FPDFPageObj_GetFillColor(IntPtr pageObject, out uint r, out uint g, out uint b, out uint a);

        [LibraryImport(Lib)]
        public static partial int FPDFPageObj_GetStrokeColor(IntPtr pageObject, out uint r, out uint g, out uint b, out uint a);

        [LibraryImport(Lib)]
        public static partial int FPDFPageObj_SetStrokeColor(IntPtr pageObject, uint r, uint g, uint b, uint a);

        [LibraryImport(Lib)]
        public static partial int FPDFPageObj_HasTransparency(IntPtr pageObject);

        [LibraryImport(Lib)]
        public static partial IntPtr FPDFPageObj_CreateNewRect(float x, float y, float width, float height);

        [LibraryImport(Lib)]
        public static partial int FPDFPath_SetDrawMode(IntPtr path, int fillMode, int stroke);

        [LibraryImport(Lib)]
        public static partial IntPtr FPDFTextObj_GetFont(IntPtr text);

        [LibraryImport(Lib)]
        public static partial int FPDFTextObj_GetFontSize(IntPtr text, out float size);

        [LibraryImport(Lib)]
        public static partial int FPDFTextObj_GetTextRenderMode(IntPtr text);

        [LibraryImport(Lib)]
        public static partial IntPtr FPDFText_GetTextObject(IntPtr textPage, int index);

        [LibraryImport(Lib)]
        public static partial int FPDFText_IsGenerated(IntPtr textPage, int index);

        [LibraryImport(Lib)]
        public static partial int FPDFText_GetCharOrigin(IntPtr textPage, int index, out double x, out double y);

        [LibraryImport(Lib)]
        public static partial IntPtr FPDFImageObj_GetBitmap(IntPtr imageObject);

        [LibraryImport(Lib)]
        public static partial int FPDFImageObj_GetImageMetadata(IntPtr imageObject, IntPtr page, out ImageMetadata metadata);

        [LibraryImport(Lib)]
        public static partial int FPDFBitmap_GetFormat(IntPtr bitmap);

        [LibraryImport(Lib)]
        public static partial int FPDFBitmap_GetWidth(IntPtr bitmap);

        [LibraryImport(Lib)]
        public static partial int FPDFBitmap_GetHeight(IntPtr bitmap);

        [LibraryImport(Lib)]
        public static partial int FPDFBitmap_GetStride(IntPtr bitmap);

        [LibraryImport(Lib)]
        public static partial IntPtr FPDFBitmap_GetBuffer(IntPtr bitmap);

        // unsigned long is 32 bits on Windows and 64 on Linux; CULong follows the platform.
        [LibraryImport(Lib)]
        public static partial int FPDF_GetSignatureCount(IntPtr document);

        [LibraryImport(Lib)]
        public static partial IntPtr FPDF_GetSignatureObject(IntPtr document, int index);

        [LibraryImport(Lib)]
        public static partial CULong FPDFSignatureObj_GetContents(IntPtr signature, byte[]? buffer, CULong length);

        [LibraryImport(Lib)]
        public static partial CULong FPDFSignatureObj_GetByteRange(IntPtr signature, int[]? buffer, CULong length);

        [LibraryImport(Lib)]
        public static partial CULong FPDFSignatureObj_GetSubFilter(IntPtr signature, byte[]? buffer, CULong length);

        [LibraryImport(Lib)]
        public static partial CULong FPDFSignatureObj_GetReason(IntPtr signature, byte[]? buffer, CULong length);

        [LibraryImport(Lib)]
        public static partial CULong FPDFSignatureObj_GetTime(IntPtr signature, byte[]? buffer, CULong length);
    }
}
