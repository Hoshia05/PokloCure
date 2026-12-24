# Checks for the lab's PC rules. No Unity needed: powershell -File lab-guard.tests.ps1
. "$PSScriptRoot\lab-guard.ps1"
$failed = 0
function Assert-Is($Expected, $Actual, $Case) {
    if ($Expected -ne $Actual) { Write-Host "FAIL $Case - expected '$Expected', got '$Actual'"; $script:failed++ }
}
$day = [datetime]'2026-12-24'
$ok = @{ Now = $day.AddHours(13); KillAt = $day.AddHours(18.75); Obs = $false; Editor = $false; UnityCount = 2; FreeGB = 10 }
function Act($change) { $a = $ok.Clone(); foreach ($k in $change.Keys) { $a[$k] = $change[$k] }; Get-RunAction @a }

Assert-Is 'none'        (Act @{})                                   'nothing wrong'
Assert-Is 'none'        (Act @{ UnityCount = 3 })                   'three Unity processes are allowed'
Assert-Is 'kill-newest' (Act @{ UnityCount = 4 })                   'a fourth Unity process'
Assert-Is 'kill-newest' (Act @{ FreeGB = 3.9 })                     'under 4 GB free'
Assert-Is 'kill-all'    (Act @{ Editor = $true })                   'interactive Editor'
Assert-Is 'kill-all'    (Act @{ Obs = $true })                      'OBS'
Assert-Is 'kill-all'    (Act @{ Now = $day.AddHours(18.75) })       '18:45'
Assert-Is 'kill-all'    (Act @{ Now = $day.AddHours(19.5); KillAt = $day.AddHours(23) })  'after 19:00'
Assert-Is 'kill-all'    (Act @{ Now = $day.AddHours(0.5); KillAt = $day.AddHours(23) })   'before 01:00'

# A new process brings an import worker with it, so it needs room for two.
Assert-Is $true  (Test-RoomToStart -UnityCount 0 -FreeGB 10)   'empty machine'
Assert-Is $true  (Test-RoomToStart -UnityCount 1 -FreeGB 10)   'one other Unity process'
Assert-Is $false (Test-RoomToStart -UnityCount 2 -FreeGB 10)   'two others'
Assert-Is $false (Test-RoomToStart -UnityCount 0 -FreeGB 6.4)  'not enough memory'

# Windows gives no command line for a process that has only just started.
function Unity($Id, $Line, $Parent = 0) { [pscustomobject]@{ ProcessId = $Id; ParentProcessId = $Parent; CommandLine = $Line } }
Assert-Is $false (Test-EditorAmong @((Unity 6 $null 1)) -OwnIds 1) 'a just started child of an own process'
Assert-Is $false (Test-EditorAmong @((Unity 1 $null), (Unity 2 'Unity.exe -batchMode -name AssetImportWorkerHW0')) -OwnIds 1) 'own process without a command line yet'
Assert-Is $false (Test-EditorAmong @((Unity 3 'Unity.exe -batchmode -projectPath x')) -OwnIds @()) 'another headless Unity'
Assert-Is $true  (Test-EditorAmong @((Unity 4 'Unity.exe -projectPath x')) -OwnIds 1) 'an interactive Editor'
Assert-Is $true  (Test-EditorAmong @((Unity 5 $null)) -OwnIds 1) 'an unknown process without a command line'
Assert-Is $false (Test-EditorAmong @() -OwnIds 1) 'no Unity at all'

if ($failed) { Write-Host "$failed failed"; exit 1 }
Write-Host 'all guard checks passed'
