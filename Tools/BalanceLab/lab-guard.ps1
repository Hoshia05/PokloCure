# The rules for running on Stan's PC, kept apart from the launcher so they can be checked without Unity.

# An interactive Editor: any Unity process that is not headless. The lab's own processes are headless by
# construction. Any other process whose command line cannot be read counts as an Editor.
function Test-EditorAmong {
    param([object[]]$Processes, [int[]]$OwnIds)
    [bool]($Processes | Where-Object { $_.ProcessId -notin $OwnIds -and $_.ParentProcessId -notin $OwnIds -and $_.CommandLine -notmatch '(?i)-batchmode' })
}

# What to do about processes that are already running.
function Get-RunAction {
    param([datetime]$Now, [datetime]$KillAt, [bool]$Obs, [bool]$Editor, [int]$UnityCount, [double]$FreeGB)
    if ($Obs -or $Editor -or $Now -ge $KillAt -or $Now.Hour -ge 19 -or $Now.Hour -lt 1) { return 'kill-all' }
    if ($UnityCount -gt 3 -or $FreeGB -lt 4) { return 'kill-newest' }
    'none'
}

# One lab job at a time: at most 3 Unity.exe processes (main program and import workers), so no other Unity.exe
# may be running, and there must be 8 GB free to start. Unity's small service programs are not counted.
function Test-RoomToStart {
    param([int]$UnityCount, [double]$FreeGB)
    $UnityCount -eq 0 -and $FreeGB -ge 8
}
