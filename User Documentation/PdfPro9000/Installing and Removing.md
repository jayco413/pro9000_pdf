# Installing and Removing

PDF Pro 9000 comes as one installer file: `PdfPro9000-<version>-x64.msi` for Windows, and
`pdfpro9000_<version>_amd64.deb` for Ubuntu 24.04 or later (64-bit). Each includes the app's own runtime and PDF
engine. Windows installers and a portable zip are on the project's
[Releases page](https://github.com/jayco413/pro9000_pdf/releases); the Linux package is built from the source code
(see the README).

## Portable version for Windows

`PdfPro9000-<version>-win-x64.zip` needs no installation: unzip it anywhere and run `PdfPro9000.exe`. It doesn't add
a Start menu entry, register itself as a PDF app, add File Explorer previews or set up the browser extension's
connection; use the installer for those. To remove it, delete the folder.

## Installing on Windows

1. Double-click the `.msi` file. The installer has no pages to go through: Windows asks for permission, because the
   app is installed for everyone who uses the computer, and then a progress bar shows until it is done.
2. Start PDF Pro 9000 from the Start menu.

The installer:

- puts the app in `Program Files\PDF Pro 9000`,
- adds **PDF Pro 9000** to the Start menu,
- registers PDF Pro 9000 with Windows as an app that can open PDF files, so you can choose it as your default PDF app
  (see [Settings and Default App](Settings%20and%20Default%20App.md)); it doesn't take over PDF files by itself,
- adds first-page previews of PDF files in File Explorer, shown once PDF Pro 9000 is your default PDF app,
- sets up the connection the **Open in PDF Pro 9000** browser extension uses (see
  [Opening PDFs from the Browser](../PdfPro9000.BrowserHost/Opening%20PDFs%20from%20the%20Browser.md)).

## Installing on Linux

1. Open a terminal in the folder with the package and run `sudo apt install ./pdfpro9000_<version>_amd64.deb`. This
   also installs the few system libraries PDF Pro 9000 needs, such as the image libraries used by text recognition.
2. Start **PDF Pro 9000** from your applications menu, or run `pdfpro9000`.

The package puts the app in `/opt/pdfpro9000`, offers it for PDF files (choose it in your file manager's **Open With**
list, or set it as the default there), adds first-page previews of PDF files in file managers (see
[File Manager Thumbnails](../PdfPro9000.Thumbnailer/File%20Manager%20Thumbnails.md)), and sets up the connection the
browser extension uses for Chrome, Chromium, Edge and Firefox. Scanning uses `sane-utils`, which apt installs along with the package unless your system is set to
skip recommended packages.

To remove it, run `sudo apt remove pdfpro9000`.

## Updating on Windows

Run the installer for the newer version. It replaces the older one and keeps your settings. An older installer won't
run over a newer version; it says **A newer version of PDF Pro 9000 is already installed.**

## Removing on Windows

Open Windows **Settings > Apps > Installed apps**, find **PDF Pro 9000**, and choose **Uninstall**. This removes the
app, its Start menu entry, its registration with Windows and the browser connection. Your PDF files aren't touched.
