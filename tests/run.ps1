# Run hardware regression tests on the local Steam build, then build and install the release DLL on exit.
param(
    [string]$Game = (Get-ItemPropertyValue -LiteralPath 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 1030300' -Name InstallLocation -ErrorAction SilentlyContinue),
    [ValidateRange(0,99)] [int[]]$Duels = (0..53),
    [ValidateRange(1,10)] [int]$Repeat = 1,
    [switch]$Combat,
    [switch]$AllLocks,
    [switch]$Matrix,
    [switch]$Medals,
    [switch]$Crests,
    [switch]$Controls,
    [switch]$Profiles,
    [switch]$Bench,
    [switch]$Recovery,
    [switch]$Board,
    [switch]$FullBoard,
    [switch]$EmptyBoard,
    [switch]$Early,
    [switch]$Effects,
    [switch]$TraceSilk,
    [switch]$TraceEnding,
    [switch]$Builds,
    [switch]$Capture,
    [switch]$Headless
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$gameName = 'Hollow Knight Silksong'
if (Get-Process $gameName -ErrorAction Ignore) { throw 'Please close the game first' }
$steam = (Get-Process 'steam' -ErrorAction Ignore | Select-Object -First 1).Path
if (!$steam) { throw 'Steam must be running first' }
if (($Duels | Sort-Object -Unique).Count -ne $Duels.Count) { throw 'Duel IDs cannot repeat' }
if ($Repeat -gt 1 -and (!$Combat -or $Medals -or $Crests)) { throw 'Repeat only applies to Combat regressions for specific duels' }
if ($Matrix -and ($Combat -or $Medals -or $AllLocks)) { throw 'Matrix independently tests all 16 binding combinations' }
if ($Medals -and $AllLocks) { throw 'Medals uses a fixed set of 6 combinations' }
if ($Crests -and ($AllLocks -or $Medals -or $Matrix)) { throw 'Crests uses a fixed cross-crest sequence' }
if ($Controls -and ($Combat -or $Matrix -or $AllLocks -or $Medals -or $Crests -or $Effects)) { throw 'Controls is for manual input verification only' }
if ($FullBoard -and $EmptyBoard) { throw 'FullBoard and EmptyBoard cannot be used together' }
if ($FullBoard -or $EmptyBoard) { $Board = $true }
if ($Recovery -and ($Board -or $Bench -or $Controls -or $Profiles -or $Combat -or $Matrix -or $AllLocks -or $Medals -or $Crests -or $Effects)) { throw 'Recovery uses a fixed retry order and binding setup' }
if ($Board -and ($Controls -or $Combat -or $Matrix -or $AllLocks -or $Medals -or $Crests -or $Effects)) { throw 'Board independently tests the Bellhart Wishwall' }

$log = Join-Path $root "test-bin\unity-$(Get-Date -Format 'yyyyMMdd-HHmmss').log"
# Keep current display dimensions so Unity does not persist the test resolution for future launches.
$settings = Get-Item -LiteralPath 'HKCU:\Software\Team Cherry\Hollow Knight Silksong'
$width = $settings.GetValue('Screenmanager Resolution Width_h182942802')
$height = $settings.GetValue('Screenmanager Resolution Height_h2627697771')
$settings.Close()
$options = @('-silent','-applaunch',1030300,'-bellheart-probe',"-duels=$(($Duels * $Repeat) -join ',')",'-logFile',('"{0}"' -f $log))
if ($width -gt 0 -and $height -gt 0) { $options += @('-screen-width',$width,'-screen-height',$height) }
if (!$Early) { $options += '-late' }
if ($Effects) { $options += '-effects' }
if ($TraceSilk) { $options += '-trace-silk' }
if ($TraceEnding) { $options += '-trace-ending' }
if ($Builds) { $options += '-builds' }
if ($Profiles) { $options += '-profiles'; $Capture = $true }
if ($Bench) { $options += '-bench'; $options += '-trace-ending' }
if ($Recovery) { $options += '-recovery' }
if ($Matrix) { $options += '-matrix' }
if ($Medals) { $options += '-medals'; $Combat = $true }
if ($Crests) { $options += '-crests'; $Combat = $true }
if ($AllLocks) { $options += '-all-locks' }
if ($Board) { $options += '-board'; $Capture = $true }
if ($FullBoard) { $options += '-full-board' }
if ($EmptyBoard) { $options += '-empty-board' }
if ($Controls) {
    $options += '-check-controls'
    $Capture = $true
    Write-Output 'At the bench, press F8 to open the menu, start a trial, press F8 during battle to abort, then press Esc to close the menu.'
}
if ($Capture) { $options += '-capture' } elseif ($Headless) { $options += '-batchmode' }
if ($Combat) { $options += @('-combat','-approach','-fast') }

& "$root\build.ps1" -Game $Game -Probe -Install
try {
    Start-Process -FilePath $steam -ArgumentList $options -WindowStyle Hidden
    $limit = (Get-Date).AddSeconds(120)
    do {
        Start-Sleep -Seconds 1
        $process = Get-Process $gameName -ErrorAction Ignore | Select-Object -First 1
    } until ($process -or (Get-Date) -gt $limit)
    if (!$process) { throw 'Steam did not launch the game' }
    $process.WaitForExit()
    if ($Profiles) {
        $lines = Get-Content -LiteralPath "$log.checks" -Encoding UTF8
        if ($lines -notcontains 'profiles count=4' -or !(Test-Path -LiteralPath "$log-slots.png")) { throw 'Failed to read 4 save slots' }
        $lines -match '^profiles '
    } elseif ($Recovery) {
        $lines = Get-Content -LiteralPath "$log.checks" -Encoding UTF8
        $lines -match '^recovery '
        if ($lines[-1] -ne 'DONE' -or $lines -match 'failed' -or
            @($lines -match '^snapshot #2 player=True scene=True$').Count -ne 5 -or
            @($lines -match '^recovery bind').Count -ne 4 -or
            (Test-Path -LiteralPath "$log.progress.json") -or (Select-String -LiteralPath $log 'Exception:' -Quiet)) {
            throw 'Retry and Bind verification failed'
        }
        Write-Output 'Passed 5 consecutive trials, mask display, max HP, and 4 Bind checks.'
    } elseif ($Bench) {
        $lines = Get-Content -LiteralPath "$log.checks" -Encoding UTF8
        foreach ($check in '^seated open=True sitting=True t=0', '^seated cancel=True sitting=True', '^standing atBench=False busy=False input=True nail=21$', '^damage off=5,9,13,17,21 lock=5,5,5,5,5$', '^seated fight level=0 nail=5 hp=5 silk=9 input=True$', '^snapshot #1 player=True scene=True$', '^fallen hero hidden=True', '^seated home result=Defeat menu=True standing=True restored=True visible=True', '^seated done input=True prompt=True$') {
            if (!($lines -match $check)) { throw "Bench or defeat check failed: $check" }
        }
        if ((Test-Path -LiteralPath "$log.progress.json") -or (Select-String -LiteralPath $log 'Exception:' -Quiet)) { throw 'Defeat should not write progress or throw exceptions' }
        Write-Output 'Passed seated open, cancel, battle start, needle damage, and defeat return checks.'
    } elseif ($Board) {
        $lines = Get-Content -LiteralPath "$log.checks" -Encoding UTF8
        $balance = if ($FullBoard) { 1772 } else { 0 }
        foreach ($pattern in '^locked prompt=False menu=False hint=True$', '^wish count=1 title=Pact of Echoes amount=1', '^selected=True active=True', '^poor enabled=False geo=0 unlocked=False$', '^declined geo=1 unlocked=False$', "^paid geo=$balance unlocked=True visible=False retained=True input=True", "^reloaded unlocked=True empty=False geo=$balance journal=False", "^duplicate geo=$balance cleared=True", '^reopened count=\d+ items=0$', "^opened prompt=True menu=True geo=$balance$") {
            if (!($lines -match $pattern)) { throw "Wishwall check failed: $pattern" }
        }
        if ($FullBoard -and !($lines -match '^board .+items=7$')) { throw 'Did not cover full 7-item Wishwall' }
        if ($EmptyBoard -and !($lines -match '^board .+items=1$')) { throw 'Did not cover empty 1-item Wishwall' }
        if ($lines -notcontains "wish restart geo=$balance offered=False prompt=True menu=True page=5/Reaper") { throw 'Failed free entry after reloading test save and switching crest' }
        if ($lines -notcontains "wish return geo=$balance unlocked=True menu=True page=5/Reaper original=True" -or $lines -notcontains 'snapshot #0 player=True scene=True') { throw 'Progress, unlock, or state restore failed after crest switch' }
        if (Select-String -LiteralPath $log -Pattern 'Exception:|Unable to load font face|No Font Asset has been assigned') { throw "Exception during Wishwall test; inspect $log" }
        Write-Output 'Passed Wishwall unlock and rosary balance checks.'
    } elseif ($Controls) {
        $lines = Get-Content -LiteralPath "$log.checks" -Encoding UTF8
        foreach ($pattern in '^controls open time=0$', '^controls fight ', '^snapshot #\d+ player=True scene=True$', '^controls return menu=True Aborted$', '^controls done input=True prompt=True scene=Belltown$') {
            if (!($lines -match $pattern)) { throw "Manual control check failed: $pattern" }
        }
        Write-Output 'Passed manual entry/exit and town return checks.'
    } elseif ($Matrix -or $Medals -or $Crests) {
        & "$PSScriptRoot\check-locks.ps1" -Log $log -Medals:$Medals -Crests:$Crests
    } else {
        & "$PSScriptRoot\check.ps1" -Log $log -Duels $Duels -Repeat $Repeat -Combat:$Combat -AllLocks:$AllLocks
    }
}
finally {
    & "$root\build.ps1" -Game $Game -Install
    Write-Output "Check log: $log.checks"
}
