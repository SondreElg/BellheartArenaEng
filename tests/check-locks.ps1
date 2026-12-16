param(
    [Parameter(Mandatory)] [string]$Log,
    [switch]$Medals,
    [switch]$Crests
)
$ErrorActionPreference = 'Stop'
$lines = Get-Content -LiteralPath "$Log.checks" -Encoding UTF8
$modes = if ($Medals) { 0,2,4,8,1,15 } elseif ($Crests) { 0,1,15,3,4,5,6,7,8,9,10 } else { 0..15 }
if ($lines[-1] -ne 'DONE') { throw 'Binding matrix test did not finish' }
if ($lines -match '^(missing |menu .*failed|entry failed|rating failed|Save guard callback failed|trial #)') { throw 'Entry, exit, or completion check failed' }
if (Select-String -LiteralPath $Log 'Exception:|Could not find ground|Unable to load font face|No Font Asset has been assigned' -Quiet) { throw 'Exceptions or font errors found in game log' }
foreach ($pattern in '^snapshot #\d+ player=True scene=True$', '^return .*input=True restored=True .*prompt=True bench=False interact=True$', '^diff #\d+ scene=True (?:FisherWalker(?:Timer|Direction|IdleTimeLeft)(?:,|$))*$') {
    if (@($lines -match $pattern).Count -ne $modes.Count) { throw "Restore check failed: $pattern" }
}
if ($Crests) {
    $ids = 'Hunter','Reaper','Wanderer','Warrior','Witch','Toolmaster','Spell','Seafarer','Hunter_v2','Hunter_v3','Seafarer_v2'
    $book = Get-Content -LiteralPath "$Log.progress.json" -Raw -Encoding UTF8 | ConvertFrom-Json -AsHashtable
    $expected = @{}
    for ($i=0; $i -lt $ids.Count; $i++) {
        $id = $ids[$i]
        $key = '5/' + $id.Split('_')[0]
        $expected[$key] = [int]$expected[$key] -bor (1 -shl $modes[$i])
        $normal = $key -eq '5/Hunter'
        $gold = $key -eq '5/Wanderer'
        if ($lines -notcontains "trial-crest $id $($modes[$i])" -or
            $lines -notcontains "crest-win $id $key mask=$($expected[$key]) normal=$normal gold=$gold") {
            throw "Crest $id trial identity or win record mismatch"
        }
    }
    if ($book.Count -ne $expected.Count) { throw 'Wrong crest page count' }
    foreach ($key in $expected.Keys) {
        if ($book[$key].Count -ne 1 -or $book[$key]['Tut_03/Mossbone Mother'] -ne $expected[$key]) { throw "Progress file mismatch for $key" }
    }
    Write-Output "Passed $($ids.Count) crest trials across $($book.Count) independent progress pages."
    return
}
foreach ($mode in $modes) {
    $hp = if ($mode -band 2) { 5 } else { 9 }
    $passive = !($mode -band 4)
    $silk = if ($mode -band 8) { 9 } elseif ($passive) { 21 } else { 18 }
    $damage = if ($mode -band 1) { 5 } else { 21 }
    $kit = "trial-kit $mode hp=$hp silk=$silk nail=$damage red=True blue=$passive yellow=$passive skill=True extra=$passive status=$passive"
    if ($lines -notcontains $kit) { throw "Trial kit mismatch; expected: $kit" }
    if (!$Medals) {
        $scaling = if ($mode -band 1) { '5,5,5,5,5' } else { '5,9,13,17,21' }
        $limits = "limits $mode hp=$hp silk=$silk after9=$($silk-9) bind=True damage=$scaling"
        if ($lines -notcontains $limits) { throw "Cap, bind, or needle scaling mismatch; expected: $limits" }
    }
    $homeKit = "home-kit $mode hp=9 silk=21 nail=21 red=True blue=True yellow=True skill=True extra=True status=True"
    if ($lines -notcontains $homeKit) { throw "Combo $mode did not restore town loadout" }
}
if ($Medals) {
    if ($lines -notcontains 'medal histories=65536') { throw 'Did not pass all 65,536 medal history checks' }
    if (!($lines -match '^crest Seafarer_v2 key=5/Seafarer ') -or !($lines -match '^crest Hunter_v3 key=5/Hunter ')) {
        throw 'Upgraded crests did not inherit base crest records'
    }
    if ($lines -match '^crest .*name=!!') { throw 'Crest name missing localization' }
    $mask = $earned = 0
    foreach ($mode in $modes) {
        if ($lines -notcontains "records $mode otherCrest=True otherSlot=True upgraded=True otherBoss=True") {
            throw "Slot, crest, or boss record leaked on combo $mode"
        }
        $mask = $mask -bor (1 -shl $mode)
        $earned = $earned -bor $mode
        $gold = $mode -eq 15
        if (!($lines -match "^medal $mode key=5/Hunter .* mask=$mask normal=True earned=$earned gilded=$gold$")) {
            throw "Medal state mismatch on combo $mode"
        }
    }
    if (@($lines -match '^return .*Victory').Count -ne 6) { throw 'All 6 wins did not record Victory' }
} elseif (Test-Path -LiteralPath "$Log.progress.json") {
    throw 'Aborted runs should not create a progress file'
}
if ($Medals) {
    Write-Output 'Passed 6 live medal transitions, disk reloads, and 65,536 clear-history checks.'
} else {
    Write-Output 'Passed all 16 binding combinations and restorations; aborted trials wrote no progress.'
}
