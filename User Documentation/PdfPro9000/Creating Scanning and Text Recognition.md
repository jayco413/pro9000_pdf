# Creating, Scanning and Text Recognition

PDF Pro 9000 can make new PDFs from images, a scanner, the clipboard or blank pages, combine several files into one,
and make scanned pages searchable.

Every new document opens in its own tab without a file yet. Choose **File > Save** to pick where to save it.

## From images

1. Choose **File > Create PDF from images...**, or **Create PDF from images...** on the start page.
2. Pick one or more PNG, JPEG, BMP, GIF or TIFF files.

Each image becomes a page. A TIFF file with several pages (as many scanners make) becomes
several pages. Pages are sized from each image's resolution.

You can also open an image with **File > Open...** or drag images onto the window to make a PDF from them.

## From a scanner

1. Choose **File > Create PDF from scanner...**. PDF Pro 9000 looks for scanners.
2. In the **Scan** dialog, choose the **Scanner**, the **Quality** (150, 200, 300 or 600 dpi; 200 dpi suits documents and
   300 dpi small print) and the **Color** (**Color**, **Gray** or **Black and white**).
3. Put the first page on the scanner and choose **Scan**.
4. After each page, PDF Pro 9000 asks **Scan another page?** Put the next page on the scanner and choose **Yes** to scan
   it, **No** to finish, or **Cancel** to stop without making a PDF.

The scanned pages open as a new document named "Scan" with the date and time. If the scanner fails partway, you can
choose to make a PDF from the pages already scanned.

If no scanner is found, check that it is on, connected and installed, then try again.

Scanned pages are pictures. To search or copy their text, run **Recognize text (OCR)** afterward (see below).

### Limits

- Document feeder and two-sided scanning options, a preview, and cropping aren't available yet.
- On Windows, scanners must work with Windows Image Acquisition (WIA). Scanners that only offer TWAIN drivers aren't
  supported.
- On Linux, scanning uses SANE and needs the `sane-utils` package installed.

## From the clipboard

Copy a screenshot or picture, then choose **File > Create PDF from clipboard image**. If the clipboard has no image,
PDF Pro 9000 says so.

## A blank PDF

1. Choose **File > Create blank PDF**, or **Create blank PDF** on the start page.
2. Choose the **Page size** (**Letter (8.5 × 11 in)**, **Legal (8.5 × 14 in)** or **A4**) and the **Number of pages**
   (1 to 500).
3. Choose **Create**.

## Combining files

1. Choose **File > Combine files...**, or **Combine files...** on the start page. The **Combine files** window opens,
   already listing the file of the document you're viewing, if it has been saved.
   A file that is open in PDF Pro 9000 with unsaved changes is combined with those changes; other files are used as
   saved on disk.
2. Choose **Add files...** to add PDFs or images, or drag files onto the window.
3. Files are combined from top to bottom. Select a file and choose **Move up** or **Move down** to change the order, or
   **Remove** to take it out of the list.
4. Choose **Combine**.

The result opens as a new document named "Combined.pdf". If a PDF in the list needs a password, you're asked for it.

To add pages to the document you already have open, use **Pages > Insert pages from file...** instead (see
[Organizing Pages and Bookmarks](Organizing%20Pages%20and%20Bookmarks.md)).

## Recognizing text in scanned pages (OCR)

Text recognition reads the words in scanned pages and adds them as invisible text behind the page image. The page looks
the same, but you can now search, select and copy its text.

1. Choose **Pages > Recognize text (OCR)...**.
2. Enter the pages to process (all pages to start) and choose **Recognize**.
3. The status bar shows progress page by page, then how many words were recognized.
4. Save the file to keep the recognized text.

Pages that already have text are skipped, and the status bar says how many were skipped. This is one step you can undo.

### Limits

- Text recognition reads English.
- If the message **The text recognition data is missing. Reinstall PDF Pro 9000 to restore it.** appears, the files
  that recognition needs aren't installed.
