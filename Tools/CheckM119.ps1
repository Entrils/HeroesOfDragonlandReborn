param([string]$Simulation)
$ErrorActionPreference = 'Stop'
$data = Join-Path $PSScriptRoot '../Assets/Game/Data'
$config = Get-Content -Raw (Join-Path $data 'Battlefield/MatchBalance.asset')
function Get-BalanceValue([string]$name) {
    $number = [regex]::Match($config, "(?m)^    ${name}: ([0-9.]+)")
    if (!$number.Success) { throw "Missing $name" }
    return [double]::Parse($number.Groups[1].Value, [cultureinfo]::InvariantCulture)
}
foreach ($objective in 'gate','king') {
    $early = Get-BalanceValue ($objective + 'Early')
    $late = Get-BalanceValue ($objective + 'Late')
    $start = Get-BalanceValue ($objective + 'RampStart')
    $end = Get-BalanceValue ($objective + 'RampEnd')
    if ($early -le 0 -or $early -ge $late -or $late -gt 1 -or $start -ge $end) { throw "$objective mitigation" }
}
if ($config -notmatch 'difficulty: 3\s+experience: \d+\s+firstSpawnSeconds: 240\s') { throw 'Warden timing' }
$guards = @{Outer=210; Flank=180; Royal=300}
foreach ($name in $guards.Keys) {
    $asset = Get-Content -Raw (Join-Path $data "FortressAssault/${name}GuardStats.asset")
    if ($asset -notmatch "maxHealth: $($guards[$name])\s") { throw "$name guard HP" }
}
$exponent = Get-BalanceValue powerExponent
if ($exponent -le 0 -or $exponent -ge 1) { throw 'Expected increasing damage with diminishing returns' }
$weapons = @{Sword='swordAndStaff'; Staff='swordAndStaff'; Spear='spear'; Greataxe='twoHanded'; Greatsword='twoHanded'; Bow='bow'}
foreach ($order in 'Vigil','Rime','Briar') {
    foreach ($family in $weapons.Keys) {
        $reference = Get-BalanceValue $weapons[$family]
        $last = 0
        foreach ($tier in 'Common','Uncommon','Rare','Mythic','Legendary','Arcane') {
            $asset = Get-Content -Raw (Join-Path $data "Arsenal/$order$family${tier}Weapon.asset")
            if ($asset -notmatch 'baseDamage: (\d+)\s') { throw "$order $family $tier" }
            $power = [double]$Matches[1]
            if ($family -eq 'Bow') {
                $quiver = Get-Content -Raw (Join-Path $data "Arsenal/${order}Quiver$tier.asset")
                if ($quiver -notmatch 'stat: 13\s+operation: 0\s+value: (\d+)') { throw 'Quiver damage' }
                $power += [double]$Matches[1]
            }
            $damage = [Math]::Min($power, $reference * [Math]::Pow($power / 30, $exponent))
            if ($damage -le $last) { throw "PvP progression $order $family $tier" }
            if ($last -eq 0) { $common = $damage }
            $last = $damage
        }
        if ($last / $common -gt 1.5) { throw "PvP spread $order $family" }
    }
}
Write-Output 'M119 assets PASS. 108 weapons, guard HP, siege curves and Warden timing.'
if (!$Simulation) { return }
$summary = Get-Content -Raw (Join-Path $Simulation 'summary.json') | ConvertFrom-Json
$c = $summary.counters
$reports = @(Get-ChildItem (Join-Path $Simulation 'MatchTelemetry') -Filter 'round-*.json' | Sort-Object LastWriteTime)
if ($c.started -lt 1 -or $reports.Count -ne $c.started -or $c.started -ne $c.completed -or $c.resets -ne $c.completed -or
    $c.failed -or $c.exceptions -or $c.networkErrors -or $c.invalidInventories -or $c.duplicateLoot -or $c.droppedLogs) {
    throw 'Incomplete or invalid simulation'
}
foreach ($file in $reports) {
    $round = Get-Content $file.FullName -Raw | ConvertFrom-Json
    $breach = ($round.fortress.gateBreachSeconds | Where-Object { $_ -ge 0 } | Measure-Object -Minimum).Minimum
    if ($round.endReason -ne 'KingDefeated' -or $round.players.Count -ne 6 -or $null -eq $breach -or
        $round.firstPlayerHitSeconds -lt 0 -or [Math]::Abs($round.firstContestedSpawnSeconds - 240) -gt .1) {
        throw "Missing 3v3 events in $($file.Name)"
    }
    foreach ($fort in $round.fortress) {
        if ($fort.firstKingHitSeconds -ge 0 -and ($fort.gateBreachSeconds -lt 0 -or $fort.firstKingHitSeconds -lt $fort.gateBreachSeconds)) {
            throw 'King hit before breach'
        }
    }
    [pscustomobject]@{
        Round=$round.roundNumber; Winner=$round.winningTeam; Seconds=$round.durationSeconds
        FirstPvP=$round.firstPlayerHitSeconds; FirstBreach=$breach; Warden=$round.firstContestedSpawnSeconds
        Kills=($round.players.kills | Measure-Object -Sum).Sum
        InTarget=($round.durationSeconds -ge 900 -and $round.durationSeconds -le 1500 -and
            $breach -ge 420 -and $breach -le 720 -and $round.firstPlayerHitSeconds -ge 60 -and $round.firstPlayerHitSeconds -le 180)
    }
}
