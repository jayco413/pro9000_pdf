# Handoff: where PDF Pro 9000 stands

Written 2026-12-10 when work moved to another computer; updated 2026-12-11 after the PR #1 review fixes. Read
`AGENTS.md`, `CONTRIBUTING.md` and `Project Specific Guidelines/` first; they still apply (American English
everywhere, one class per file, 0 warnings).

## Branch and state

- Branch `feature/initial-pdf-pro-9000`, pushed to `origin` (github.com/jayco413/pro9000_pdf, private).
- Builds with 0 warnings: `dotnet build PdfPro9000.slnx -p:Platform=x64`.
- 485 tests pass on Windows: `dotnet test PdfPro9000.slnx -p:Platform=x64` (343 Domain, 142 Platform), plus 14 extension
  tests: `npm test` in `BrowserExtension` (Node 20+, no packages). On Linux (WSL Ubuntu 24.04) 343 Domain and 136
  Platform tests pass (OCR needs libgif7). Every public member has XML docs, and the build enforces it.
- Pull request: https://github.com/jayco413/pro9000_pdf/pull/1 (to `develop`), **not merged**. Three independent
  reviewer agents (security/engine, editing/app, distribution/docs) posted Code Review 001-032. All 32 are now
  **Closed** by the reviewers after verification (026 closed as an accepted rejection, to revisit
  `optional_host_permissions` after real-browser tests). Fixes: `316317b`, `f92e24c`, `58fa880`, `c27822d`,
  `29d3c2d` (XML docs), `d391cf4` (second round), `286dc1f` (Combine, Flatten label; reviewed), `8931c90` (030), `e2e5579` (doc follow-ups; reviewed), `9176f0c` (031), `a54f846` (032). The merge is held only for the user's manual checks below.

## Checked on test VMs (2026-12-11)

- Windows 11 test VM: the MSI installs silently (exit 0) and upgrades in place (one installed entry);
  program, Start menu shortcut, ProgID, RegisteredApplications, thumbnail handler and the `licenses` folder are in
  place; the installed app opened the IRS 1040 form on the desktop with no errors.
- Ubuntu 24.04.5 desktop test VM: `apt-get install` of the `.deb` works, every native library
  resolves, the app opened the 1040 form on the GNOME desktop, and OCR (Pages > Recognize text) of an image-only
  page gave 936 words of selectable text. Avalonia falls back to software rendering there (no GPU in the VM).
- Same Ubuntu VM, Linux items closed (2026-12-11, `feature/close-linux-items`): GNOME Files shows first-page
  thumbnails from `pdfpro9000-thumbnailer` (strace of Nautilus showed it running, inside GNOME's bwrap sandbox, in
  place of evince-thumbnailer). The extension, loaded from the installed package, opened a PDF link and the toolbar
  button's PDF in the app from Google Chrome 159 (.deb) and from the Firefox 155 Snap (after Ubuntu's "Allow Firefox
  to start WebExtension backend?" prompt). The Chromium 159 Snap and Flatpak Firefox 162 can't start the host and show
  the "isn't installed" message. On this VM the full solution builds with 0 warnings and all 493 tests pass. The VM's
  desktop was switched to X11 (`WaylandEnable=false` in `/etc/gdm3/custom.conf`) so xdotool can drive it; Chrome,
  Chromium, Flatpak Firefox and the .NET 10 SDK are installed there.

## The .pdf default wouldn't stick on the user's PC (2026-12-11), fixed

After the MSI was installed on the user's PC (Windows 11 Pro 26H2, build 26300), choosing PDF Pro 9000 as the .pdf
default never stuck, and PDFs kept opening in Edge. The cause was in Windows, not PDF Pro 9000:
`HKCU\...\FileExts\.pdf\UserChoiceLatest` (the protected key newer Windows 11 builds use for defaults, switched on by
`HashVersion=1` under `HKLM\...\SystemProtectedUserData\<SID>\AnyoneRead\AppDefaults`) had permissions that no longer
inherited from its parent. Every save failed with 0x80070005, and Explorer looped resetting .pdf to Edge at about 1.5
CPU cores (Event Viewer, `Shell-Core/AppDefaults`). Restarting Explorer, and turning off UCPD and restarting Windows,
didn't help; UCPD was turned back on afterward. Taking ownership of the key, backing it up and deleting it fixed it:
Windows made a fresh key, the loop stopped, and the user's choice stuck.

`tools/repair-pdf-default/Repair-PdfDefault.ps1` repeats that fix (check without admin; `-Repair` as admin), and its
README has the symptoms, cause and sources. The MSI installs both to `C:\Program Files\PDF Pro 9000\Tools`. The user
docs point to it from "Settings and Default App". The script was checked against a made-up file type with a
deliberately broken key, elevated on a real desktop (user's PC) and over SSH on the test VM.

## Manual checks still to do

- In the Windows test VM (`tools/vm-gui-test`; install the MSI there first): set as default app, check Explorer
  thumbnails.
- Windows: load the extension unpacked in Chrome, Edge and Firefox with the host installed; open a PDF from a page and
  a link. In Firefox, check that the app stays open after the host exits (the host now starts it outside the
  browser's job). (Linux was checked on the Ubuntu VM; see above.)
- In the app: typed signature placement and resize handles, IRS 1040 calculations, printing on a real printer, a real
  scan, Edit text and images on a few real files, the new "this document is signed" prompts.

## Follow-ups noticed while writing the user docs

Fixed: Combine uses unsaved changes of open files; "Flatten comments and fields..."; a click with the redaction tool
removes a pending mark; Change style starts from the comment's current style; Settings has "Added text color"; the
`--page` docs and `StartupRequest` comment say it applies to each file. Still open:

- Deleting pages from the thumbnails doesn't ask first (it can be undone with Ctrl+Z), so it was left as is.

## What's built

- **Engine** (`PdfPro9000.Platform`): PDFium 161.0.8206, **V8 build** (`bblanchon.PDFiumV8.*`) so form JavaScript runs
  (calculations, number formats). XFA is compiled in, which is why the form-fill interface is version 2. Tesseract OCR
  5.5 with English data; the build copies the VC++ runtime (`vcruntime140.dll`, `vcruntime140_1.dll`,
  `msvcp140.dll`) from Visual Studio's redistributable folder because a clean Windows doesn't have it (proven in the
  VM: Tesseract fails with error 126 without them).
- **App** (`PdfPro9000`): Avalonia 12.2.1 (ported from WPF; the WPF version is in git history at `65239eb`). Font
  Awesome 6 Free icons, Dancing Script for typed signatures. Signatures and images are stamp annotations: click to
  select, drag a corner to resize (keeps proportions), drag the middle to move.
- **Explorer thumbnails** (`PdfPro9000.ShellExtension`, Native AOT): uses the smaller non-JavaScript PDFium build.
- Default-app prompt opens `ms-settings:defaultapps?registeredAppMachine=PDF Pro 9000` (no hash hacks).

## Verified by hand

- IRS W-9 (`fw9.pdf`): typing, Tab between fields, checkboxes, unsaved marker, Undo.
- Drawn signature: draw, save, place with transparent background.
- Clean Windows 11 VM: app starts, opens the W-9 and the 304 MB, 483-page scanned book, OCR recognized all 32 words on
  a scanned page and search highlights them in place.

Not yet verified: typed signature placement and the resize handles in the running app (unit tests cover the engine
side), IRS 1040 calculations in the app, printing (including the new print options).

## Agreed next work, in order

The user chose these gaps from a feature-gap analysis against commercial PDF editors (kept in the repository history, removed from the tree when the project went public) and asked for them in this order:

1. ~~Form JavaScript (#4)~~ done in `ae66530`.
2. ~~Print options (#11)~~ done: scaling (fit, actual size, shrink oversized, custom %), 1/2/4/6/9/16 pages per
   sheet, booklet, two-sided, grayscale. `PrintLayoutPlanner` (Domain) plans the sides; Windows draws each placement
   straight from the open document (streaming, no copy); CUPS gets a PDF from `PdfPrintImposer` (PDFium XObjects, whose
   space is the page as displayed) unless every page simply fits its own sheet. Not yet checked on a real printer.
3. ~~Bookmark editing and page labels (#12)~~ done: add, rename, retarget, delete, move, indent and outdent bookmarks
   (context menu, Insert/F2/Delete/Alt+arrows, Organize menu); Page labels dialog applies a style, prefix and start
   number to a run of pages. `OutlineEditor`, `PageLabelPlanner` and `PageLabelFormatter` (Domain); PDFsharp writes
   them (`PdfStructureEditor`); thumbnails show labels read with `FPDF_GetPageLabel`. Rewriting bookmarks makes every
   destination "whole page" and drops non-page actions.
4. ~~More comment types and restyling (#6)~~ done: text box, callout, cloud and rubber stamps (Approved, Not approved,
   Draft, Final, Confidential, For comment), and Change style (color, width, opacity; text color and size) in the
   Comments pane. Written by `PdfCommentWriter` (PDFsharp) as standard FreeText, Polygon (cloud border) and Stamp
   annotations with appearance streams from `CommentAppearance` (Domain) that name their Helvetica font, because
   PDFium can't write those. Built-in kinds are restyled by changing their keys and dropping /AP so PDFium redraws
   them.
5. ~~Reduce file size (#7)~~ done: Organize > Reduce file size, three levels (100/150/200 ppi). `PdfSizeReducer`
   (PDFsharp + SkiaSharp) follows q/Q/cm/Do through pages and forms (`ImageUsageScanner`, Domain) to find the
   largest size each image is drawn, scales 8-bit gray/RGB JPEG and Flate images (with soft masks) down to the target
   and saves them as JPEG, merges identical images, compresses unfiltered streams, and drops unused objects. Files
   with an owner (permissions) password can't be changed by PDFsharp without that password, as with other whole-file
   edits. Not done: object streams, font subsetting, images only used in annotation appearances, CMYK/indexed/JPX.
6. ~~Better redaction (#10)~~ done. `PdfRedactor` removes only what is under the marks: characters are taken out of
   their text objects and the rest rebuilt in place (checked on a scratch page; per-character placement when spacing
   or kerning would drift), image pixels are blacked out, shapes inside marks are dropped, comments over marks are
   deleted, and black boxes are drawn. It falls back to the old page-image method when a mark touches a form XObject
   (possibly shared), a masked/1-bit image, a shading, a drawing that crosses its edge (hairline rules and page
   backgrounds excepted, `RedactionGeometry.PathCanStay`), or text that can't be rebuilt exactly. Redaction runs on
   a copy of the whole file that is saved in full (`PdfRedactor.ApplyToFileAsync`), so no earlier revision keeps the
   content; form fields under a mark lose their values and are dropped from the form (`PdfFormPruner`). Real files: 36 of 39
   kept their text with every other character in place. Protect > Find and mark for redaction (terms, email, phone,
   SSN, Luhn-checked card numbers; `RedactionFinder`). Protect > Remove hidden information (`PdfSanitizer`:
   properties/XMP, scripts and automatic actions, attachments, comments, private data). PDFsharp writes a minimal XMP
   packet (producer and dates) on save.
7. ~~Compare files (#9)~~ done: File > Compare with another file. `DocumentComparer` (Domain) runs a word-level Myers
   diff (`SequenceDiff`, page by page past 3000 edits) and matches pages by shared words; `PdfComparer` also renders
   matching pages at 72 dpi and reports areas that look different where the text is the same (`PixelDiff`). The result
   opens as a copy of the newer file with one comment per difference (green highlight added, yellow changed with the
   old words, red note deleted, blue rectangle for looks), so the Comments pane is the list of changes. Self-compare of
   13 real files found no false differences. Not done: a side-by-side view and a printable report.
8. ~~Certificate digital signatures (#8)~~ done. Validation: `PdfSignatureVerifier` reads signatures through PDFium
   and checks them with `SignedCms` (detached PKCS #7/CAdES and the old SHA-1 form) and `X509Chain` (system trust,
   no revocation check, so nothing goes online); a bar above the pages of a signed document gives the headline, with
   details. Real files: U.S. Courts PDFs verify as intact and trusted; one rewritten-after-signing file is caught.
   Signed documents now save incrementally (`FPDF_INCREMENTAL`), so filling forms or commenting keeps signatures valid.
   Signing: Protect > Sign with a digital ID (`PdfCertificateSigner` through PDFsharp's `DigitalSignatureHandler`
   with our `CmsDigitalSigner`: SHA-256, signing time, whole chain), from the user's certificate store or a
   .pfx/.p12, visible box at the bottom right of the current page or invisible. Not done: timestamps (TSA would be
   an external call needing live verification), revocation/LTV, adding a second signature (PDFsharp rewrites the
   file, so signed documents are refused), certifying (DocMDP), smart-card testing. The visible box's text is a
   picture (SkiaSharp) so PDFsharp needs no font resolver.
9. ~~Scanner input (#14)~~ done. File > Create PDF from scanner: pick the scanner, quality (dpi) and color, then
   scan page after page; the pages open as a new document. Windows uses WIA 2.0 late-bound on its own STA thread
   (`WiaScanner`); Linux runs SANE's `scanimage` (`SaneScanner`, needs sane-utils). A probe listed this PC's 2 WIA
   scanners; no page was scanned yet (manual check pending). Not done: feeder/duplex options, preview and crop,
   automatic OCR after scanning (Recognize text works on the result), TWAIN-only devices, macOS.
10. ~~Form field authoring with automatic field detection (#5)~~ done. New Forms menu: Detect form fields (blanks of
    underscores, lines with a label just before them or a caption under a short line, empty boxes, small squares and
    ☐ characters; named from the label; reading order; asks before adding), Add form field (a tool: drag or click,
    then kind, name, choices, radio value, help text, required), Edit form fields (pick one, then rename, help text,
    required, read-only, choices, or remove). Fields are written with PDFsharp (`PdfFormFieldWriter`) with our own
    check box and radio appearances and `NeedAppearances`; PDFium fills them (tested typing and checking). Refused for
    XFA forms and signed documents. Real-file probe over 111 PDFs: 62 got no fields; table rules, header/footer
    rules and far-away labels are filtered out; an empty table column still becomes fields (arguably right).
    Not done: moving/resizing fields on the page, field formats (date, number), calculation order, tab-order editing,
    buttons, signature fields, form data import/export (FDF/XFDF), Clear form.
11. ~~Edit text and images in place (#1)~~ first version done. Edit > Edit text and images (also a toolbar tool):
    editable lines of text and images on the current page and its neighbors are outlined; click to select, drag to
    move, drag a corner to resize, double-click to change the text (dialog) or pick another picture, Delete to
    remove. `PdfContentEditor` works on PDFium page objects and rewrites the page content. Text objects on one
    baseline are joined into a line (`TextLineGrouper`). A line keeps its font when the font has every new letter
    (glyph check) and a freshly parsed copy of the page reads back the new text; otherwise it uses the closest
    standard font (Arial for other scripts), and letters no font can show are refused with the line left as it was.
    Real-file probe: 483 line edits over 119 PDFs, 428 kept their font, 481 read back after save and reopen, 2
    refused. Not done: paragraph reflow (a longer line just runs on), editing inside form XObjects, rotated-text
    grouping, choosing font/size/color while editing, inline (on-page) typing, adding paragraphs.

Windows installer: `PdfPro9000.Installer` (WiX 5, kept at 5 because later releases add commercial maintenance-fee
terms) builds `PdfPro9000.msi` with `dotnet build PdfPro9000.Installer -c Release`; the solution doesn't build it by
default because it publishes the app self-contained and the thumbnail handler with Native AOT first (a few minutes,
57 MB MSI). Per-machine install to Program Files, Start menu shortcut, the `PdfPro9000.Document` ProgID and
RegisteredApplications entry that Help > Make default looks for, and the thumbnail handler (registered on the
ProgID, so Explorer uses it for PDFs that PDF Pro 9000 opens). Native AOT needs `vswhere` on the PATH; the project adds
it for its publish step. Installed silently on the clean Windows 11 test VM on 2026-12-11 (from `d088ea1`): exit
code 0, everything registered, and the installed app opened a PDF with no errors. It's unsigned: a downloaded copy gets a SmartScreen
warning, and the elevation prompt says "Unknown publisher".

Browser extension: `BrowserExtension/` (Manifest V3, one source for Chrome, Edge and Firefox 128+) adds a toolbar
button and "Open in PDF Pro 9000" / "Open link in PDF Pro 9000" menu items. It downloads the PDF itself (so the
person's sign-in cookies apply) and sends it in Base64 chunks to the native messaging host `com.pdfpro9000.open`
(`PdfPro9000.BrowserHost`, Native AOT console exe; logic in `Domain/Services/BrowserHostSession`), which saves it under
%TEMP%\PdfPro9000\From browser (kept 7 days; `~/.cache/PdfPro9000/From browser`, mode 0700, on Linux), checks the
%PDF- header, and starts the app with it. On Windows it starts the app outside the browser's job
(`CREATE_BREAKAWAY_FROM_JOB`, falling back to a shell start), with no inherited handles. file: URLs from the tab are
passed as paths; file: links and remote (UNC) paths are refused. The manifest's `key` pins the
unpacked Chrome/Edge ID to `aigpphdnalihgcbljkhahkcpbooalhob` (the private key was discarded; a store listing gets a new
ID, which must be added to `Manifests/com.pdfpro9000.open.json`); the Firefox ID is `open@pdfpro9000`. The installer
registers the host for Chrome, Edge and Firefox (HKLM) and installs the extension folder for Load unpacked. The Linux
package registers it too and adds `/opt/pdfpro9000/BrowserExtension.zip`, because Snap Firefox's file picker passes
only the picked file into the sandbox: loading `manifest.json` from the folder there gave "Loading failed for the
module" and no menu items. Real-browser tests on Linux passed (see "Checked on test VMs"). Not done: store publishing,
a real-browser test on Windows.

User documentation: `User Documentation/` (index, one folder per
endpoint: app, browser host, shell extension, Linux thumbnailer). Update the matching file with every user-visible
change.

Linux: the app builds with 0 warnings on Ubuntu (WSL) and the tests run there too. The Platform tests pick their
target by OS (Windows adds the Explorer thumbnail tests; elsewhere they target plain net10.0). Results on the Ubuntu
VM (2026-12-11): 356 Domain and 137 Platform tests pass. In WSL, the OCR test fails without libgif7. OCR needs the system library libgif.so.7 (Ubuntu/Debian package `libgif7`);
without it OCR reports which library is missing. Added text in non-Latin scripts embeds the first installed Unicode
font with every letter (Arial on Windows; Liberation Sans, DejaVu Sans, Noto Sans or FreeSans on Linux). To repeat:
clone into WSL or the VM and run `dotnet test` for each test project with `-p:Platform=x64`.

Linux thumbnails: `PdfPro9000.Thumbnailer` (`pdfpro9000-thumbnailer -s SIZE IN OUT`) renders page 1 with PDFium
(the same non-JavaScript build as the Explorer handler) and writes a PNG with `Domain/Services/PngEncoder`. The .deb
publishes it trimmed and self-contained under `/usr/lib/pdfpro9000/thumbnailer` with
`/usr/share/thumbnailers/pdfpro9000.thumbnailer`, because GNOME runs thumbnailers in a bwrap sandbox that binds `/usr`
but not `/opt`. Exit codes: 0 written, 1 not drawable (not a PDF, password, over 256 MB), 2 bad arguments or I/O
error. To test it by hand from SSH, run it under Nautilus's AppArmor profile (`aa-exec -p nautilus -- ...`):
Ubuntu's userns restriction makes bwrap fail for unconfined processes, which is why GNOME thumbnailing looks broken
from a plain SSH shell.

Linux package: `packaging/linux/build-deb.sh [out]` (run on Linux or WSL with the .NET SDK and python3) builds
`pdfpro9000_<version>_amd64.deb`: the self-contained app in /opt/pdfpro9000, `/usr/bin/pdfpro9000`, a desktop entry
for application/pdf, the icon, the browser host (self-contained single file, since Native AOT needs clang) with
manifests for Chrome, Chromium, Edge and Firefox, the extension folder and BrowserExtension.zip, the thumbnailer
(above), plus a copyright file, changelog and md5sums. Depends was taken from the bundled libraries (readelf NEEDED
plus dpkg -S on Ubuntu 24.04; `apt-get -s install` resolves it), including libgif7 for OCR, ICU and OpenSSL. Installed with apt on the Ubuntu VM. Browsers:
.deb Chrome and the Firefox Snap reach the host; the Chromium Snap and Flatpak browsers can't (their sandboxes don't
run host programs; Flatpak would need xdg-native-messaging-proxy or `flatpak-spawn --host`, neither of which this
package sets up).

The implementation plan lives outside the repo
in the original developer's agent workspace (outside the repository) and is current through the review
fixes.

## Performance against a commercial PDF reader

Measured in the test VM (4 cores, 8 GB), cold open, every process of each app summed. See
the benchmark notes in the repository history (`docs/research/benchmark-2026-12-10.md`, removed from the tree when the project went public) for the numbers. Known improvement to make: PDF Pro 9000 reads the whole file
into memory (`FPDF_LoadMemDocument64`), so the 304 MB book costs about 780 MB. Loading through
`FPDF_LoadCustomDocument` with a file stream would cut that sharply.

## Test VM

Test VMs are optional and never needed for `dotnet test` or CI. Build one from a blank ISO with the VM setup scripts
(see `tools/vm-gui-test/README.md` and the shared vm-gui-test harness); VM names, folders, addresses and accounts are configuration, and credentials are
kept outside the repository.
