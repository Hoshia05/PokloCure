<#
Starts the balance lab headless: one Unity process per lab worktree, at below-normal priority.
Re-running continues where it stopped (finished runs are skipped). To stop between runs, create <Results>\STOP.

  .\run-lab.ps1 -Plan pilot|step|known|speed|bench|full|inventory|report -Results <folder>

Never runs from 19:00 to 01:00, while OBS or an interactive Unity Editor is running, or with under 4 GB free,
and never takes the PC past 3 Unity processes (rules in lab-guard.ps1). If a rule breaks during a run, the lab's
own processes are ended by id; the unfinished run is repeated next time.
#>
param(
    [Parameter(Mandatory)][ValidateSet('inventory','speed','step','known','pilot','bench','full','report','repeat','probe')][string]$Plan,
    [Parameter(Mandatory)][string]$Results,
    [string[]]$Checkouts = @('G:\Unity\Projects\PokloCure-lab-1', 'G:\Unity\Projects\PokloCure-lab-2', 'G:\Unity\Projects\PokloCure-lab-3'),
    [ValidateRange(1,3)][int]$Processes = 1,   # more only fits if no import workers start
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
. "$PSScriptRoot\lab-guard.ps1"

function Test-Obs { [bool](Get-Process obs64 -ErrorAction SilentlyContinue) }
function Get-UnityProcesses { @(Get-CimInstance Win32_Process -Filter "Name='Unity.exe'") }
function Test-Editor { [bool](Get-UnityProcesses | Where-Object { $_.CommandLine -notmatch '(?i)-batchmode' }) }
# Why nothing may be started now.
function Get-Blocker {
    $now = Get-Date
    if ($now.Hour -ge 19 -or $now.Hour -lt 1) { return 'it is between 19:00 and 01:00' }
    if ($now -ge $StopStarting) { return "it is past $($StopStarting.ToString('HH:mm'))" }
    if (Test-Obs) { return 'obs64 is running' }
    if (Test-Editor) { return 'an interactive Unity Editor is running' }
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
# Every process must run the same, committed code: the commit is stored with each run and checked on resume.
# (Unity itself rewrites the two ignored files.)
$commits = @()
foreach ($checkout in $Checkouts[0..($Processes - 1)]) {
    $changed = git -C $checkout status --porcelain -- . ':!ProjectSettings/SceneTemplateSettings.json' ':!Assets/Fonts/DNFBitBitv2 SDF.asset'
    if ($changed) { throw "Not starting: uncommitted changes in $checkout." }
    $commits += git -C $checkout rev-parse --short HEAD
}
if (@($commits | Sort-Object -Unique).Count -ne 1) { throw "Not starting: the checkouts are at different commits: $($commits -join ', ')." }
$code = @($commits)[0]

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
    $count = (Get-UnityProcesses).Count
    $free = Get-FreeGB
    if (-not (Test-RoomToStart -UnityCount $count -FreeGB $free)) {
        Write-Host "$count Unity processes, $([math]::Round($free,1)) GB free: starting $i of $Processes."
        break
    }
    $checkout = $Checkouts[$i]
    New-Item -ItemType Directory -Force "$checkout\Logs" | Out-Null
    $log = "$checkout\Logs\lab-$Plan.log"
    $line = "-batchmode -nographics -projectPath `"$checkout`" -runTests -testPlatform PlayMode -testCategory Lab " +
        "-testResults `"$checkout\Logs\lab-$Plan.xml`" -logFile `"$log`" " +
        "-labResults `"$Results`" -labPlan $labPlan -labStep $Step -labSeeds $Seeds -labShard $i/$Processes " +
        "-labDeadline $($StopStarting.ToString('s')) -labCode $code"
    if ($Off) { $line += " -labOff `"$Off`"" }
    if ($Only) { $line += " -labOnly `"$Only`"" }
    if ($Enemies) { $line += " -labEnemies $Enemies" }
    $process = Start-Process $Unity -ArgumentList $line -PassThru -WindowStyle Hidden
    $process.PriorityClass = 'BelowNormal'
    $started += $process
    Add-Content (Join-Path $Results 'pids.txt') "$(Get-Date -Format s) $Plan shard $i/$Processes pid $($process.Id) $checkout"
    Write-Host "shard $i/$Processes pid $($process.Id) log $log"
}
if (-not $started) { throw 'Not starting: no room for a Unity process (limit of 3, or under 6.5 GB free).' }
if ($started.Count -lt $Processes) {
    Write-Host 'Some shards were not started; run the same command again to finish their runs.'
}

function Stop-Lab($Process, [string]$Why) {
    Write-Host "Ending pid $($Process.Id): $Why."
    Add-Content (Join-Path $Results 'pids.txt') "$(Get-Date -Format s) ended pid $($Process.Id): $Why"
    Get-Tree $Process.Id | ForEach-Object { Stop-Process -Id $_ -Force -ErrorAction SilentlyContinue }
    $Process.WaitForExit()
}

$clock = [Diagnostics.Stopwatch]::StartNew()
$mostSeen = 0
while ($running = @($started | Where-Object { -not $_.HasExited })) {
    $unity = Get-UnityProcesses
    $mostSeen = [math]::Max($mostSeen, $unity.Count)
    $state = @{ Now = Get-Date; KillAt = $KillAt; Obs = Test-Obs
        Editor = [bool]($unity | Where-Object { $_.CommandLine -notmatch '(?i)-batchmode' })
        UnityCount = $unity.Count; FreeGB = Get-FreeGB }
    $action = Get-RunAction @state
    if ($action -ne 'none') {
        $why = "$action (OBS $($state.Obs), Editor $($state.Editor), Unity processes $($state.UnityCount), free $([math]::Round($state.FreeGB,1)) GB)"
        if (-not (Test-Path $stopFile)) { Set-Content $stopFile "$(Get-Date -Format s) $why" }
        if ($action -eq 'kill-all') { $running | ForEach-Object { Stop-Lab $_ $why } }
        else { Stop-Lab $running[-1] $why }
    }
    Start-Sleep -Seconds 2
}
Write-Host "most Unity processes seen at once: $mostSeen"
foreach ($p in $started) {
    $p.WaitForExit()
    Write-Host "pid $($p.Id) exit $($p.ExitCode)"
}
Write-Host "finished after $([int]$clock.Elapsed.TotalSeconds) s; $((Get-ChildItem (Join-Path $Results 'runs') -Directory -ErrorAction SilentlyContinue).Count) runs in $Results"
