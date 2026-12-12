# Comments and Markup

Comments let you mark up a document without changing its original content: highlight or strike out text, leave notes,
add text boxes and callouts, stamp a page, or draw on it. Comments are saved in the PDF in the standard way, so other
PDF apps show them too.

Each comment records an author. PDF Pro 9000 uses the **Author name for comments** in **Edit > Settings...**, which
starts as your computer user name.

## Choosing a comment tool

Every comment tool is on the **Comment** menu and on the toolbar. When you choose a tool, the status bar tells you how
to use it. A tool stays chosen until you pick another one; click its toolbar button again, or press V, to go back to
the **Select** tool.

| Tool | How to use it | Color |
|------|---------------|-------|
| **Highlight text** | Drag across the text. | **Highlight color** setting (yellow to start) |
| **Underline text** | Drag across the text. | **Shape and line color** setting |
| **Strike out text** | Drag across the text. | **Shape and line color** setting |
| **Add note** | Click where the note goes, then type the note and choose **OK**. | Yellow |
| **Add text box** | Click where the text box goes, or drag to size it. Type the text and choose **OK**. | Text in the **Added text color**, border in the **Shape and line color** |
| **Add callout** | Drag from what the callout points at to where its text goes. Type the text and choose **OK**. | Text in the **Added text color**, border in the **Shape and line color** |
| **Add stamp** | Click where the stamp goes, or drag to size it. Pick the stamp and choose **Add**. | Set by the stamp |
| **Draw** | Draw freehand on the page. Each stroke becomes a drawing. | **Drawing color** setting |
| **Rectangle**, **Ellipse** | Drag on the page to draw the shape. | **Shape and line color** setting |
| **Line**, **Arrow** | Drag from where it starts to where it ends. | **Shape and line color** setting |
| **Cloud** | Drag around what needs attention. | **Shape and line color** setting |

The colors and the text size for text boxes and callouts come from **Edit > Settings...**. See
[Settings and Default App](Settings%20and%20Default%20App.md).

The highlight, underline and strike-out tools only work on text you can select. On a scanned page, run
**Pages > Recognize text (OCR)...** first.

### Stamps

The **Add stamp** dialog offers these stamps: **APPROVED**, **NOT APPROVED**, **DRAFT**, **FINAL**, **CONFIDENTIAL** and
**FOR COMMENT**. Click to place a stamp at its standard size, or drag to make it the size you want.

After you place a stamp, you can move and resize it with the **Select** tool: click it, then drag the middle to move it
or drag a corner to resize it. Stamps keep their proportions when you resize them.

## The Comments pane

Open the navigation pane (**View > Navigation pane**, F4) and choose the **Comments** tab to see every comment in the
document. Each entry shows the kind of comment, its author and its text.

- **Go to a comment:** click it in the list. The page scrolls to it and the comment is selected.
- **Change a comment's text:** double-click it in the list, or right-click it and choose **Edit comment...**. You can
  also double-click the comment on the page with the **Select** tool. For a text box or callout, the new text appears on
  the page.
- **Change its look:** right-click it and choose **Change style...** (see below).
- **Delete it:** select it in the list and press Delete, or right-click it and choose **Delete**. You can also click it on
  the page with the **Select** tool and press Delete.

Selecting a comment on the page also selects it in the list.

## Changing a comment's style

Right-click a comment in the Comments pane and choose **Change style...**. The options depend on the kind of comment:

- **Most comments:** **Color** (red, blue, green, orange, yellow, purple or black), **Line width** (0 to 20 points) and
  **Opacity** (10 to 100 percent). Line width doesn't change highlights, underlines, strike-outs or notes.
- **Text boxes and callouts:** **Border color**, **Border width (0 for none)**, **Opacity**, **Text color** and
  **Text size** (4 to 72 points).

The dialog starts from the comment's current style. If its color isn't one of the listed colors, it's offered as
**Current color**, so you can change only the width or opacity and keep the color. Choose **Apply**.

Stamps, signatures and images keep their look. To change one, delete it and add another.

## Flattening comments

Flattening turns comments, markup and form fields into ordinary page content. They then look the same in every app and
can no longer be edited, moved or deleted as comments.

1. Choose **Comment > Flatten comments and fields...**.
2. Enter the pages to flatten (for example `1-3, 5` or `all`) and choose **Flatten**.

Flattening also flattens form fields on those pages, so they can no longer be filled in. You can undo it until you close
the document.

## What isn't supported yet

- Only stamps, signatures and images can be moved or resized after you place them. To move another comment, delete it
  and add it again.
- Replies to comments, and choosing a comment's color as you add it, aren't available. Change the color afterward with
  **Change style...**, or change the default colors in **Edit > Settings...**.
