# Opening PDFs from the Browser

The **Open in PDF Pro 9000** extension opens PDFs from Chrome, Edge or Firefox in the PDF Pro 9000 app. The browser
downloads the PDF itself, so PDFs behind a sign-in (your bank, a school or work site) work as long as you're signed in
in that browser.

## Adding the extension

Install PDF Pro 9000 first (see [Installing and Removing](../PdfPro9000/Installing%20and%20Removing.md)): the
installer sets up the connection the extension uses, and puts a copy of the extension in
`Program Files\PDF Pro 9000\BrowserExtension` on Windows or `/opt/pdfpro9000/BrowserExtension` on Linux.

The extension isn't in the browsers' add-on stores yet. Until it is:

- **Chrome or Edge:** open `chrome://extensions` (or `edge://extensions`), turn on **Developer mode**, choose
  **Load unpacked**, and pick the `BrowserExtension` folder above.
- **Firefox:** open `about:debugging#/runtime/this-firefox` and choose **Load Temporary Add-on...**. On Linux, pick
  `/opt/pdfpro9000/BrowserExtension.zip`; on Windows, pick `manifest.json` in the `BrowserExtension` folder. Firefox
  removes temporary add-ons when it closes, so this is for trying it out.

Chrome and Edge show a **Warnings** button on the extension's card saying that `background.scripts` requires manifest
version 2 or lower, and Firefox shows a warning about the `key` property. Both are expected: the extension carries
settings for both kinds of browser, and each browser ignores the other's.

On Ubuntu, Firefox is a Snap package. The first time you open a PDF with the extension, Ubuntu asks **Allow Firefox to
start WebExtension backend?** for "Opens PDFs from the browser in PDF Pro 9000". Choose **Allow**. Ubuntu remembers
the answer; as the prompt says, it can be changed later in Ubuntu's privacy settings.

The extension asks to read data on all websites. It needs this to download a PDF with your own sign-in; it only reads
a page when you ask it to open one.

## Opening a PDF

- **The PDF in the current tab:** click the **PDF Pro 9000** button on the browser toolbar (**Open this PDF in PDF Pro
  9000**), or right-click the page and choose **Open in PDF Pro 9000**.
- **A linked PDF:** right-click the link and choose **Open link in PDF Pro 9000**. This item appears on every link,
  because many PDF links don't end in ".pdf"; if the link isn't a PDF, you're told so.

PDF Pro 9000 opens the PDF in a new tab, starting the app first if it isn't running.

A PDF from a website is saved as a copy in a **From browser** folder that only you can open (in your temporary
files on Windows, under `~/.cache/PdfPro9000` on Linux), named after the file the site gave. Choose **File > Save as...** in PDF Pro 9000 to
keep it somewhere else; copies older than seven days are removed automatically. A PDF that is already a file on your
computer (a `file:` address) opens directly, without a copy, when it's shown in the tab. Links to files can't be opened
from a web page.

## Messages

| Message | What it means |
|---------|---------------|
| PDF Pro 9000 isn't installed on this computer, or its connection to the browser is missing. Install or repair PDF Pro 9000, then try again. | The browser can't find the helper the installer sets up. Install PDF Pro 9000, or run its installer again. |
| This page can't be opened in PDF Pro 9000. Open a PDF in the tab, or right-click a link to a PDF. | The tab shows something that isn't a web page or file, such as the browser's own settings. |
| The PDF couldn't be downloaded. Check your connection and try again. | The browser couldn't reach the site. |
| The site refused to send the PDF (error *number*). | The site answered with an error, for example because you need to sign in first. |
| That isn't a PDF file. The site may have sent a web page instead, for example a sign-in page. | What the site sent wasn't a PDF. Open the link in the browser to see what it is. |
| The PDF is too large to open from the browser. Download it and open it from the file. | PDFs over 512 MB aren't sent through the extension. |
| Links to files on this computer can't be opened from a web page. Open the file from PDF Pro 9000 instead. | A web page linked to a file on your computer or on a network share. Web pages can't normally reach those, so the extension doesn't open them for a page. |
| Only files on this computer can be opened directly. | The tab shows a file on another computer (a network share). Copy it to your computer first. |
| The folder for PDFs from the browser isn't safe to use. Remove it and try again: *folder* | On Linux, the folder is a link to somewhere else or other users can open it. Delete the folder named in the message. |
| PDF Pro 9000 couldn't be found. Reinstall it. | The helper is installed but the app isn't where it should be. |
| PDF Pro 9000 stopped before it could open the PDF. Try again. | The helper ended unexpectedly. |

## Limits

- On Linux, the extension works in browsers installed from a .deb package (Google Chrome, Microsoft Edge, Firefox
  from Mozilla's package) and in the Firefox Snap that Ubuntu installs. It doesn't work in the Chromium Snap or in
  Flatpak browsers (from Flathub), which can't start programs outside their sandbox; they show the "isn't installed"
  message. Use one of the browsers above instead.
- The extension must be loaded by hand until it's published in the browsers' stores (see above).
- Chrome's built-in PDF viewer may not show extension items when you right-click inside the PDF; use the toolbar
  button instead.
