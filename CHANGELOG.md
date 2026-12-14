# Changelog

All notable changes to this project are documented in this file.
The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Changed

- The opt-in VM tests now use the shared [vm-gui-test](https://github.com/jayco413/jayco413_vm_gui_test) harness:
  `tools/test-vm` (VM build scripts and guest helpers) is replaced by `tools/vm-gui-test`, a config that builds the app,
  runs it on a clean Windows 11 and Ubuntu VM with real input, and checks it; the PDF-specific guest helpers moved
  there too.

### Fixed

- On Windows, PDF files opened by PDF Pro 9000 now show the PDF document icon in File Explorer instead of the app
  icon. The installer now installs `DocumentIcon.ico` and registers it as the icon for PDF files.

## [0.1.0] - 2026-12-12

First public release.

### Added

- Avalonia desktop app for Windows and Linux: reading, comments and markup, text and image editing, page
  organization, page labels and bookmarks, forms (filling, form JavaScript, field detection and authoring),
  handwritten and certificate-based signing with validation, passwords, redaction and sanitizing, PDF creation from
  images, scanners and the clipboard, Tesseract OCR, printing (scaling, pages per sheet, booklets, duplex), export,
  file-size reduction and document comparison.
- Windows File Explorer thumbnail handler and Linux file-manager thumbnailer.
- "Open in PDF Pro 9000" browser extension for Chrome, Edge and Firefox with its native messaging host.
- WiX 5 MSI installer and Debian/Ubuntu package.
- Open-source packaging: MIT license, contributing guide, security policy, code of conduct, CI, and a release workflow
  that publishes a self-contained win-x64 zip.

### Changed

- New blue app, document and extension icons.

[Unreleased]: https://github.com/jayco413/pro9000_pdf/compare/v0.1.0...HEAD
[0.1.0]: https://github.com/jayco413/pro9000_pdf/releases/tag/v0.1.0
