# Opening, Viewing and Navigating

This guide covers the everyday basics: opening files, reading them comfortably, finding your way around, and saving
your changes.

## Opening files

You can open a PDF in any of these ways:

- Choose **File > Open...** (Ctrl+O), or **Open file...** on the start page. You can pick several files at once.
- Choose a file under **File > Open recent**, or click it in the **Recent files** list on the start page.
- Drag PDF files from File Explorer onto the window.
- Double-click a PDF in File Explorer when PDF Pro 9000 is your default PDF app (see
  [Settings and Default App](Settings%20and%20Default%20App.md)).

Each document opens in its own tab. If the file is already open, PDF Pro 9000 switches to its tab instead of opening
it twice. If PDF Pro 9000 is already running when you open a file from File Explorer, the file opens as a new tab in
the window you already have.

If you open or drop an image file (PNG, JPEG, BMP, GIF or TIFF), PDF Pro 9000 makes a new PDF from it. See
[Creating, Scanning and Text Recognition](Creating%20Scanning%20and%20Text%20Recognition.md).

### Password-protected files

When a file needs a password to open, the **Password required** dialog asks for it. If the password is wrong, the
dialog says so and lets you try again. Choose **Cancel** to give up.

### Recent files

The start page and **File > Open recent** list the files you opened most recently, newest first. If a recent file has
been moved or deleted, PDF Pro 9000 tells you it couldn't open it and removes it from the list.

### Where you left off

By default, a document you open again starts at the page you were on when you closed it. You can turn this off in
**Edit > Settings...** with **Reopen documents at the page I left off**.

## Working with tabs

- **Switch documents:** click a tab, or press Ctrl+Tab (next) and Ctrl+Shift+Tab (previous).
- **Close a document:** click the **×** on its tab, middle-click the tab, choose **File > Close tab**, or press Ctrl+W
  or Ctrl+F4.
- Point at a tab to see the file's full path.

A document with unsaved changes shows an asterisk (\*) after its name. When you close it, PDF Pro 9000 asks
**Save changes to "<name>"?** Choose **Yes** to save, **No** to close without saving, or **Cancel** to keep it open.
Closing the app asks the same question for each document with unsaved changes.

## Zooming

| To | Do this |
|----|---------|
| Zoom in or out a step | **View > Zoom in** / **Zoom out**, the magnifier buttons in the status bar, or Ctrl+Plus / Ctrl+Minus (the number pad's plus and minus keys work too) |
| Zoom around the mouse pointer | Hold Ctrl and turn the mouse wheel |
| Show the page at its real size | **View > Actual size** (Ctrl+1) |
| Fit the page width to the window | **View > Fit width** (Ctrl+2) or **Fit width** in the status bar |
| Fit the whole page in the window | **View > Fit page** (Ctrl+0) or **Fit page** in the status bar |
| Choose an exact zoom | Pick a value in the zoom box in the status bar, or type a percentage there and press Enter |

Zoom goes from 10% to 1600%. You can choose how documents are zoomed when they first open in **Edit > Settings...**
(**Zoom when opening a document**).

## Page layout

Under **View**, choose:

- **Single page, scrolling** to see one page across, scrolling down through the document.
- **Two pages, scrolling** to see pages side by side, two at a time.

Your choice applies to every open document and is remembered next time.

## Moving around a document

- **Scroll:** use the scroll bars, the mouse wheel, or the arrow keys, Page Up and Page Down. Hold Shift while turning
  the mouse wheel to scroll sideways.
- **Drag the page:** choose the **Hand** tool on the toolbar (or press H) and drag. With any tool, you can also hold the
  Space bar and drag, or drag with the middle mouse button.
- **Go to a page:** type the page number in the box in the status bar and press Enter, or choose **View > Go to page...**
  (Ctrl+G).
- **First and last page:** **View > First page** (Home) and **View > Last page** (End), or the buttons at each end of
  the page controls in the status bar. The arrow buttons beside the page number go to the previous and next page.
- **Links:** click a link in the document with the **Select** tool. A link to another page goes there. A web or email
  link asks **Open this link?** first, and opens in your browser or email app only if you choose **OK**.

### The navigation pane

The navigation pane beside the pages has three tabs:

- **Pages:** a thumbnail of every page. Click a thumbnail to go to that page. Thumbnails show page labels (such as i,
  ii, iii) when the document has them.
- **Bookmarks:** the document's table of contents. Click a bookmark to go to its page.
- **Comments:** every comment in the document. Click one to go to it.

Show or hide the pane with **View > Navigation pane** (F4) or the pane button at the left of the status bar. Drag the
edge between the pane and the pages to make it wider or narrower.

The Pages and Bookmarks tabs can also change the document. See
[Organizing Pages and Bookmarks](Organizing%20Pages%20and%20Bookmarks.md) and
[Comments and Markup](Comments%20and%20Markup.md).

## Selecting and copying text

1. Choose the **Select** tool on the toolbar (or press V). It's the tool PDF Pro 9000 starts with.
2. Drag across the text you want. Double-click to select a word, or triple-click to select a line.
   **Edit > Select all on page** (Ctrl+A) selects all the text on the page you're viewing.
3. Choose **Edit > Copy** (Ctrl+C).

Scanned pages are pictures of text, so there's nothing to select until you run **Pages > Recognize text (OCR)...**
(see [Creating, Scanning and Text Recognition](Creating%20Scanning%20and%20Text%20Recognition.md)).

## Finding text

1. Choose **Edit > Find...** (Ctrl+F) or the magnifier button on the toolbar. The find bar opens above the pages. If you
   had selected a short piece of text, it's already filled in.
2. Type what you're looking for and press Enter. Every match in the document is highlighted, and the find bar shows
   which result you're on, such as **3 of 12**, or **No results**.
3. Press Enter or F3 for the next result, and Shift+Enter or Shift+F3 for the previous one. The search wraps around
   at the end of the document.
4. Check **Match case** or **Whole words** to narrow the search.
5. Press Esc or click the **×** to close the find bar and clear the highlights.

## Document properties

Choose **File > Properties...** (Ctrl+D) to see the file's location, size, number of pages, PDF version, created and
modified dates, the application and PDF producer that made it, and whether it's password protected or has form fields.

You can also change the **Title**, **Author**, **Subject** and **Keywords**. Choose **Save changes** to apply them to
the open document, then save the file to keep them.

## Saving

- **File > Save** (Ctrl+S) saves the document to its file. A new document that hasn't been saved yet (such as one you
  combined or scanned) asks where to save it.
- **File > Save as...** (Ctrl+Shift+S) saves a copy under a new name or in another folder.

PDF Pro 9000 writes a temporary file first and only replaces your file when the new one is complete, so a save that
fails partway never leaves a damaged file behind.

When a document has a digital signature, PDF Pro 9000 saves your changes in a way that keeps the existing signatures
valid. See [Signing and Digital Signatures](Signing%20and%20Digital%20Signatures.md).

## Undo and redo

Almost every change can be undone, including page changes, comments, form entries, passwords and redactions:

- **Edit > Undo** (Ctrl+Z)
- **Edit > Redo** (Ctrl+Y or Ctrl+Shift+Z)

Undo history lasts until you close the document; saving doesn't clear it. Up to 50 steps are kept. With very large
documents, the oldest steps may be dropped sooner to limit how much memory the history uses, but the most recent change
can always be undone.

## Status bar

The status bar at the bottom of the window shows the page controls on the left, the zoom controls on the right, and a
short message in between, such as a hint for the tool you chose or the result of the last command.
