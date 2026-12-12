# Printing, Exporting and File Size

This guide covers printing, saving pages as images or text, and making a PDF file smaller.

## Printing

1. Choose **File > Print...** (Ctrl+P) or the printer button on the toolbar.
2. In the **Print** dialog, choose:
   - **Printer:** your default printer is chosen to start.
   - **Pages:** **All pages**, **Current page**, or **Pages** with a range such as `1-3, 5` (see
     [Typing page ranges](Organizing%20Pages%20and%20Bookmarks.md#typing-page-ranges)).
   - **Copies:** 1 to 999.
   - **Page scaling:** how each page fits the paper:
     - **Fit to printable area** (the default) makes each page as large as fits inside the printer's margins.
     - **Actual size** prints at the document's own size, centered on the paper. Anything past the paper's edge is
       cut off.
     - **Shrink oversized pages** shrinks pages that are too big and leaves the rest at actual size.
     - **Custom scale** prints at the percentage you enter (1 to 1000%), centered on the paper.
   - **Pages per sheet:** 1, 2, 4, 6, 9 or 16 pages on each side of the paper. Page scaling only applies with 1 page per
     sheet.
   - **Booklet (fold sheets in half):** arranges the pages so that the printed stack, folded in half, reads in order.
     Booklets print on both sides, flipped on the short edge, so this sets the pages per sheet and sides for you.
   - **Sides:** **One-sided**, **Two-sided, flip on long edge** or **Two-sided, flip on short edge**.
   - **Print in grayscale:** prints without color.
3. Choose **Print**. The status bar says **Sent to the printer.**

What you typed into form fields is printed. Pages are printed on the paper size the printer is set to use.

If no printers are set up, PDF Pro 9000 says so; add a printer in your system settings and try again. If you choose
two-sided printing on a printer that can't print on both sides, PDF Pro 9000 tells you to choose one-sided printing or
another printer.

## Saving pages as images

1. Choose **File > Export > Pages as images...**.
2. Choose the **Format**: **PNG (sharp text, larger files)** or **JPEG (photos, smaller files)**.
3. Choose the **Resolution (dots per inch)**, from 36 to 600. The default is 150. Higher numbers give sharper,
   larger images.
4. Enter the **Pages** to export, and choose **Export**.
5. Choose the folder to save the images in.

Each page becomes one image, named after the document and the page number, such as "Report - Page 003.png" in a
document of 100 pages or more. Page numbers are padded with zeros so the files sort in page order. If a file with that name already exists, a number is added instead of replacing it.

## Saving the text

Choose **File > Export > All text...**, then choose where to save the text file. It contains the text of every page.

Scanned pages only have text after you run **Pages > Recognize text (OCR)...**.

## Making a file smaller

Scanned documents and documents with many photos can be large. To make them smaller:

1. Choose **Pages > Reduce file size...**.
2. Choose the **Image detail**:
   - **Smallest file (images at 100 ppi)**
   - **Balanced (images at 150 ppi)** (the default)
   - **Better images (200 ppi)**
3. Choose **Reduce**. The status bar shows the old and new sizes and how much smaller the file is, or says the file is
   already about as small as it can be made.
4. Save the file to keep the smaller version. Use Undo if you don't like the result.

Images are only made smaller when they're shown at more detail than the level you chose; small images are left alone.
Identical images are stored once, and parts of the file nothing uses are dropped.

### Limits

- Fonts aren't made smaller.
- Some kinds of images aren't made smaller: CMYK images, images with a limited color palette, JPEG 2000 images, and
  images used only by comments.
