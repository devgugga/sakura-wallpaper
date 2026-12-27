[CmdletBinding()]
param([ValidateRange(1, 3600)][int]$Seconds = 60)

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
                var window = FindWindowEx(parent, IntPtr.Zero, "MoonlitSakuraWindow", null);
                if (window == IntPtr.Zero) continue;
                int owner;
                GetWindowThreadProcessId(window, out owner);
                if (owner == processId) return (int)GetProp(window, "Sakura.PresentedFrames");
            }
            return 0;
        }
    }
}
"@
}

$desktop = Get-Process -Name Sakura | Where-Object { [Sakura.Monitor]::Frames($_.Id) -ne 0 }
if (-not $desktop) { throw 'No running desktop wallpaper with frame counters found.' }
$start = [Sakura.Monitor]::Frames($desktop.Id)
$cpu = $desktop.TotalProcessorTime.TotalSeconds
$timer = [Diagnostics.Stopwatch]::StartNew()
$sum = 0.0
$peak = 0L
for ($i = 0; $i -lt $Seconds; $i++) {
    $delay = [Math]::Max(1, [int](($i + 1) * 1000 - $timer.Elapsed.TotalMilliseconds))
    Start-Sleep -Milliseconds $delay
    $desktop.Refresh()
    $resident = $desktop.WorkingSet64
    $sum += $resident
    $peak = [Math]::Max($peak, $resident)
}
$desktop.Refresh()
$elapsed = $timer.Elapsed.TotalSeconds
$used = $desktop.TotalProcessorTime.TotalSeconds - $cpu
$end = [Sakura.Monitor]::Frames($desktop.Id)
if ([Math]::Sign($end) -ne [Math]::Sign($start)) { throw 'The session or renderer changed during measurement.' }
$frames = [Math]::Abs($end - $start)
if ($frames -lt 7.9 * $elapsed) { Write-Warning 'Low frame count. Check for windows covering the desktop.' }
[pscustomobject]@{
    Backend = if ($end -gt 0) { 'Direct3D 11' } else { 'CPU' }
    Seconds = [Math]::Round($elapsed, 2)
    Frames = $frames
    FPS = [Math]::Round($frames / $elapsed, 2)
    CPUPercent = [Math]::Round(100 * $used / $elapsed / [Environment]::ProcessorCount, 2)
    MeanWorkingSetMiB = [Math]::Round($sum / $Seconds / 1MB, 1)
    SampledPeakMiB = [Math]::Round($peak / 1MB, 1)
    WorkingSetMiB = [Math]::Round($desktop.WorkingSet64 / 1MB, 1)
}
