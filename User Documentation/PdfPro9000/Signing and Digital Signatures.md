# Signing and Digital Signatures

PDF Pro 9000 offers two kinds of signing:

- **Your signature** (**Protect > Sign...**): places a picture of your handwritten or typed signature on the page, like
  signing a paper copy.
- **A digital ID signature** (**Protect > Sign with a digital ID...**): signs the document with a certificate. Anyone
  can then check that the document hasn't changed since you signed it.

PDF Pro 9000 also checks the digital signatures in documents you open.

## Placing your signature

1. Choose **Protect > Sign...**, or the **Sign** button on the toolbar.
2. Click where your signature goes, or drag to mark the area it should fill.
3. The first time, the **Create signature** window opens:
   - On the **Draw** tab, sign in the box with your mouse, pen or finger. **Clear** starts over.
   - On the **Type** tab, type your name. It's shown in a handwriting-style font. The box starts with your author name
     from **Edit > Settings...**.

   Choose **Save**. Your signature is saved on this computer for next time.
4. The signature is placed with a transparent background. If you clicked, it's 2.5 inches wide (or half the page width,
   if that's smaller). If you dragged, it's fitted inside the area you marked.

After it's placed, the signature is selected and the tool goes back to **Select**:

- Drag the middle of the signature to move it.
- Drag a corner to resize it. It keeps its proportions, so it never looks stretched.
- Press Delete to remove it.

You can select it again later by clicking it with the **Select** tool. It's listed as a stamp in the Comments pane.

### Changing your saved signature

Choose **Protect > Change saved signature...**, draw or type a new one, and choose **Save**. Signatures you already
placed in documents don't change.

## Signing with a digital ID

A digital ID is a certificate with its private key. You might have one from your organization or a certificate
authority, either installed in Windows or as a `.pfx` or `.p12` file.

1. Open the document and go to the page where a visible signature should appear.
2. Choose **Protect > Sign with a digital ID...**.
3. In **Digital ID**, choose one of the IDs installed for your Windows user account. Each shows the holder's name, who
   issued it (or "self-made") and when it expires. Only IDs that are valid today and allowed to sign are listed.
   To use a file instead, choose **A digital ID file (.pfx or .p12)...**; after you choose **Sign**, pick the file and
   enter its password.
4. Optionally fill in **Reason** and **Location**.
5. Leave **Show the signature on this page** checked to add a visible signature box at the bottom right of the page
   you're viewing. Uncheck it to sign without anything showing on the page.
6. Choose **Sign**.
7. Save the file to keep the signature.

A digital ID file you use this way isn't added to your Windows certificate store.

As the dialog says, a digital ID signature shows whether the document changes after signing. Readers trust your
identity only when your certificate comes from an authority they trust.

### Limits

- PDF Pro 9000 can't add a digital ID signature to a document that's already digitally signed, because that would
  break the existing signature. It tells you so instead of signing.
- Signatures don't include a trusted timestamp, and certifying a document (locking which changes are allowed) isn't
  available.
- Smart cards and USB tokens haven't been tested.

## Checking signatures in a document

When you open a digitally signed document, a bar above the pages sums up its signatures, for example:

- **This document is signed, and the signed content is unchanged.**
- **This document is signed. The signed content is unchanged, but at least one signer's identity can't be confirmed.**
- **This document is signed, but at least one signed part was changed after signing.**
- **This document is signed. At least one signature couldn't be checked.**

(With more than one signature, it starts **This document has 2 signatures** and so on.)

Choose **Signature details...** to see, for each signature, who signed and when, the reason if one was given,
whether the signed content has changed, whether the file was added to after signing (for example more signatures,
comments or form entries), and whether the signer's identity is confirmed.

An identity is confirmed when the signer's certificate comes from a certificate authority this computer trusts, is
meant for signing documents (not, for example, a website's certificate), and is valid today. Checking happens entirely
on your computer: PDF Pro 9000 doesn't go online, so it doesn't check whether a certificate has been revoked. Because
signatures don't carry a trusted timestamp, a signature made with a certificate that has since expired shows the
identity as not confirmed, even though it was valid when signed.

### Keeping signatures valid when you make changes

PDF Pro 9000 saves changes to a signed document by adding them to the end of the file, the standard way to keep
signatures valid. Filling in form fields and adding comments such as highlights and notes don't break the signatures.

Some changes rewrite the whole document and do break a signature: text boxes, callouts, clouds and stamps; editing a
text box or changing a comment's style; bookmarks and page labels; document properties; adding or removing a password;
reducing the file size; removing hidden information; and redacting. PDF Pro 9000 asks before making one of these
changes to a signed document. Form fields can't be added to, changed in or removed from a signed document.

Other edits, such as changing pages or their text and images, can also break a signature. When that happens, the bar
above the pages says a signed part was changed after signing. In every case, use Undo before you save to keep the
signature valid.
