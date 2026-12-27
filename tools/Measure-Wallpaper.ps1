[CmdletBinding()]
param([ValidateRange(1, 3600)][int]$Seconds = 60, [switch]$Gpu, [string]$Csv)

$ErrorActionPreference = 'Stop'
if (-not ('Sakura.Monitor' -as [type])) {
    Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
namespace Sakura {
    public static class Monitor {
        [DllImport("user32.dll", CharSet=CharSet.Unicode)]
        static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)]
        static extern IntPtr GetProp(IntPtr window, string name);
        [DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(IntPtr window, out int processId);

        public static int Frames(int processId) {
            IntPtr parent = IntPtr.Zero;
            while ((parent = FindWindowEx(IntPtr.Zero, parent, null, null)) != IntPtr.Zero) {
                IntPtr window = IntPtr.Zero;
                while ((window = FindWindowEx(parent, window, "MoonlitSakuraWindow", null)) != IntPtr.Zero) {
                    int owner;
                    GetWindowThreadProcessId(window, out owner);
                    if (owner != processId) continue;
                    int count = (int)GetProp(window, "Sakura.PresentedFrames");
                    if (count != 0) return count;
                }
            }
            return 0;
        }
    }
}
"@
}

$desktop = Get-Process -Name Sakura | Where-Object { [Sakura.Monitor]::Frames($_.Id) -ne 0 }
if (-not $desktop) { throw 'No running desktop wallpaper with frame counters found.' }

function Get-EngineTime {
    if (!$Gpu) { return }
    $engines = Get-CimInstance Win32_PerfRawData_GPUPerformanceCounters_GPUEngine -Filter "Name LIKE 'pid_$($desktop.Id)_%'"
    # WQL treats underscores as wildcards. Confirm the whole PID before sampling.
    $engines | Where-Object Name -Like "pid_$($desktop.Id)_*_engtype_3D" | Sort-Object Name
}
$previous = @(Get-EngineTime)
if ($Gpu -and !$previous.Count) { throw "No 3D engine counter for PID $($desktop.Id)." }
$desktop.Refresh()
$start = $last = [Sakura.Monitor]::Frames($desktop.Id)
$cpu = $lastCpu = $desktop.TotalProcessorTime.TotalSeconds
$clock = [Diagnostics.Stopwatch]::StartNew()
$lastTime = 0
$logical = [Environment]::ProcessorCount
$samples = for ($i = 1; $i -le $Seconds; $i++) {
    $delay = [Math]::Max(1, [int]($i * 1000 - $clock.Elapsed.TotalMilliseconds))
    Start-Sleep -Milliseconds $delay
    $desktop.Refresh()
    $end = [Sakura.Monitor]::Frames($desktop.Id)
    # Explorer can briefly reorder child windows during enumeration.
    for ($retry = 0; $end -eq 0 -and $retry -lt 5; $retry++) {
        Start-Sleep -Milliseconds 10
        $end = [Sakura.Monitor]::Frames($desktop.Id)
    }
    $now = $clock.Elapsed.TotalSeconds
    $ticks = $desktop.TotalProcessorTime.TotalSeconds
    if ([Math]::Sign($end) -ne [Math]::Sign($start) -or [Math]::Abs($end) -lt [Math]::Abs($last)) {
        throw 'Session, renderer or output layout changed.'
    }
    $usage = $null
    if ($Gpu) {
        $current = @(Get-EngineTime)
        # Use the busiest 3D engine for this PID. Engine times overlap.
        foreach ($engine in $current) {
            $prev = $previous | Where-Object Name -eq $engine.Name
            if (!$prev -or $engine.Timestamp_Sys100NS -le $prev.Timestamp_Sys100NS) { continue }
            $busy = 100.0 * ($engine.RunningTime - $prev.RunningTime) / ($engine.Timestamp_Sys100NS - $prev.Timestamp_Sys100NS)
            if ($null -eq $usage -or $busy -gt $usage) { $usage = $busy }
        }
        $previous = $current
    }
    $mem = Get-CimInstance Win32_PerfRawData_PerfProc_Process -Filter "IDProcess=$($desktop.Id)"
    [pscustomobject]@{
        Seconds = $now
        FPS = [Math]::Abs($end - $last) / ($now - $lastTime)
        CPU = 100 * ($ticks - $lastCpu) / ($now - $lastTime) / $logical
        GPU3D = $usage
        WorkingSetMiB = $desktop.WorkingSet64 / 1MB
        PrivateWorkingSetMiB = if ($mem) { $mem.WorkingSetPrivate / 1MB }
    }
    $lastTime = $now
    $lastCpu = $ticks
    $last = $end
}
if ($Csv) { $samples | Export-Csv -LiteralPath $Csv -NoTypeInformation }
$frames = [Math]::Abs($end - $start)
$idle = @($samples | Where-Object FPS -eq 0).Count
if ($idle -or $frames -lt 14 * $now) { Write-Warning 'Low or stalled frame count. Check for windows covering the desktop.' }
$summary = [ordered]@{
    Backend = if ($end -gt 0) { 'Direct3D 11' } else { 'CPU' }
    Seconds = [Math]::Round($now, 2)
    Frames = $frames
    FPS = [Math]::Round($frames / $now, 2)
    StalledSamples = $idle
    MinSampleFPS = [Math]::Round(($samples | Measure-Object FPS -Minimum).Minimum, 2)
    # Sum process time across all threads, independent of core count.
    CpuMsPerFrame = if ($frames) { [Math]::Round(1000 * ($ticks - $cpu) / $frames, 3) }
    CPUPercent = [Math]::Round(100 * ($ticks - $cpu) / $now / $logical, 3)
    PeakCPUPercent = [Math]::Round(($samples | Measure-Object CPU -Maximum).Maximum, 3)
}
foreach ($metric in 'GPU3D','WorkingSetMiB','PrivateWorkingSetMiB') {
    $values = @($samples | ForEach-Object { if ($null -ne $_.$metric) { $_.$metric } })
    if (!$values.Count) { continue }
    $stats = $values | Measure-Object -Maximum -Average
    $summary["Mean$metric"] = [Math]::Round($stats.Average, 2)
    $summary["Peak$metric"] = [Math]::Round($stats.Maximum, 2)
    $summary["Samples$metric"] = $stats.Count
}
[pscustomobject]$summary
