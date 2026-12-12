<#
.SYNOPSIS
    Fails when tracked files contain machine-specific values (absolute user/workspace paths, drive-letter
    paths, private hostnames or IP addresses, personal identifiers), so the repository keeps working when
    cloned on another computer.

.DESCRIPTION
    Runs `git grep` over tracked text files. Exceptions go in `.portability-allow` at the repository root:
    one git pathspec per line (for example `:(exclude)docs/history/*`) or a line `pattern:<regex>` to drop
    hits; the regex is matched against the whole `path:line:text` hit, so anchor it to a file to keep the
    exception narrow (for example `pattern:^AGENTS\.md:\d+:.*Shared Guidelines`). Lines starting with # are
    comments. 10.x.x.x addresses are not checked because they collide with version numbers (10.0.19041.0).
#>
[CmdletBinding()]
param(
    [string] $RepositoryRoot = (git rev-parse --show-toplevel)
)

$ErrorActionPreference = 'Stop'
Set-Location $RepositoryRoot

$patterns = @(
    '(?i)\b[a-z]:[\\/]+(users|codexworkspace|virtualmachines|source[\\/]+repos)\b',
    '(?i)codexworkspace',
    '(?i)\b[d-z]:[\\/]+[a-z0-9_]',
    '(?i)[a-z0-9-]+\.(home\.arpa|mshome\.net|local\.lan)\b',
    '\b192\.168\.\d{1,3}\.\d{1,3}\b',
    '\b172\.(1[6-9]|2\d|3[01])\.\d{1,3}\.\d{1,3}\b',
    '(?i)\b[a-z]:[\\/]+users[\\/]+[a-z0-9._-]+'
)

# Maintainer-specific patterns (own user name, domains, employer) are deliberately NOT in this public file.
# Supply them via the PORTABILITY_EXTRA_PATTERNS environment variable / Actions variable (one regex per line)
# or a git-ignored .portability-patterns.local file (one regex per line, # comments allowed).
$extra = @()
if ($env:PORTABILITY_EXTRA_PATTERNS) { $extra += $env:PORTABILITY_EXTRA_PATTERNS -split "`r?`n" }
if (Test-Path .portability-patterns.local) { $extra += Get-Content .portability-patterns.local }
$patterns += $extra | ForEach-Object { $_.Trim() } | Where-Object { $_ -and -not $_.StartsWith('#') }

$pathspecs = @('.', ':(exclude)tools/Test-Portability.ps1', ':(exclude).portability-allow', ':(exclude).portability-patterns.local')
$dropPatterns = @()
if (Test-Path .portability-allow) {
    foreach ($line in Get-Content .portability-allow) {
        $trimmed = $line.Trim()
        if (-not $trimmed -or $trimmed.StartsWith('#')) { continue }
        if ($trimmed.StartsWith('pattern:')) { $dropPatterns += $trimmed.Substring(8) } else { $pathspecs += $trimmed }
    }
}

$grepArgs = @('grep', '-I', '-n', '-P')
foreach ($p in $patterns) { $grepArgs += @('-e', $p) }
$grepArgs += '--'
$grepArgs += $pathspecs

$output = @(& git @grepArgs)
# git grep exits 0 with matches, 1 with none; anything else is an error (bad pathspec, no PCRE) and must not pass.
if ($LASTEXITCODE -gt 1) { throw "git grep failed with exit code $LASTEXITCODE; the portability check did not run." }
$hits = $output | Where-Object {
    $hit = $_
    -not ($dropPatterns | Where-Object { $hit -match $_ })
}

if ($hits.Count -gt 0) {
    Write-Host "Machine-specific values found (make them relative/configurable, or list a justified exception in .portability-allow):"
    $hits | ForEach-Object { Write-Host "  $_" }
    exit 1
}
Write-Host 'Portability check passed: no machine-specific paths, hosts or identifiers in tracked files.'
exit 0
