# Samples CPU and memory of every process with one of the given names (summed, so multi-process apps
# count in full) twice a second until <Dir>\perf.stop appears. Writes <Dir>\perf-<Label>.csv and prints a summary.
# CPU is a percentage of the whole machine (all cores).
param([string[]]$ProcessName = @('PdfPro9000'), [string]$Label = 'run', [int]$IntervalMs = 500, [string]$Dir = $PSScriptRoot)
$csv = Join-Path $Dir "perf-$Label.csv"
$stop = Join-Path $Dir 'perf.stop'
Remove-Item $stop -ErrorAction SilentlyContinue
$cores = [Environment]::ProcessorCount
$rows = New-Object System.Collections.Generic.List[object]
$lastCpu = @{}
$lastTime = $null
while (-not (Test-Path $stop)) {
    $now = Get-Date
    $procs = @(Get-Process -Name $ProcessName -ErrorAction SilentlyContinue)
    $cpuSeconds = 0.0
    $seen = @{}
    foreach ($p in $procs) {
        try { $total = $p.TotalProcessorTime.TotalSeconds } catch { continue }
        if ($lastCpu.ContainsKey($p.Id)) { $cpuSeconds += $total - $lastCpu[$p.Id] }
        $seen[$p.Id] = $total
    }
    $cpu = 0
    if ($lastTime) { $cpu = 100 * $cpuSeconds / ($now - $lastTime).TotalSeconds / $cores }
    $lastCpu = $seen
    $lastTime = $now
    if ($procs.Count -gt 0) {
        $rows.Add([pscustomobject]@{
            Time = $now.ToString('HH:mm:ss.f')
            Processes = $procs.Count
            CpuPercent = [math]::Round([math]::Max(0, $cpu), 1)
            WorkingSetMB = [math]::Round(($procs | Measure-Object WorkingSet64 -Sum).Sum / 1MB)
            PrivateMB = [math]::Round(($procs | Measure-Object PrivateMemorySize64 -Sum).Sum / 1MB)
            Threads = ($procs | ForEach-Object { $_.Threads.Count } | Measure-Object -Sum).Sum
        })
    }
    Start-Sleep -Milliseconds $IntervalMs
}
$rows | Export-Csv $csv -NoTypeInformation
if ($rows.Count -gt 1) {
    $busy = $rows | Select-Object -Skip 1
    $cpu = $busy | Measure-Object CpuPercent -Average -Maximum
    $ws = $rows | Measure-Object WorkingSetMB -Average -Maximum
    $priv = $rows | Measure-Object PrivateMB -Maximum
    $cpuSecondsUsed = [math]::Round(($busy | Measure-Object CpuPercent -Sum).Sum / 100 * $cores * $IntervalMs / 1000, 1)
    "[$Label] seconds=$([math]::Round($rows.Count * $IntervalMs / 1000)) processesMax=$(($rows | Measure-Object Processes -Maximum).Maximum) cpuAvg=$([math]::Round($cpu.Average,1))% cpuPeak=$($cpu.Maximum)% cpuSecondsUsed=$cpuSecondsUsed memAvgMB=$([math]::Round($ws.Average)) memPeakMB=$($ws.Maximum) privatePeakMB=$($priv.Maximum) memEndMB=$($rows[-1].WorkingSetMB) threadsEnd=$($rows[-1].Threads)"
}
else { "[$Label] no samples" }
