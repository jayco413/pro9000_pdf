# Repairing a PDF default that won't stick

`Repair-PdfDefault.ps1` fixes a Windows problem that stops *any* app, PDF Pro 9000 included, from becoming the
default for PDF files. It was found and fixed on a Windows 11 Pro 26H2 PC (build 26300) on 2026-12-11.

## Symptoms

- You choose PDF Pro 9000 for **.pdf** in **Settings > Apps > Default apps** (or with **Open with > Always**), and
  PDFs still open in Microsoft Edge. Doing it again doesn't help.
- File Explorer uses a lot of processor time (about one and a half cores) with nothing open.
- In Event Viewer, **Applications and Services Logs > Microsoft > Windows > Shell-Core > AppDefaults** fills with
  `User choice has been reset to prog id MSEdgePDF for .pdf` and `SetDefault-Error: 0X80070005`, with
  `process=C:\Windows\explorer.exe`, many times a second.

## Cause

Newer Windows 11 builds keep each file type's default in a protected key named `UserChoiceLatest`, under
`HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.pdf`. In the failing case, that key's permissions
had stopped inheriting from its parent. Windows itself could no longer write it, so every save failed with "access
denied" (0x80070005), and Explorer kept retrying a reset to Edge.

These don't fix it (all were tried):

- Setting the default again, in Settings or with **Open with**.
- Restarting File Explorer: the retry loop starts again right away.
- Turning off the User Choice Protection Driver (UCPD) and restarting Windows: the block is the key's own permissions,
  not the driver.

PDF Pro 9000's installer and app never write this key; the app only reads which app is the default. What damaged
it wasn't found.

## Fix

The installer puts this script and README in `C:\Program Files\PDF Pro 9000\Tools` (the README as
`Repair-PdfDefault README.md`); run the commands below from that folder. File Explorer must be running: the script
checks the settings of the account signed in to the desktop, which owns Explorer, even when PowerShell runs as a
different administrator account. Every run names the account it checks.

1. Check, without administrator rights (this changes nothing):

   ```powershell
   powershell -ExecutionPolicy Bypass -File .\Repair-PdfDefault.ps1
   ```

   It reports either that the key looks healthy, or that it's damaged (exit code 1).

2. If it's damaged, open PowerShell with **Run as administrator** from your own Windows account and run:

   ```powershell
   powershell -ExecutionPolicy Bypass -File .\Repair-PdfDefault.ps1 -Repair
   ```

   It takes ownership of the damaged key, saves a backup to
   `%LOCALAPPDATA%\PdfPro9000\RepairBackups\UserChoiceLatest.pdf-<date>-<time>.reg`, and deletes the key. Windows
   makes a fresh one at once (pointing at Edge), and the Explorer loop stops. Add `-WhatIf` to see what it would do
   without changing anything.

   Run as administrator without File Explorer running, it stops (exit code 2) rather than check the administrator's
   own account by mistake.

3. Choose PDF Pro 9000 again: **Help > Make PDF Pro 9000 the default PDF app...**, or **Settings > Apps > Default
   apps > PDF Pro 9000 > .pdf**. This time it sticks.

The script only acts on a key whose permissions no longer inherit from its parent; on a healthy key it changes
nothing. It never turns off UCPD and never writes a default itself. `-Extension .html` (or another type) checks a
different file type.

Exit codes: 0 nothing to repair, or repaired; 1 damaged and left as it is (check only, `-WhatIf`, or a declined
`-Confirm`); 2 the script couldn't run or the repair failed (including "needs administrator rights" and "File
Explorer isn't running").

## If the script says the key is healthy

The `AppDefaults` log above still shows what Windows is refusing. Other known causes: a Group Policy default
associations file (`HKLM\SOFTWARE\Policies\Microsoft\Windows\System\DefaultAssociationsConfiguration`), or a
third-party "tune-up" tool that resets associations.

## Background

The `UserChoiceLatest` key, the `HashVersion` value that switches Windows to it, and UCPD are undocumented by
Microsoft. These notes came from:

- [UserChoiceLatest: Microsoft's new protection for file type associations](https://kolbi.cz/blog/2025/04/20/userchoicelatest-microsofts-new-protection-for-file-type-associations/)
  (the author of SetUserFTA)
- [UCPD.sys: UserChoice Protection Driver, part 2](https://kolbi.cz/blog/2025/07/15/ucpd-sys-userchoice-protection-driver-part-2/)
- [Directory Opus forum: PDFs open in Edge (UserChoiceLatest)](https://resource.dopus.com/t/directory-opus-opens-pdf-files-in-microsoft-edge-instead-of-default-pdf-viewer/53414?page=2)
