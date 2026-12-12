# Settings and Default App

This guide covers your preferences, making PDF Pro 9000 the app that opens your PDF files, and the **Help** menu.

## Settings

Choose **Edit > Settings...**, change what you like, and choose **Save**. Settings apply right away to every open
document and are remembered for next time.

| Setting | What it does |
|---------|--------------|
| **Theme** | **Use the system setting** (the default) follows Windows' light or dark mode. **Light** or **Dark** always uses that look. |
| **Zoom when opening a document** | **Fit width** (the default), **Fit page** or **Actual size**. |
| **Reopen documents at the page I left off** | When checked (the default), a document you open again starts at the page you were last on. |
| **Author name for comments** | The name recorded on comments you add. It starts as your computer user name, and goes back to it if you leave the box empty. It's also suggested when you type your signature. |
| **Highlight color** | Yellow (the default), green, blue, pink or orange, for **Highlight text**. |
| **Drawing color** | Blue (the default), black, red or green, for **Draw**. |
| **Shape and line color** | Blue, black, red (the default) or green, for underlines, strike-outs, rectangles, ellipses, lines, arrows, clouds, and the borders of text boxes and callouts. |
| **Added text color** | Black (the default), blue, red or green, for **Add text**, text boxes and callouts. |
| **Added text size (points)** | 4 to 96 (12 to start), for **Add text**, text boxes and callouts. |

If a color was set some other way (for example in the settings file) and isn't one of the listed colors, it's
shown as **Current color** and kept when you save.

These choices are also kept between sessions without visiting Settings:

- **View > Single page, scrolling** or **Two pages, scrolling**.
- Whether the navigation pane is shown (**View > Navigation pane**).
- The list of recent files.

## Making PDF Pro 9000 your default PDF app

On Windows, when PDF Pro 9000 has been installed, you can make it the app that opens PDF files when you double-click
them. Windows asks you to confirm this yourself; apps can't make themselves the default.

1. Choose **Help > Make PDF Pro 9000 the default PDF app...**, or **Make default...** on the start page.
2. Windows Settings opens at PDF Pro 9000's default apps page. Click **Set default**.

The first time you start PDF Pro 9000 after installing it, it asks once, **Open PDF files with PDF Pro 9000?** Choose
**Yes** to open Windows Settings at the same page.

Until PDF Pro 9000 is your default PDF app, the start page shows **Open PDFs with PDF Pro 9000** with a
**Make default...** button. **Edit > Settings...** also tells you whether PDF Pro 9000 or another app opens your PDF
files.

These options only appear when PDF Pro 9000 was installed with its installer, which registers it with Windows.

### If PDF files keep opening in Microsoft Edge

On some Windows 11 PCs, the setting Windows uses to remember the PDF app gets damaged, and then *no* app can become
the default: you choose PDF Pro 9000, and PDFs still open in Edge, however many times you set it. File Explorer may
also use a lot of processor time in the background. Restarting File Explorer or Windows doesn't fix it.

PDF Pro 9000 installs a script that checks for this and repairs it, in
`C:\Program Files\PDF Pro 9000\Tools`. File Explorer must be running.

1. Open **PowerShell** from the Start menu and run this to check. It changes nothing:

   ```powershell
   powershell -ExecutionPolicy Bypass -File "C:\Program Files\PDF Pro 9000\Tools\Repair-PdfDefault.ps1"
   ```

   It names the Windows account it checked and says whether the setting looks healthy or is damaged.

2. If it says the setting is damaged, open PowerShell with **Run as administrator** (right-click **PowerShell** in
   the Start menu) and run:

   ```powershell
   powershell -ExecutionPolicy Bypass -File "C:\Program Files\PDF Pro 9000\Tools\Repair-PdfDefault.ps1" -Repair
   ```

   It saves a backup of the damaged setting in your `AppData\Local\PdfPro9000\RepairBackups` folder and removes
   it, and Windows makes a new one.

3. Choose **Help > Make PDF Pro 9000 the default PDF app...** again. This time it stays.

`Repair-PdfDefault README.md`, in the same folder, explains the symptoms and the cause.

When PDF Pro 9000 is your default PDF app, File Explorer also shows previews of the first page of your PDF files. See
[Explorer Thumbnails](../PdfPro9000.ShellExtension/Explorer%20Thumbnails.md).

## Opening files from other programs

PDF Pro 9000 runs as a single window. If it's already running when you open a PDF from File Explorer or another
program, the file opens as a new tab in that window, and the window comes to the front.

Programs and scripts can start PDF Pro 9000 with these options after the file names:

| Option | What it does |
|--------|--------------|
| `--page N` or `--page=N` | Opens each file at page N (or its last page, if it's shorter). |
| `/A page=N` | The same, in the standard PDF open-parameters form that other PDF readers accept too. |
| `--print` or `/p` | Opens the **Print** dialog for each file. |

For example: `PdfPro9000.exe "C:\Reports\Report.pdf" --page 5`

## The Help menu

- **Make PDF Pro 9000 the default PDF app...** (see above).
- **Send feedback...** opens the PDF Pro 9000 feedback page in your web browser.
- **About PDF Pro 9000** shows the version number, PDF Pro 9000's own license (MIT), and the open-source components
  it's built with, with their licenses. The full license texts are in the `licenses` folder where PDF Pro 9000 is
  installed (`C:\Program Files\PDF Pro 9000\licenses` on Windows, `/opt/pdfpro9000/licenses` on Linux).
