$ErrorActionPreference = 'Stop'
# Use the actual C# price and payout code compiled by the two transaction checks.
. "$PSScriptRoot/CheckM116.ps1"
. "$PSScriptRoot/CheckM117.ps1"

$balance = Read-MatchGoldSource 'Data/Battlefield/MatchBalance.asset'
$section = [regex]::Match($balance, '(?m)^  gold:\r?\n((?:    \w+: \d+\r?\n)+)').Groups[1].Value
$gold = @{}
foreach ($line in [regex]::Matches($section, '(?m)^    (\w+): (\d+)')) {
    $gold.Add($line.Groups[1].Value, [int]$line.Groups[2].Value)
}
if ($gold.Count -ne 7 -or $gold.starting -ne 100 -or $gold.tier1 -ne 50 -or $gold.tier2 -ne 80 -or
    $gold.tier3 -ne 120 -or $gold.boss -ne 180 -or $gold.playerKill -ne 100 -or $gold.playerAssist -ne 40) {
    throw 'Unexpected Battlefield gold table'
}
if ($offers.Count -ne 119 -or $total -ne 301 -or $offers['TowerScroll'] -ne 40) { throw 'Review shop stock and catalog' }

foreach ($set in 'Vigil','Briar','Rime') {
    $archer = $offers[$set + 'BowCommon'] + $offers[$set + 'QuiverCommon']
    if ($archer -ne 97 -or $archer -gt $gold.starting) { throw "Starting archer kit: $set" }
    $sword = $offers[$set + 'SwordUncommon']
    if ($sword -ne 172 -or $sword -le $gold.starting + $gold.tier1 -or $sword -gt $gold.starting + $gold.tier2) {
        throw "Uncommon sword timing: $set"
    }
}
if ($offers.ManaPotion -ne 20 -or $offers.Haste -ne 24 -or $offers.FireBomb -ne 44 -or
    $offers.Barricade -ne 64 -or $offers.WarBanner -ne 84) { throw 'Supply prices' }
if ($offers.Haste + $offers.SmokeBomb -gt $gold.tier1) { throw 'Light camp refill' }
$wipe = 3 * ($gold.playerKill + 2 * $gold.playerAssist)
if ($wipe -gt 3 * $gold.boss) { throw 'Fully assisted team wipe exceeds a shared boss clear' }
Write-Output "M118 PASS: 3 starting bow kits, first upgrade, refill, wipe $wipe and live balance."
