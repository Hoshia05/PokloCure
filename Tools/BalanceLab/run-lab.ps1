<#
Starts the balance lab headless: one Unity process per lab worktree, at below-normal priority.
Re-running continues where it stopped (finished runs are skipped). To stop between runs, create <Results>\STOP.

  .\run-lab.ps1 -Plan pilot|step|known|speed|bench|full|inventory|report -Results <folder>

Never runs from 19:00 to 01:00, while OBS or an interactive Unity Editor is running, or with under 4 GB free.
#>
param(
    [Parameter(Mandatory)][ValidateSet('inventory','speed','step','known','pilot','bench','full','report')][string]$Plan,
    [Parameter(Mandatory)][string]$Results,
    [string[]]$Checkouts = @('G:\Unity\Projects\PokloCure-lab-1', 'G:\Unity\Projects\PokloCure-lab-2', 'G:\Unity\Projects\PokloCure-lab-3'),
    [ValidateRange(1,3)][int]$Processes = 3,
    [string]$Step = '0.0166667',
    [int]$Seeds = 3,
    [string]$Off = '',
    [string]$Only = '',     # regex on run ids, for a single run
    [int]$Enemies = 0,      # overrides the crowd size (diagnosis only)
    [datetime]$StopStarting = (Get-Date).Date.AddHours(18).AddMinutes(30),
    [datetime]$KillAt = (Get-Date).Date.AddHours(18).AddMinutes(45),
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.5.2f1\Editor\Unity.exe'
)
$ErrorActionPreference = 'Stop'

function Get-Blocker {
    $now = Get-Date
    if ($now.Hour -ge 19 -or $now.Hour -lt 1) { return 'it is between 19:00 and 01:00' }
    if ($now -ge $StopStarting) { return "it is past $($StopStarting.ToString('HH:mm'))" }
    if (Get-Process obs64 -ErrorAction SilentlyContinue) { return 'obs64 is running' }
    $editor = Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" | Where-Object { $_.CommandLine -notmatch '(?i)-batchmode' }
    if ($editor) { return 'an interactive Unity Editor is running' }
    return $null
}
function Get-FreeGB { (Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory / 1MB }
# A process this job started, plus its children (asset import workers), by id.
function Get-Tree([int]$Id) {
    $Id
    Get-CimInstance Win32_Process -Filter "ParentProcessId=$Id" | ForEach-Object { Get-Tree $_.ProcessId }
}

if ($Plan -eq 'pilot') { $labPlan = 'full'; $Seeds = 1 } else { $labPlan = $Plan }
if ($Plan -eq 'full' -and $Seeds -lt 5) { throw 'The full batch needs at least 5 seeds.' }
# Timing runs must not compete with each other.
if ($labPlan -in 'speed','inventory','report') { $Processes = 1 }

$why = Get-Blocker
if ($why) { throw "Not starting: $why." }
New-Item -ItemType Directory -Force $Results | Out-Null
$Results = (Resolve-Path $Results).Path
$stopFile = Join-Path $Results 'STOP'
if (Test-Path $stopFile) { throw "Not starting: $stopFile exists. Delete it to continue." }

$started = @()
for ($i = 0; $i -lt $Processes; $i++) {
    # Keep 4 GB free: each further process is assumed to need about 2.5 GB.
    $free = Get-FreeGB
    if ($free -lt 6.5) { Write-Host "Only $([math]::Round($free,1)) GB free: starting $i of $Processes processes."; break }
    $checkout = $Checkouts[$i]
    New-Item -ItemType Directory -Force "$checkout\Logs" | Out-Null
    $log = "$checkout\Logs\lab-$Plan.log"
    $line = "-batchmode -nographics -projectPath `"$checkout`" -runTests -testPlatform PlayMode -testCategory Lab " +
        "-testResults `"$checkout\Logs\lab-$Plan.xml`" -logFile `"$log`" " +
        "-labResults `"$Results`" -labPlan $labPlan -labStep $Step -labSeeds $Seeds -labShard $i/$Processes " +
        "-labDeadline $($StopStarting.ToString('s'))"
    if ($Off) { $line += " -labOff `"$Off`"" }
    if ($Only) { $line += " -labOnly `"$Only`"" }
    if ($Enemies) { $line += " -labEnemies $Enemies" }
    $process = Start-Process $Unity -ArgumentList $line -PassThru -WindowStyle Hidden
    $process.PriorityClass = 'BelowNormal'
    $started += $process
    Add-Content (Join-Path $Results 'pids.txt') "$(Get-Date -Format s) $Plan shard $i/$Processes pid $($process.Id) $checkout"
    Write-Host "shard $i/$Processes pid $($process.Id) log $log"
}
if (-not $started) { throw 'Not starting: under 6.5 GB of memory free.' }
if ($started.Count -lt $Processes) {
    Write-Host 'Some shards were not started; run the same command again to finish their runs.'
}

$clock = [Diagnostics.Stopwatch]::StartNew()
while ($started | Where-Object { -not $_.HasExited }) {
    Start-Sleep -Seconds 10
    if (-not (Test-Path $stopFile)) {
        $why = Get-Blocker
        if (-not $why -and (Get-FreeGB) -lt 4) { $why = 'under 4 GB of memory free' }
        if ($why) { Set-Content $stopFile "$(Get-Date -Format s) $why"; Write-Host "Stopping between runs: $why." }
    }
    # A running OBS does not wait for the current run to end.
    if ((Get-Date) -ge $KillAt -or (Get-Process obs64 -ErrorAction SilentlyContinue)) {
        foreach ($p in $started | Where-Object { -not $_.HasExited }) {
            Write-Host "Ending pid $($p.Id)."
            Get-Tree $p.Id | ForEach-Object { Stop-Process -Id $_ -Force -ErrorAction SilentlyContinue }
        }
        break
    }
}
foreach ($p in $started) {
    $p.WaitForExit()
    Write-Host "pid $($p.Id) exit $($p.ExitCode)"
}
Write-Host "finished after $([int]$clock.Elapsed.TotalSeconds) s; $((Get-ChildItem (Join-Path $Results 'runs') -Directory -ErrorAction SilentlyContinue).Count) runs in $Results"
