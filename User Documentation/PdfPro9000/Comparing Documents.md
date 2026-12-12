# Comparing Documents

**Compare with another file** finds what changed between two versions of a PDF: words added, changed or deleted, and
areas that look different even though their text is the same.

## Comparing two files

1. Open one of the two versions.
2. Choose **File > Compare with another file...** and pick the other PDF.
3. In the **Compare files** dialog, under **This document is the**, choose **Older version** or **Newer version**.
4. Choose **Compare**.

If the other file needs a password, you're asked for it. The open document is compared as it is now, including any
unsaved changes.

If nothing differs, the status bar says **No differences found: the text and the look of every page match.**

## Reading the results

The results open in a new tab named "Comparison of" followed by the newer file's name. It's a copy of the newer
version with a comment on each difference:

| Mark | Meaning |
|------|---------|
| Green highlight | Words that were added. The comment says **Added:** and the new words. |
| Yellow highlight | Words that were changed. The comment says what they changed from and to. |
| Red note | Words that were deleted. The note says **Deleted:** and the old words. |
| Blue rectangle | An area that looks different although its text matches, such as a changed picture or layout. |

A page that's new or entirely different, a page whose size or orientation changed, and a page where much of it looks
different are marked as a whole, with a comment saying so.

The status bar sums up how many differences were found of each kind. To go through them, open the **Comments** tab in
the navigation pane: each difference is one comment, with **Compare** as its author. Click a comment to go to it.

The comparison document is new and unsaved. Save it if you want to keep it, or close it without saving. Neither
original file is changed.

## What isn't supported yet

- There's no side-by-side view of the two versions.
- There's no printable report of the differences; you can print the comparison document itself.
