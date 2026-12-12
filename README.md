# PDF Pro 9000

[![CI](https://github.com/jayco413/pro9000_pdf/actions/workflows/ci.yml/badge.svg)](https://github.com/jayco413/pro9000_pdf/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

PDF Pro 9000 is a free, open-source desktop app for working with PDF files on Windows and Linux. Read them, fill in
and create forms, comment, edit text and images, organize pages, sign (including certificate-based digital
signatures), protect, redact, compare, recognize text in scans, and print. Everything happens on your own computer.

## Why

Full-featured PDF editors are usually subscription software, and the free ones tend to stop at reading. PDF Pro 9000
aims to cover everyday PDF work — forms, markup, page organization, signing, redaction, OCR — in one open-source app
with no account, no cloud service and no telemetry.

## Features

- **Read and navigate**: tabs, zoom and page layouts, search, copy text, bookmarks, document properties.
- **Comment and mark up**: highlights, notes, text boxes, callouts, stamps, shapes and drawings; flattening.
- **Edit**: change existing text and images, add text and images, headers and footers, watermarks.
- **Pages**: rotate, move, insert, extract, delete, split and combine; page labels; bookmark editing.
- **Forms**: fill in forms (including form JavaScript for formatting and calculations), detect fields automatically,
  add and change fields.
- **Sign**: handwritten or typed signatures, certificate-based digital signatures, and signature validation.
- **Security**: passwords and permissions, search-and-redact and area redaction, removing hidden information.
- **Create and scan**: PDFs from images, a scanner (WIA on Windows, SANE on Linux), the clipboard or blank pages;
  OCR with Tesseract to make scans searchable.
- **Print and export**: scaling, multiple pages per sheet, booklets, duplex; export pages as images or text;
  reduce file size.
- **Compare** two versions of a document.
- **Integration**: optional default PDF app registration, File Explorer / Linux file-manager thumbnails, and a
  browser extension that opens PDFs from Chrome, Edge or Firefox in the app.

The full user guide is in [User Documentation](User%20Documentation/USER_DOCUMENTATION.md).

## Install

### Windows

Download from the [latest release](https://github.com/jayco413/pro9000_pdf/releases/latest):

- `PdfPro9000-<version>-win-x64.zip` — portable, self-contained build (no .NET install needed). Unzip anywhere and
  run `PdfPro9000.exe`. The portable build doesn't register thumbnails, the default-app entry or the browser
  extension's connection.
- `PdfPro9000-<version>-x64.msi` (when attached to the release) — the full install described in
  [Installing and Removing](User%20Documentation/PdfPro9000/Installing%20and%20Removing.md).

Each download has a `.sha256` file to verify it. Requires Windows 10 (19041) or later, x64.

### Linux

Build the `.deb` package from source with `packaging/linux/build-deb.sh` (see below); it installs on Ubuntu 24.04 or
later (amd64).

## Build from source

Requirements: the [.NET 10 SDK](https://dotnet.microsoft.com/download). On Windows, Visual Studio 2022/2026 with the
C++ workload is needed only for the Native AOT parts (Explorer thumbnail handler, browser host) and the MSI.

```powershell
git clone https://github.com/jayco413/pro9000_pdf.git
cd pro9000_pdf
dotnet build PdfPro9000.slnx -c Release -p:Platform=x64
dotnet test PdfPro9000.slnx -c Release -p:Platform=x64
dotnet run --project PdfPro9000 -c Release -p:Platform=x64
```

Packages:

```powershell
# Portable self-contained Windows build (what the release zip contains)
dotnet publish PdfPro9000/PdfPro9000.csproj -c Release -p:Platform=x64 -r win-x64 --self-contained -o publish

# Windows installer (WiX 5); output in PdfPro9000.Installer/bin
dotnet build PdfPro9000.Installer -c Release
```

```bash
# Debian/Ubuntu package (run on Linux or WSL with the .NET SDK and python3)
packaging/linux/build-deb.sh out
```

Browser-extension tests: `cd BrowserExtension && npm test` (Node 20 or later, no packages needed).

End-to-end tests on Windows and Ubuntu test VMs are optional and never needed for `dotnet test` or CI; see
[CONTRIBUTING.md](CONTRIBUTING.md#optional-gui-tests-on-virtual-machines).

## Project layout

| Path | What |
|---|---|
| `PdfPro9000/` | The Avalonia desktop app. |
| `PdfPro9000.Domain/` | Platform-independent models and services. |
| `PdfPro9000.Platform/` | PDF engine (PDFium, PDFsharp), OCR (Tesseract), signing, scanning. |
| `PdfPro9000.ShellExtension/` | Windows File Explorer thumbnail handler (Native AOT). |
| `PdfPro9000.Thumbnailer/` | Linux file-manager thumbnailer. |
| `PdfPro9000.BrowserHost/` + `BrowserExtension/` | Native messaging host and the "Open in PDF Pro 9000" extension. |
| `PdfPro9000.Installer/`, `packaging/linux/` | MSI (WiX 5) and `.deb` packaging. |
| `Tests/` | xUnit tests. |
| `tools/` | Developer tools (Hyper-V test VM scripts, default-app repair). |
| `licenses/` | Third-party licenses and notices shipped with the app. |

## Contributing

Contributions are welcome. See [CONTRIBUTING.md](CONTRIBUTING.md) and the [Code of Conduct](CODE_OF_CONDUCT.md).
Report security issues privately as described in [SECURITY.md](SECURITY.md).

## License

[MIT](LICENSE) © Slade Digital, LLC. PDF Pro 9000 bundles third-party components (PDFium, Tesseract, Leptonica,
PDFsharp, SkiaSharp, Avalonia, the .NET runtime and others) under their own licenses; see
[licenses/THIRD-PARTY-NOTICES.txt](licenses/THIRD-PARTY-NOTICES.txt).

PDF Pro 9000 is an independent project and is not affiliated with or endorsed by any other PDF software vendor.
"PDF" refers to the ISO 32000 file format.
