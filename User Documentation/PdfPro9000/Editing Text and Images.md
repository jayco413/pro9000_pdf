# Editing Text and Images

PDF Pro 9000 can change the text and pictures that are already on a page, and add new text, images, headers, footers
and watermarks.

## Changing text and images on a page

1. Choose **Edit > Edit text and images**, or the **Edit text and images on the page** button on the toolbar.
   Lines of text and images you can edit on the page you're viewing (and the pages just before and after it) are
   outlined.
2. Click a line of text or an image to select it. Then:
   - **Move it:** drag it.
   - **Resize it:** drag one of its corners.
   - **Change it:** double-click it. For text, the **Edit text** dialog opens: change the text and choose **OK**. For
     an image, choose another picture file to put in its place. The new picture is fitted inside the old one's box
     without being stretched.
   - **Remove it:** press Delete. Clearing all the text in the **Edit text** dialog also removes the line.
3. Press Esc to clear the selection. Choose another tool, or press V for **Select**, when you're done.

Each change is one step you can undo.

### Fonts when you change text

A line keeps its original font when that font has every letter you typed. Many PDFs only include the letters they
originally used, so a new letter may be missing from the font. In that case the line switches to a similar standard
font, and the status bar says **The line's own font doesn't have all of these letters, so the line now uses a similar
standard font.**

If a letter or symbol can't be shown with any available font, the change is refused and the line stays as it was.

### Limits

- A longer line doesn't wrap into the next line; it just runs on. Paragraphs don't reflow.
- You type the new text in a dialog, not directly on the page.
- You can't choose the font, size or color while editing.
- Text and images inside reused drawings in the PDF (for example a logo repeated on every page) aren't offered for
  editing.
- Rotated text may not be grouped into whole lines.
- If the page changed since you selected something, you're asked to choose the text or image again.

## Adding text

1. Choose **Comment > Add text**, or the **Add text** button on the toolbar.
2. Click where the text should start.
3. Type the text in the **Add text** dialog and choose **OK**. Each line you type becomes a line on the page.

The text is added in the **Added text color** and at the **Added text size (points)** from **Edit > Settings...** (black and
12 points to start). It becomes part of the page itself, not a comment, so it doesn't appear in the Comments pane. Use
Undo to take it back.

For text in a box with a border, use **Add text box** instead (see [Comments and Markup](Comments%20and%20Markup.md)).

## Adding an image

1. Choose **Comment > Add image**, or the **Add an image** button on the toolbar.
2. Click where the image goes, or drag to mark the area it should fill.
3. Choose a PNG, JPEG, BMP, GIF or TIFF file.

If you clicked, the image is placed at its natural size, but never wider than half the page. If you dragged, it's
fitted inside the area you marked, keeping its proportions.

After it's placed, the image is selected and the tool goes back to **Select**. Drag the middle to move it, drag a
corner to resize it (it keeps its proportions), or press Delete to remove it. The image is listed as a stamp in the
Comments pane.

## Adding a header and footer

Use this for page numbers, dates or a running title.

1. Choose **Pages > Add header and footer...**.
2. Fill in the dialog:
   - **Text:** what to print. These codes are replaced on each page: `{page}` is the page number, `{total}` the number of
     pages, `{date}` today's date and `{file}` the file name. The text starts as `Page {page} of {total}`.
   - **Position:** top left, top center, top right, bottom left, bottom center (the default) or bottom right.
   - **Font size (points):** 4 to 72.
   - **Distance from the edge (points):** 0 to 300. There are 72 points in an inch.
   - **First page number:** the number `{page}` shows on the first page you chose.
   - **Color:** black, gray, red, blue or green.
   - **Pages:** which pages get it, such as `2-10` or `all`.
3. Choose **Add**.

The header or footer becomes part of the pages. To remove it, use Undo.

## Adding a watermark

1. Choose **Pages > Add watermark...**.
2. Fill in the dialog:
   - **Text:** such as `CONFIDENTIAL` (the default).
   - **Font size (points):** 8 to 400.
   - **Angle (degrees):** -180 to 180. The default is 45.
   - **Opacity (percent):** 5 to 100. Lower numbers are fainter. The default is 25.
   - **Color:** black, gray, red, blue or green.
   - **Pages:** which pages get it.
3. Choose **Add**.

The watermark is drawn across the middle of each page and becomes part of the page. To remove it, use Undo.
