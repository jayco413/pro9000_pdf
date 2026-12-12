# Security, Passwords and Redaction

The **Protect** menu helps you control who can open a document and remove information that shouldn't be shared.

## Protecting a document with a password

1. Choose **Protect > Protect with password...**.
2. Enter the **Password to open** and type it again in **Type it again**.
3. Optionally enter a **Password to change permissions**, and choose what people may do without it:
   **Allow printing**, **Allow copying text and images** and **Allow editing**. Limits need this password: without
   it, anyone who can open the file could lift them, so PDF Pro 9000 asks for one.
4. Choose **Protect**.
5. Save the file to keep the password.

Anyone opening the PDF will then need the password. Keep it somewhere safe: it can't be recovered. The document is
encrypted with AES-256.

## Removing a password

Open the document with its password, then choose **Protect > Remove password**. Save the file to keep the change. If the
document isn't password protected, PDF Pro 9000 says so.

## Opening protected files

See [Opening, Viewing and Navigating](Opening%20Viewing%20and%20Navigating.md#password-protected-files).

## Redacting: permanently removing content

Redaction removes text, pictures and drawings from a document for good, and puts a black box where they were. It's for
content that must not be shared, such as personal details. Unlike drawing a black rectangle on top, the content under a
redaction is actually erased from the file, so it can't be copied, searched or recovered from the saved file.

Redaction happens in two steps: first you mark what to remove, then you apply the marks.

### Marking areas by hand

1. Choose **Protect > Mark for redaction**, or the **Mark areas for redaction** button on the toolbar.
2. Drag over each area to remove. Each mark is shown on the page. You can mark areas on as many pages as you like.

To take back a mark, choose **Mark areas for redaction** if it isn't already on, then click the mark without
dragging. This works for marks made by search too.

### Finding and marking text

1. Choose **Protect > Find and mark for redaction...**.
2. Enter **Words or phrases** to find, one per line, and check any kinds of information to find:
   **Email addresses**, **Phone numbers**, **Social Security numbers** and **Credit card numbers**. Credit card numbers
   are checked with the checksum every card number has, which rules out most other long numbers.
3. Choose **Match case** or **Whole words only** (checked to start) as needed.
4. Choose **Mark**. The status bar says how many places on how many pages were marked.

Scanned pages need **Pages > Recognize text (OCR)...** before their text can be found.

### Applying the marks

1. Check the marks on each page.
2. Choose **Apply redactions** on the toolbar (it appears once there are marks), or **Protect > Apply redactions...**.
3. The confirmation says how many areas on how many pages will be removed. Choose **OK**.
4. Save the file to keep the redactions.

When the redactions are applied:

- Text under a mark is removed, and the rest of the text on the page stays as it was, still searchable.
- The parts of pictures under a mark are blacked out, and drawings inside a mark are removed.
- Comments over a mark are deleted, and form fields over a mark are deleted along with what was typed in them.
- A black box is drawn over each marked area.
- The whole file is rewritten, so no earlier version of the content stays inside it. If the document is signed, its
  signatures stop being valid, and the confirmation says so first.

On some pages the content can't be removed piece by piece safely, for example when a drawing, text drawn as shapes, or
an embedded form crosses the edge of a mark. PDF Pro 9000 then turns the whole page into an image
with the marked areas blacked out, and the status bar tells you how many pages that happened to. Text on those pages
can no longer be selected or searched; run **Pages > Recognize text (OCR)...** to make them searchable again.

You can undo applied redactions until you close the document. Once you save and close it, the removed content is gone.

### Limits

- Marks aren't saved with the file and are cleared when you close the document.
- Marks you make by hand must be dragged; a click on a mark removes it instead.

## Removing hidden information

A PDF can carry information readers don't normally see. To remove it:

1. Choose **Protect > Remove hidden information...**.
2. Choose what to take out:
   - **Document properties and metadata (author, title, dates)** (checked to start)
   - **Scripts and automatic actions** (checked to start)
   - **Attached files** (checked to start)
   - **Comments and markup (form fields and links stay)** (not checked to start)
   - **Data other programs saved for themselves** (checked to start)
3. Choose **Remove**. The status bar lists what was removed, or says there was nothing of those kinds to remove.
4. Save the file to keep the changes.

Undo brings the information back until you close the document.

## Files with a permissions password

If a file has a password that controls permissions (separate from the password to open it), PDF Pro 9000 doesn't ask
for it. Some changes that rewrite the whole document, such as **Reduce file size**, may then fail with a message that
the document couldn't be changed.
