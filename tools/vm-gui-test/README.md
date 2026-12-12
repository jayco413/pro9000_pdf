# Real-desktop GUI test on VMs (opt-in)

[`vm-gui-test.json`](vm-gui-test.json) runs PDF Pro 9000 on a clean Windows 11 and a clean Ubuntu desktop VM the way
a user gets it (no SDK, no Visual C++ runtime), drives it with real keyboard input through the shared harness
[vm-gui-test](https://github.com/jayco413/jayco413_vm_gui_test), and checks the result. It complements `dotnet test`,
which runs everywhere, including CI.

This test is **opt-in**: CI never runs it, nothing in the build needs a VM, and this repository holds no VM, host,
credential, product key or SSH key. The VMs and their settings belong to the machine that runs the test.

## Setup (once per computer)

Create the test VMs with the harness's
[setup guide](https://github.com/jayco413/jayco413_vm_gui_test/blob/master/docs/setup.md): one elevated host step,
then `vm create windows --iso <Windows 11 ISO>` and `vm create ubuntu`, both without elevation. VM names, folders and
accounts are harness settings; credentials are stored in a password manager, never here.

## Run

```powershell
python -m pip install "vm-gui-test @ git+https://github.com/jayco413/jayco413_vm_gui_test@v0.1.0"
python -m vm_gui_test run tools/vm-gui-test/vm-gui-test.json [--vm windows|ubuntu] [--no-build]
```

The harness publishes the app self-contained for each guest, restores each VM's clean checkpoint, copies in the app,
[`sample.pdf`](sample.pdf) and [`guest/`](guest), and starts the app on the signed-in desktop with the sample. Output
(screenshots, `result.json`) goes to `vm-gui-test-output/<vm>/`.

Checks: the window opens the PDF given on the command line; on Windows, pdfium, Leptonica and Tesseract load from the
packaged app and the toolbar and thumbnails have accessible names; Ctrl+O opens the Open
dialog and Escape closes it, leaving the document in front; nothing unhandled is logged.

## Manual and performance checks

`guest/` holds helpers for checks the config doesn't automate. Run them in the guest after a test run has copied the
app in (`python -m vm_gui_test vm ssh windows "<PowerShell>"`); for anything that shows a window, run it on the
desktop with the harness's `run-on-desktop.ps1`.

| Script | Use |
| --- | --- |
| `load-natives.ps1 -AppDir <app folder>` | Checks that pdfium, Leptonica and Tesseract load (error 126 = a missing dependency). |
| `make-scan.ps1 [-Out <png>]` | Draws a page of text into a 300 dpi PNG with no text layer, for OCR tests. |
| `bench-open.ps1 -AppDir <app folder> -App PdfPro\|Reference -File <pdf> [-Page N] [-ReferenceExe <exe> -ReferenceProcess <names>]` | Cold-opens a file in PDF Pro 9000 or a reference reader and times it. |
| `perf-monitor.ps1 [-ProcessName <names>] [-Label <name>]` | Samples CPU and memory twice a second until `perf.stop` appears next to it; prints peak and average. |

For performance comparisons, install a reference PDF reader in the guest only, never on the host, and restore the
clean checkpoint afterwards (`python -m vm_gui_test vm restore windows`).
