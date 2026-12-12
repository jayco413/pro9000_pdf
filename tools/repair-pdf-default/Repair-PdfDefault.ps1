<#
.SYNOPSIS
Checks, and with -Repair fixes, a file type whose default app Windows can no longer save (PDF files by default).

.DESCRIPTION
Newer Windows 11 builds store each file type's default app in a protected registry key named UserChoiceLatest, under
HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\<extension>. If that key's permissions stop
inheriting from its parent, Windows can't save any choice for the file type: choosing a default in Settings or with
"Open with > Always" doesn't stick, the file type keeps opening in Microsoft Edge, and File Explorer keeps retrying
the reset in the background, using a lot of processor time.

Without -Repair the script only reports what it finds and changes nothing; it doesn't need administrator rights.
With -Repair, run from an administrator PowerShell, it backs up the damaged key to a .reg file and deletes it, and
Windows makes a fresh one, usually right away. It changes nothing when the key is healthy. It never
turns off Windows' default-app protection (the UCPD driver) and never writes a default itself: choose the app in
Settings afterward.

Every run names the Windows account it checks: the one signed in to this desktop, which owns File Explorer. When the
script runs as administrator and File Explorer isn't running, it stops rather than check the administrator's own
account by mistake.

Exit codes: 0 nothing to repair, or repaired; 1 the key is damaged and was left as it is (check only, -WhatIf, or a
declined -Confirm); 2 the script couldn't run or the repair failed.

.PARAMETER Extension
The file type to check, with its leading dot. Defaults to .pdf.

.PARAMETER Repair
Back up and delete the damaged key. Needs administrator rights.

.PARAMETER BackupFolder
Where the .reg backup goes. Defaults to %LOCALAPPDATA%\PdfPro9000\RepairBackups of the user running the script.

.EXAMPLE
powershell -ExecutionPolicy Bypass -File .\Repair-PdfDefault.ps1
Checks the .pdf default and changes nothing.

.EXAMPLE
powershell -ExecutionPolicy Bypass -File .\Repair-PdfDefault.ps1 -Repair
From an administrator PowerShell: backs up and deletes a damaged .pdf UserChoiceLatest key.
#>
[CmdletBinding(SupportsShouldProcess = $true)]
param(
    [string]$Extension = '.pdf',

    [switch]$Repair,

    [string]$BackupFolder = (Join-Path $env:LOCALAPPDATA 'PdfPro9000\RepairBackups')
)

Set-StrictMode -Version 2.0
$ErrorActionPreference = 'Stop'

# Loaded here, not on first use, so -WhatIf and -Confirm apply only to the repair and not to the module's own alias
# setup. Windows PowerShell 5.1's Import-Module has no -WhatIf parameter, so both preferences are turned off around it.
$requestedWhatIf = $WhatIfPreference
$requestedConfirm = $ConfirmPreference
$WhatIfPreference = $false
$ConfirmPreference = 'None'
Import-Module CimCmdlets
$WhatIfPreference = $requestedWhatIf
$ConfirmPreference = $requestedConfirm

# The person signed in to this desktop owns the file associations. When the script runs elevated as a different
# administrator account, HKCU would be that account's hive, so the owner of this session's Explorer decides instead.
# Returns $null when no Explorer runs in this session or its owner can't be read. The lookup only reads, so it runs
# even under -WhatIf or -Confirm.
function Get-DesktopUserSid {
    $sessionId = (Get-Process -Id $PID).SessionId
    $explorer = Get-CimInstance -ClassName Win32_Process -Filter "Name = 'explorer.exe' AND SessionId = $sessionId" |
        Select-Object -First 1
    if (-not $explorer) { return $null }
    $owner = Invoke-CimMethod -InputObject $explorer -MethodName GetOwnerSid -WhatIf:$false -Confirm:$false
    if ($owner -and $owner.ReturnValue -eq 0 -and $owner.Sid) { return $owner.Sid }
    return $null
}

function Test-Administrator {
    $principal = New-Object System.Security.Principal.WindowsPrincipal([System.Security.Principal.WindowsIdentity]::GetCurrent())
    return $principal.IsInRole([System.Security.Principal.WindowsBuiltInRole]::Administrator)
}

# Counts the AppDefaults log entries from the last ten minutes in which Windows failed to save this file type's
# default. Reading the log needs no administrator rights; an empty or missing log counts as zero.
function Get-RecentSaveFailureCount([string]$extension) {
    $filter = @{ LogName = 'Microsoft-Windows-Shell-Core/AppDefaults'; StartTime = (Get-Date).AddMinutes(-10) }
    $events = @(Get-WinEvent -FilterHashtable $filter -ErrorAction SilentlyContinue)
    $pattern = 'User choice has been reset to prog id \S+ for ' + [regex]::Escape($extension) + '\b'
    return @($events | Where-Object { $_.Message -match $pattern }).Count
}

# Lets an administrator take ownership of and replace permissions on a key the administrator can't otherwise open.
function Enable-OwnershipPrivileges {
    if (-not ('PdfPro9000Repair.TokenPrivilege' -as [type])) {
        Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;

namespace PdfPro9000Repair
{
    public static class TokenPrivilege
    {
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct TokenPrivileges { public int Count; public long Luid; public int Attributes; }

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool LookupPrivilegeValue(string system, string name, out long luid);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool AdjustTokenPrivileges(IntPtr token, bool disableAll, ref TokenPrivileges state, int length, IntPtr previous, IntPtr returned);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);

        public static bool Enable(string name)
        {
            IntPtr token;
            if (!OpenProcessToken(GetCurrentProcess(), 0x28, out token)) return false;
            try
            {
                var state = new TokenPrivileges { Count = 1, Attributes = 2 };
                if (!LookupPrivilegeValue(null, name, out state.Luid)) return false;
                return AdjustTokenPrivileges(token, false, ref state, 0, IntPtr.Zero, IntPtr.Zero) && Marshal.GetLastWin32Error() == 0;
            }
            finally
            {
                CloseHandle(token);
            }
        }
    }
}
'@
    }
    foreach ($name in 'SeTakeOwnershipPrivilege', 'SeRestorePrivilege', 'SeBackupPrivilege') {
        if (-not [PdfPro9000Repair.TokenPrivilege]::Enable($name)) { throw "Windows didn't grant $name." }
    }
}

# Makes the administrators group the owner of the key and its subkeys, and gives the administrators group and the
# desktop user full control with inheritance turned back on, so the key can be exported and deleted.
function Reset-KeyPermissions([string]$path, [System.Security.Principal.SecurityIdentifier]$userSid) {
    $rights = [System.Security.AccessControl.RegistryRights]
    $check = [Microsoft.Win32.RegistryKeyPermissionCheck]::ReadWriteSubTree
    $administrators = New-Object System.Security.Principal.SecurityIdentifier('S-1-5-32-544')

    $key = [Microsoft.Win32.Registry]::Users.OpenSubKey($path, $check, $rights::TakeOwnership)
    try {
        $owner = New-Object System.Security.AccessControl.RegistrySecurity
        $owner.SetOwner($administrators)
        $key.SetAccessControl($owner)
    }
    finally { $key.Close() }

    $key = [Microsoft.Win32.Registry]::Users.OpenSubKey($path, $check, $rights::ChangePermissions)
    try {
        $access = New-Object System.Security.AccessControl.RegistrySecurity
        $access.SetAccessRuleProtection($false, $false)
        foreach ($sid in $administrators, $userSid) {
            $rule = New-Object System.Security.AccessControl.RegistryAccessRule($sid, 'FullControl', 'ContainerInherit', 'None', 'Allow')
            $access.AddAccessRule($rule)
        }
        $key.SetAccessControl($access)
    }
    finally { $key.Close() }

    $key = [Microsoft.Win32.Registry]::Users.OpenSubKey($path)
    try { $children = $key.GetSubKeyNames() }
    finally { $key.Close() }
    foreach ($child in $children) { Reset-KeyPermissions "$path\$child" $userSid }
}

if ($Extension -notmatch '^\.[A-Za-z0-9_-]+$') {
    Write-Host "'$Extension' isn't a file type. Give it with its leading dot, for example .pdf."
    exit 2
}

try {
    $userSid = Get-DesktopUserSid
    if (-not $userSid) {
        if (Test-Administrator) {
            Write-Host "File Explorer isn't running on this desktop, so the script can't tell whose settings to check. Start File Explorer and run the script again."
            exit 2
        }
        $userSid = [System.Security.Principal.WindowsIdentity]::GetCurrent().User.Value
    }
    $account = try { (New-Object System.Security.Principal.SecurityIdentifier($userSid)).Translate([System.Security.Principal.NTAccount]).Value } catch { $userSid }
    Write-Host "Checking the $Extension default for the Windows account $account."
    $fileExts = "$userSid\Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\$Extension"
    $latest = "$fileExts\UserChoiceLatest"

    $parent = [Microsoft.Win32.Registry]::Users.OpenSubKey($fileExts)
    if (-not $parent) {
        Write-Host "Windows has no settings for $Extension files for this user, so there's nothing to repair."
        exit 0
    }
    try { $hasLatest = $parent.GetSubKeyNames() -contains 'UserChoiceLatest' }
    finally { $parent.Close() }

    $failures = Get-RecentSaveFailureCount $Extension
    if (-not $hasLatest) {
        Write-Host "$Extension has no UserChoiceLatest key, so this repair doesn't apply."
        if ($failures -gt 0) { Write-Host "Windows failed to save the $Extension default $failures times in the last 10 minutes; see the README for other causes." }
        exit 0
    }

    $broken = $false
    try {
        $key = [Microsoft.Win32.Registry]::Users.OpenSubKey($latest, [Microsoft.Win32.RegistryKeyPermissionCheck]::Default, [System.Security.AccessControl.RegistryRights]::ReadPermissions)
        try { $broken = $key.GetAccessControl().AreAccessRulesProtected }
        finally { $key.Close() }
    }
    catch [System.Security.SecurityException], [System.UnauthorizedAccessException] {
        $broken = $true
    }

    if (-not $broken) {
        Write-Host "The $Extension UserChoiceLatest key looks healthy (its permissions come from its parent), so there's nothing to repair."
        if ($failures -gt 0) { Write-Host "Windows failed to save the $Extension default $failures times in the last 10 minutes; see the README for other causes." }
        exit 0
    }

    Write-Host "The $Extension UserChoiceLatest key is damaged: its permissions no longer come from its parent, so Windows can't save a default for $Extension files."
    Write-Host "Windows failed to save the $Extension default $failures times in the last 10 minutes."
    if (-not $Repair) {
        Write-Host 'To fix it, run this script again from an administrator PowerShell with -Repair.'
        exit 1
    }
    if (-not (Test-Administrator)) {
        Write-Host 'The repair needs administrator rights. Open PowerShell with "Run as administrator" and run the script again with -Repair.'
        exit 2
    }
    if (-not $PSCmdlet.ShouldProcess("HKEY_USERS\$latest", 'Back up and delete')) {
        Write-Host 'Nothing was changed; the key is still damaged.'
        exit 1
    }

    Enable-OwnershipPrivileges
    Reset-KeyPermissions $latest (New-Object System.Security.Principal.SecurityIdentifier($userSid))

    New-Item -ItemType Directory -Path $BackupFolder -Force -WhatIf:$false -Confirm:$false | Out-Null
    $backup = Join-Path $BackupFolder ("UserChoiceLatest{0}-{1}.reg" -f $Extension, (Get-Date -Format 'yyyyMMdd-HHmmss'))
    & reg.exe export "HKU\$latest" $backup /y | Out-Null
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path $backup)) { throw "The backup to $backup failed, so the key was left in place." }
    Write-Host "Backed up the damaged key to $backup"

    [Microsoft.Win32.Registry]::Users.DeleteSubKeyTree($latest)
    Write-Host "Deleted the damaged key. Windows makes a fresh one, usually right away."
    Write-Host "Now choose the app in Settings > Apps > Default apps (search for $Extension)."
    exit 0
}
catch {
    Write-Host "The repair couldn't run: $($_.Exception.Message)"
    exit 2
}
