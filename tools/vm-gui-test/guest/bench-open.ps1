# Opens a file in one app (PDF Pro 9000 or a reference PDF reader installed in the guest for comparison), optionally
# at a page, times how long until its window shows the file, lets it settle, and saves a screenshot. Closes both apps
# first so every run starts cold. Run it on the desktop (the harness's run-on-desktop.ps1); take screenshots from the
# host (vm-gui-test's hv-shot.ps1).
param(
    [ValidateSet('PdfPro', 'Reference')][string]$App,
    [string]$File,
    [int]$Page = 0,
    [int]$Settle = 20,
    [Parameter(Mandatory)][string]$AppDir,
    # The reference reader's executable, its process names (the first is the one whose window is watched), and a
    # regular expression for its own window titles that do not show a document yet (start or home screens).
    [string]$ReferenceExe = '',
    [string[]]$ReferenceProcess = @(),
    [string]$ReferenceIdleTitle = '^Home'
)
if ($App -eq 'Reference' -and (-not $ReferenceExe -or $ReferenceProcess.Count -eq 0)) {
    throw 'For -App Reference, pass -ReferenceExe and -ReferenceProcess.'
}
foreach ($name in @('PdfPro9000') + $ReferenceProcess) { Get-Process $name -ErrorAction SilentlyContinue | Stop-Process -Force }
Start-Sleep -Seconds 2
$leaf = Split-Path $File -Leaf
if ($App -eq 'PdfPro') {
    $exe = Join-Path $AppDir 'PdfPro9000.exe'
    $arguments = if ($Page -gt 0) { "--page $Page `"$File`"" } else { "`"$File`"" }
    $processName = 'PdfPro9000'
}
else {
    $exe = $ReferenceExe
    # The standard PDF open-parameters form, which most Windows PDF readers accept.
    $arguments = if ($Page -gt 0) { "/A `"page=$Page`" `"$File`"" } else { "`"$File`"" }
    $processName = $ReferenceProcess[0]
}
$watch = [Diagnostics.Stopwatch]::StartNew()
Start-Process $exe -ArgumentList $arguments | Out-Null
$shown = $null
while ($watch.Elapsed.TotalSeconds -lt 90) {
    # PDF Pro 9000 titles its window with the file name; other readers may use the document's own title, so for the
    # reference reader take its first titled window that isn't an idle start screen.
    $p = Get-Process $processName -ErrorAction SilentlyContinue | Where-Object {
        if ($App -eq 'PdfPro') { $_.MainWindowTitle -like "*$leaf*" } else { $_.MainWindowTitle -and $_.MainWindowTitle -notmatch $ReferenceIdleTitle }
    } | Select-Object -First 1
    if ($p) { $shown = $watch.Elapsed.TotalSeconds; break }
    Start-Sleep -Milliseconds 100
}
"[$App] windowWithFileSeconds=$(if ($shown) { [math]::Round($shown, 2) } else { 'never' }) title=$(if ($p) { $p.MainWindowTitle })"
Start-Sleep -Seconds $Settle
