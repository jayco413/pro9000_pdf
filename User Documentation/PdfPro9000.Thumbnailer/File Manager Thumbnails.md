# File Manager Thumbnails

When the PDF Pro 9000 package is installed on Linux, file managers show a small picture of the first page of each PDF
file, so you can recognize documents at a glance.

## Turning thumbnails on

There's nothing to turn on. The package installs the thumbnailer and tells file managers about it, so previews appear
the next time a folder with PDF files is opened. It doesn't matter which app opens your PDF files.

It works with file managers that use the standard Linux thumbnailer files. It's tested with **Files** (GNOME, the
Ubuntu default); Nemo and Caja read the same files. KDE's Dolphin reads them only from KDE Frameworks 6 on, so on
older KDE systems, such as Kubuntu 24.04, Dolphin shows KDE's own PDF previews instead, when those are installed. If
another PDF thumbnailer is also installed, such as the one that comes with the Document Viewer, the file manager picks
one of them; either way you see the first page.

Thumbnails show in the file manager's icon views. If you see only icons:

- In **Files**, open **Preferences** and check that **Show Thumbnails** isn't set to **Never**. By default, Files shows
  thumbnails only for files on this computer, not on network shares.
- A file that couldn't be drawn before is remembered and not tried again until it changes. To try every file again,
  delete the `~/.cache/thumbnails` folder.

## What a thumbnail shows

- The first page of the document, turned the way the page is set to be shown.
- Comments on the first page, such as highlights and stamps.
- A white background behind the page.

## When a file has no thumbnail

A file shows a plain icon instead of a thumbnail when:

- it needs a password to open,
- it's damaged or isn't really a PDF,
- it's larger than 256 MB.

Thumbnails never change your files. Opening a folder full of PDFs only reads them.
