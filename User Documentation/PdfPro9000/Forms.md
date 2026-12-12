# Forms

PDF Pro 9000 fills in PDF forms, and can turn a flat form (one you could only print and fill in by hand) into a
fillable one by finding where the fields belong.

## Filling in a form

1. Choose the **Select** tool (press V). It's the tool PDF Pro 9000 starts with.
2. Click a field and type. Click check boxes and radio buttons to choose them, and pick from dropdowns and lists.
3. Press Tab to move to the next field. Inside a field, the arrow keys, Home, End, Backspace and Delete edit the text,
   and Ctrl+V pastes. Press Esc to leave the field.
4. Save the file (Ctrl+S) to keep what you typed.

Forms that calculate totals or format numbers as you type do so in PDF Pro 9000 too.

While you're typing in a field, single-letter shortcuts such as V and H, and Home, End, Ctrl+C and Ctrl+A, go to the
field instead of the app.

Each finished field entry is a step you can undo. The tab shows an asterisk (\*) as soon as you start typing, so you
know there are unsaved changes.

If a document is digitally signed, filling in its fields keeps the existing signatures valid when you save.

## Finding form fields automatically

For a form with blanks to fill in but no fillable fields:

1. Choose **Forms > Detect form fields...**.
2. PDF Pro 9000 looks for places that expect input: blanks made of underscores, lines with a label just before them or
   a caption under them, empty boxes, and small squares or ☐ characters for check boxes. It skips places that already
   have a field.
3. It tells you what it found, for example **Found 12 places for fields (10 text, 2 check box). Add them?** Choose
   **Yes** to add them.

Each field is named from the text next to it, and the fields are added in reading order (top to bottom, then left to
right), which is also the order Tab moves through them. Review the result, and use **Forms > Edit form fields...** to
rename or remove any field that isn't right. Undo removes all the added fields in one step.

If nothing is found, the message says **No places for fields were found. Use Forms > Add form field to draw them.**

Detection isn't perfect. An empty column in a table, for example, may become a column of fields.

## Adding a form field yourself

1. Choose **Forms > Add form field**, or the **Add a form field** button on the toolbar.
2. Drag a box where the field goes, or click to place one at its usual size.
3. In the **Add form field** dialog, set:
   - **Kind:** **Text**, **Text, several lines**, **Check box**, **Radio button**, **Dropdown** or **List**.
   - **Name:** the field's name. For a radio button, this is the name of its group: radio buttons with the same name
     work together, so choosing one clears the others.
   - **Choices:** for dropdowns and lists, one choice per line. These need at least one choice.
   - **Radio value:** for radio buttons, what choosing this button means, such as `Yes`.
   - **Help text:** optional; shown when someone points at the field.
   - **Required:** marks the field as one that must be filled in.
4. Choose **Add**.

The tool stays chosen so you can add more fields, and it remembers the last kind you used. If a name is already taken,
a number is added to make it unique. A field without a name gets a name from its kind.

## Changing or removing a field

1. Choose **Forms > Edit form fields...**.
2. Pick a field from the list (each shows its name, kind and page) and choose **Edit...**. The view goes to its page.
3. In **Field properties**, change the **Name**, **Help text**, **Choices** (dropdowns and lists), **Required** or
   **Read-only**. To delete the field, check **Remove this field** (for a radio button, **Remove this radio button**).
   Renaming a radio button renames its whole group.
4. Choose **Apply**.

## Flattening a form

To make the filled-in values a permanent part of the pages, use **Comment > Flatten comments and fields...**. This flattens
comments and form fields on the pages you choose, so the fields can no longer be changed. See
[Comments and Markup](Comments%20and%20Markup.md).

## What isn't supported yet

- Adding, detecting and changing fields isn't possible on XFA forms (an older kind of form that only XFA-capable software can change)
  or on digitally signed documents.
- Fields can't be moved or resized on the page after they're added.
- Date and number formats, calculations, and the tab order can't be set for new fields.
- Buttons and signature fields can't be added.
- Form data can't be imported or exported, and there's no command to clear a form.
