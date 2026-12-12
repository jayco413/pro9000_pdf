# Loads each native library the app ships, searching the app folder for its dependencies the way the app does,
# and reports whether Windows could load it (126 = a dependency is missing).
# Usage (in the guest): load-natives.ps1 -AppDir <folder with PdfPro9000.exe>
param([Parameter(Mandatory)][string]$AppDir)
Add-Type -Namespace Native -Name Kernel -MemberDefinition '[DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] public static extern System.IntPtr LoadLibraryExW(string path, System.IntPtr file, uint flags);'
$alteredSearchPath = 0x8
foreach ($dll in 'pdfium.dll', 'leptonica-1.87.0.dll', 'tesseract55.dll') {
    $handle = [Native.Kernel]::LoadLibraryExW((Join-Path $AppDir $dll), [IntPtr]::Zero, $alteredSearchPath)
    $err = [Runtime.InteropServices.Marshal]::GetLastWin32Error()
    "$dll loaded=$($handle -ne [IntPtr]::Zero) error=$err"
}
