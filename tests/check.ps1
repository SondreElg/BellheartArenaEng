param(
    [Parameter(Mandatory)] [string]$Log,
    [int[]]$Duels = (0..53),
    [int]$Repeat = 1,
    [switch]$Combat,
    [switch]$AllLocks
)
$ErrorActionPreference = 'Stop'
$lines = Get-Content -LiteralPath "$Log.checks" -Encoding UTF8
$issues = [System.Collections.Generic.List[string]]::new()
if ($lines[-1] -ne 'DONE') { $issues.Add('Test run did not finish') }
if (-not ($lines -match '^home .*prompt=True bench=False .*interact=True')) { $issues.Add('Bench prompt unavailable') }
$lines -match '^(missing |menu .*failed|entry failed|rating failed|Save guard callback failed|trial #)' |
    ForEach-Object { $issues.Add($_) }
# After regaining control in town and waiting 0.4s, CrossSceneWalker naturally updates these three fields; restoration frame itself must match field-for-field.
$lines -match '^diff #' | Where-Object { $_ -notmatch '^diff #\d+ scene=True (?:FisherWalker(?:Timer|Direction|IdleTimeLeft)(?:,|$))*$' } |
    ForEach-Object { $issues.Add($_) }
foreach ($id in $Duels) {
    $row = @($lines -match "^return #$id ")
    if ($row.Count -ne $Repeat -or ($row -notmatch 'input=True restored=True .*prompt=True bench=False interact=True')) {
        $issues.Add("Duel #$id return check failed: $row")
    }
    if (@($lines -match "^diff #$id ").Count -ne $Repeat) { $issues.Add("Duel #$id missing data diff") }
    if (@($lines -match "^snapshot #$id player=True scene=True$").Count -ne $Repeat) { $issues.Add("Duel #$id did not fully restore snapshot") }
    if ($lines -match '^effects #' -and (!($lines -match "^void #$id active=True$") -or !($lines -match "^clean #$id blue=0 life=False maggot=False quick=False nail=None$") -or
        !($lines -match "^effects #$id blue=9 life=True maggot=True quick=True nail=Fire$"))) {
        $issues.Add("Duel #$id temporary hero effects were not isolated or restored properly")
    }
    if ($Combat -and ($row -notmatch 'Victory')) { $issues.Add("Duel #$id did not record Victory") }
    # Father of the Flame progresses via brazier/core damage events; all other duels must strike the boss object directly.
    if ($Combat -and $id -ne 27 -and @($lines -match "^combat #$id count=[1-9]\d* result=Victory$").Count -ne $Repeat) {
        $issues.Add("Duel #$id missing valid hits or Victory event")
    }
    $resources = if ($AllLocks) { 'hp=5 silk=9' } else { 'hp=9 silk=18' }
    if (@($lines -match "^arrival #$id .*$resources ").Count -ne $Repeat) { $issues.Add("Duel #$id wrong starting HP or Silk") }
    if (!$Combat -and $id -ne 3 -and $row[0] -notmatch 'Aborted') { $issues.Add("Duel #$id should have aborted cleanly") }
}
if (!$Combat -and $Duels -contains 0) {
    $maxHP = if ($AllLocks) { 5 } else { 9 }
    foreach ($check in @("^normal $maxHP->$($maxHP-1)$", "^blue health=$($maxHP-2) blue=0 hits=2$")) {
        if (-not ($lines -match $check)) { $issues.Add("Damage check failed: $check") }
    }
}
if (!$Combat -and $Duels -contains 3 -and (!($lines -match '^knockout hp=1 result=Defeat$') -or !($lines -match '^return #3 .*Defeat'))) {
    $issues.Add('Normal fatal hit was not intercepted')
}
if ($Combat) {
    if ($lines -match '^outro #') {
        # Only allow return after recording the outro state; black veil must cover the screen completely.
        $endings = @{
            0 = 'track=Mossbone Mother Corpse\(Clone\)/Blow'
            1 = 'track=Bone Beast Corpse\(Clone\)/(?:End Pause|End)'
            2 = 'track=Corpse Lace1\(Clone\)/Jump Away'
            19 = 'finale=End '
            31 = 'Death Land Hornet'
        }
        foreach ($id in $Duels) {
            $ends = @($lines -match "^outro-fade #$id .*veil=1 ")
            if ($ends.Count -ne $Repeat) { $issues.Add("Duel #$id fade veil did not finish before return") }
            if ($endings.ContainsKey($id) -and !($lines -match "^outro #$id .*$($endings[$id])")) {
                $issues.Add("Duel #$id did not observe outro state $($endings[$id])")
            }
        }
    }
    # When no wins occur, no progress file is written, but still report entry failures above.
    $progress = @{}
    if (Test-Path -LiteralPath "$Log.progress.json") {
        $progress = Get-Content -LiteralPath "$Log.progress.json" -Raw -Encoding UTF8 | ConvertFrom-Json -AsHashtable
    }
    $page = $progress['5/Hunter']
    $mask = if ($AllLocks) { 32768 } else { 1 }
    if ($progress.Count -ne 1 -or $page.Count -ne $Duels.Count -or @($page.Values | Where-Object { $_ -ne $mask }).Count) {
        $issues.Add("Expected $($Duels.Count) progress entries on disk with mask $mask")
    }
    $waves = @{
        18 = '2','Roachkeeper Chef (1)'
        24 = '4','Slab Fly Broodmother'
        26 = '6 - Boss','Swamp Shaman'
        33 = '6','Crawfather'
        47 = '4','Bay Pirate Boss'
        48 = 'Final','Bay Pirate Hulk Kelp Variant'
        53 = '3','Bay Pirate Hulk'
    }
    foreach ($id in $waves.Keys) {
        if ($Duels -notcontains $id) { continue }
        $wave, $name = $waves[$id]
        $boss = [regex]::Escape($name)
        if (-not ($lines -match "^waves #$id .*ordered=Wave $wave$") -or -not ($lines -match "^strike #$id $boss \(")) {
            $issues.Add("Duel #$id did not skip straight to $name at Wave $wave")
        }
    }
    if ($Duels -contains 23 -and !($lines -match '^strike #23 Conductor Boss .*boss=Boss Phase 1$')) {
        $issues.Add('The Unravelled first target should be the boss body')
    }
    if ($Duels -contains 19 -and (@($lines -match '^dancer #19 .*shared=Dancer Death phase=3$').Count -lt $Repeat -or
        @($lines -match '^dancer #19 .*shared=Dancer Death phase=4$').Count -lt $Repeat)) {
        $issues.Add('Cogwork Dancers should complete both dancers death phases')
    }
    if ($Duels -contains 42 -and (@($lines -match '^dancer #42 .*dead=False .*shared=Dancers Stunned phase=1$').Count -lt $Repeat -or
        @($lines -match '^dancer #42 .*dead=True .*shared=Dancer Death phase=2$').Count -lt $Repeat)) {
        $issues.Add('Clover Dancers should stagger in phase 1 and die in phase 2')
    }
    if ($Duels -contains 42 -and $Repeat -ge 2 -and
        (!($lines -match '^dancer #42 Dancer A dead=True') -or !($lines -match '^dancer #42 Dancer B dead=True'))) {
        $issues.Add('Alternating repeats did not cover both Dancer A and Dancer B kill order')
    }
    if ($Duels -contains 43 -and !($lines -match '^queen waves=0$')) {
        $issues.Add('Skarrsinger Karmelita should have 0 gauntlet enemies on first hit')
    }
    if ($Duels -contains 44 -and !($lines -match '^arrival #44 \([\d.]+, 55\d\.')) {
        $issues.Add('Crust King Khann did not start at the top platform')
    }
} elseif (Test-Path -LiteralPath "$Log.progress.json") {
    $issues.Add('Aborted or defeated runs should not create a progress file')
}
$errorsInGame = Select-String -LiteralPath $Log -Pattern 'Exception:|Could not find ground|Attempt to get BellheartProbe|Count did not match.*MapperLeavePreviousLocations|Unable to load font face|No Font Asset has been assigned' | Select-Object -First 12
foreach ($line in $errorsInGame) { $issues.Add($line.Line) }
if ($issues.Count) { throw ($issues -join [Environment]::NewLine) }
Write-Output "Passed $($Duels.Count * $Repeat) entry, town return, and restore checks. Simulated victories: $(@($lines -match '^return .*Victory').Count)."
