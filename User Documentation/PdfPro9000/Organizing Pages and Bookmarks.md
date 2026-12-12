# Organizing Pages and Bookmarks

This guide covers changing which pages a document has and in what order, labeling pages, and editing the bookmarks
that act as the document's table of contents.

## Typing page ranges

Many dialogs ask which pages to use. You can type:

- single pages and ranges separated by commas, such as `1-3, 5, 8`
- an open-ended range, such as `8-` for page 8 to the end
- `all`, `odd` or `even`

The dialog shows how many pages the document has and tells you if a range isn't valid.

## Which pages a command uses

Commands such as rotating or inserting a blank page work on:

- the pages selected in the **Pages** tab of the navigation pane, when you've selected more than one, when you're
  working in the thumbnail list, or when you're in **Organize pages**, or otherwise
- the page you're viewing.

To select several thumbnails, hold Ctrl and click each one, or hold Shift and click to select a run of pages.

## Organize pages

Choose **Pages > Organize pages** (Ctrl+Shift+O), or the grid button on the toolbar, to see large thumbnails of every
page filling the window. Choose it again to go back to the normal view. Choosing a tool on the toolbar also goes back.

In this view, double-click a page to go back to the normal view at that page.

## Moving pages

Drag thumbnails in the **Pages** tab or in **Organize pages** to put them in a new order. To move several pages at
once, select them first, then drag any one of them. The pages land before or after the thumbnail you drop them on,
depending on which half of it you drop on.

## Rotating pages

- **Pages > Rotate clockwise** (Ctrl+Shift+Plus) or the rotate button on the toolbar.
- **Pages > Rotate counterclockwise** (Ctrl+Shift+Minus).
- Right-click thumbnails and choose **Rotate clockwise** or **Rotate counterclockwise**.

Each command turns the pages a quarter turn.

## Inserting pages

- **A blank page:** choose **Pages > Insert blank page**, or right-click a thumbnail and choose
  **Insert blank page after**. The new page is the same size as the page you're viewing and goes after the current page
  (or after the last selected page).
- **Pages from another file:** choose **Pages > Insert pages from file...**, or right-click a thumbnail and choose
  **Insert pages from file...**. Pick one or more PDF or image files. Their pages go after the current page (or after
  the last selected page). Each image becomes a page.
- **By dragging:** drag PDF or image files from File Explorer onto the thumbnails. They're inserted where you drop them.

If an inserted PDF needs a password, you're asked for it.

## Extracting pages

Extracting copies pages into a new document and leaves the open document as it is.

1. Choose **Pages > Extract pages...**, enter the pages and choose **Extract**. Or select thumbnails, right-click and
   choose **Extract selected pages...**.
2. The pages open in a new tab named after the original with "(extract)" added. Save it to keep it.

## Deleting pages

- Choose **Pages > Delete pages...**, enter the pages and choose **Delete**.
- Or select thumbnails and press Delete, or right-click and choose **Delete selected pages**. The pages are deleted
  right away; use Undo if you change your mind.

A PDF needs at least one page, so you can't delete every page.

## Splitting a document into several files

1. Choose **Pages > Split document...**.
2. Under **Split**, choose:
   - **Every few pages**, and set **Pages per file**. For example, 1 makes one file per page.
   - **By page ranges**, and type the ranges, one file each, separated by commas. For example `1-3, 4-9, 10-` makes three
     files.
3. Choose **Split**, then choose the folder to save the files in.

The files are named after the document and their pages, such as "Report (pages 1-3).pdf". If a file with that name
already exists, a number is added instead of replacing it. When the split is done, the folder opens.

## Page labels

Page labels are the page numbers a document shows, which can differ from the physical page order. For example, a book's
front matter might be numbered i, ii, iii and the chapters 1, 2, 3. Page labels appear under the thumbnails.

1. Choose **Pages > Page labels...**, or right-click thumbnails and choose **Page labels...**.
2. Fill in the dialog:
   - **Pages:** one run of pages, such as `1-4`. To label another run differently, use the dialog again.
   - **Style:** 1, 2, 3; i, ii, iii; I, II, III; a, b, c; A, B, C; or **None (prefix only)**.
   - **Prefix:** optional text before each number, such as `A-` for A-1, A-2.
   - **Start at:** the number for the first page in the run.
3. Choose **Apply**.

The pages after the run keep their labels.

## Bookmarks

Open the **Bookmarks** tab of the navigation pane to see the document's bookmarks. Click a bookmark to go to its page.

### Adding a bookmark

1. Go to the page the bookmark should point to.
2. Choose **Pages > Add bookmark for this page...**, the **Add bookmark** button under the bookmarks, or press Insert in
   the bookmark list.
3. Type a title (it starts as "Page" and the page number) and choose **OK**.

The new bookmark goes after the selected bookmark, or at the end of the list if none is selected.

### Changing bookmarks

Select a bookmark, then right-click it or use its shortcut:

| Command | Shortcut | What it does |
|---------|----------|--------------|
| **Rename...** | F2 | Changes the bookmark's title. |
| **Go to the page shown now** | | Points the bookmark at the page you're viewing. |
| **Move up** | Alt+Up | Moves it above the bookmark before it. |
| **Move down** | Alt+Down | Moves it below the bookmark after it. |
| **Move inside the bookmark above** | Alt+Right | Makes it a child of the bookmark above it. |
| **Move out one level** | Alt+Left | Moves it out of the bookmark it's inside. |
| **Delete** | Delete | Removes it. If it has bookmarks inside it, you're asked first, and those are removed too. |

### Limits

When you change bookmarks, every bookmark is written again. Each one then opens its page as a whole page (any
specific zoom or position it had is not kept), and bookmarks that did something other than go to a page, such as
opening a website, are dropped.
