<#
Starts the balance lab headless: one lab job at a time (Unity and its helpers), at below-normal priority.
Re-running continues where it stopped (finished runs are skipped). To stop between runs, create <Results>\STOP.

  .\run-lab.ps1 -Plan pilot|step|known|speed|bench|full|inventory|report -Results <folder>

Never runs from 19:00 to 01:00 or while OBS or an interactive Unity Editor is running. Starts only with no other
Unity.exe process and 8 GB free; stops under 4 GB free or past 3 Unity.exe processes (rules in lab-guard.ps1).
The limit of 3 counts Unity.exe (main program and import workers). Unity's small service programs are not counted,
but they are kept at lower priority and logged. If a rule breaks during a run, the lab's
own processes are ended by id; the unfinished run is repeated next time.
#>
param(
    [Parameter(Mandatory)][ValidateSet('inventory','speed','step','known','pilot','bench','full','report','repeat','probe')][string]$Plan,
    [Parameter(Mandatory)][string]$Results,
    [string]$Checkout = 'G:\Unity\Projects\PokloCure-lab-1',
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
function Test-Editor { Test-EditorAmong (Get-UnityProcesses) -OwnIds @() }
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

if ($Plan -eq 'pilot') { $Seeds = 1 }
if ($Plan -eq 'full' -and $Seeds -lt 5) { throw 'The full batch needs at least 5 seeds.' }
# The runs record the commit they were made with, so the code must be committed.
# (Unity itself rewrites the two ignored files.)
$changed = git -C $Checkout status --porcelain -- . ':!ProjectSettings/SceneTemplateSettings.json' ':!Assets/Fonts/DNFBitBitv2 SDF.asset'
if ($changed) { throw "Not starting: uncommitted changes in $Checkout." }
$code = git -C $Checkout rev-parse --short HEAD

$why = Get-Blocker
if ($why) { throw "Not starting: $why." }
New-Item -ItemType Directory -Force $Results | Out-Null
$Results = (Resolve-Path $Results).Path
$stopFile = Join-Path $Results 'STOP'
if (Test-Path $stopFile) { throw "Not starting: $stopFile exists. Delete it to continue." }

$count = @(Get-UnityProcesses).Count
$free = Get-FreeGB
if (-not (Test-RoomToStart -UnityCount $count -FreeGB $free)) {
    throw "Not starting: $count Unity processes running, $([math]::Round($free,1)) GB free (need none and 8 GB)."
}
# Set on this launcher first, so that Unity and every helper it starts are born with the lower priority.
(Get-Process -Id $PID).PriorityClass = 'BelowNormal'
New-Item -ItemType Directory -Force "$Checkout\Logs" | Out-Null
$log = "$Checkout\Logs\lab-$Plan.log"
$line = "-batchmode -nographics -projectPath `"$Checkout`" -runTests -testPlatform PlayMode -testCategory Lab " +
    "-testResults `"$Checkout\Logs\lab-$Plan.xml`" -logFile `"$log`" " +
    "-labResults `"$Results`" -labPlan $Plan -labStep $Step -labSeeds $Seeds " +
    "-labDeadline $($StopStarting.ToString('s')) -labCode $code"
if ($Off) { $line += " -labOff `"$Off`"" }
if ($Only) { $line += " -labOnly `"$Only`"" }
if ($Enemies) { $line += " -labEnemies $Enemies" }
$unityProcess = Start-Process $Unity -ArgumentList $line -PassThru -WindowStyle Hidden
$null = $unityProcess.Handle
$unityProcess.PriorityClass = 'BelowNormal'
$started = @($unityProcess)
function Add-Log([string]$Text) { Add-Content (Join-Path $Results 'pids.txt') "$(Get-Date -Format s) $Text" }
Add-Log "$Plan started pid $($unityProcess.Id) at commit $code, $([math]::Round($free,1)) GB free"
Write-Host "pid $($unityProcess.Id) log $log"

function Stop-Lab($Process, [string]$Why) {
    Write-Host "Ending pid $($Process.Id): $Why."
    Add-Content (Join-Path $Results 'pids.txt') "$(Get-Date -Format s) ending pid $($Process.Id): $Why"
    Get-Tree $Process.Id | ForEach-Object { Stop-Process -Id $_ -Force -ErrorAction SilentlyContinue }
    $Process.WaitForExit()
}

$clock = [Diagnostics.Stopwatch]::StartNew()
$mostSeen = 0
$lowestFree = $free
$mostTreeGB = 0
$priorities = @{}   # "name priority" after the check; a helper born higher shows as "found Normal, now BelowNormal"
while ($running = @($started | Where-Object { -not $_.HasExited })) {
    $procs = @(Get-UnityProcesses)
    $mostSeen = [math]::Max($mostSeen, $procs.Count)
    $treeBytes = 0
    foreach ($id in @(Get-Tree $unityProcess.Id)) {
        $member = Get-Process -Id $id -ErrorAction SilentlyContinue
        if (-not $member) { continue }
        $treeBytes += $member.WorkingSet64
        try {
            $found = "$($member.PriorityClass)"
            if ($found -notin 'BelowNormal', 'Idle') {
                $member.PriorityClass = 'BelowNormal'
                $member.Refresh()
                $found = "found $found, now $($member.PriorityClass)"
            } else { $found = "$($member.PriorityClass)" }
            $priorities["$($member.ProcessName) $found"] = $true
        } catch {
            if (-not $member.HasExited) { $priorities["$($member.ProcessName) priority could not be read or set"] = $true }
        }
    }
    $mostTreeGB = [math]::Max($mostTreeGB, $treeBytes / 1GB)
    $state = @{ Now = Get-Date; KillAt = $KillAt; Obs = Test-Obs
        Editor = Test-EditorAmong $procs -OwnIds @($unityProcess.Id)
        UnityCount = $procs.Count; FreeGB = Get-FreeGB }
    $lowestFree = [math]::Min($lowestFree, $state.FreeGB)
    $action = Get-RunAction @state
    if ($action -ne 'none') {
        $why = "$action (OBS $($state.Obs), Editor $($state.Editor), Unity processes $($state.UnityCount), free $([math]::Round($state.FreeGB,1)) GB)"
        if (-not (Test-Path $stopFile)) { Set-Content $stopFile "$(Get-Date -Format s) $why" }
        Stop-Lab $unityProcess $why
    }
    Start-Sleep -Seconds 2
}
$unityProcess.WaitForExit()
$summary = "$Plan ended, exit $($unityProcess.ExitCode): most Unity processes at once $mostSeen; lowest free memory " +
    "$([math]::Round($lowestFree,1)) GB; most memory of the job $([math]::Round($mostTreeGB,1)) GB; priorities seen: $(($priorities.Keys | Sort-Object) -join ', ')"
Add-Log $summary
Write-Host $summary
Write-Host "finished after $([int]$clock.Elapsed.TotalSeconds) s; $((Get-ChildItem (Join-Path $Results 'runs') -Directory -ErrorAction SilentlyContinue).Count) runs in $Results"
