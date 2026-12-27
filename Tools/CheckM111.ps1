$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../Assets/Game'
function Read-GameFile([string]$path) {
    Get-Content -Raw -Encoding UTF8 (Join-Path $root $path)
}
function Read-Number([string]$asset, [string]$field) {
    $value = [regex]::Match($asset, "(?m)^  $($field): ([\d.]+)")
    if (!$value.Success) { throw "Missing $field" }
    [double]$value.Groups[1].Value
}

# Compile the production rules with the Windows PowerShell compiler.
$rarity = [regex]::Match((Read-GameFile 'Items/ItemTypes.cs'), 'public enum ItemRarity\s*\{[^}]+\}').Value
$claim = [regex]::Match((Read-GameFile 'Combat/WeaponArts.cs'), '(?ms)^        internal bool TryClaimRimeRecovery\(\).*?^        \}').Value
$checks = @"
namespace HeroesOfDragonland.Combat
{
    public static class BalanceCheck
    {
        private sealed class Recovery
        {
            public bool Resolving;
            private bool rimeRecovered;
$claim
        }

        public static void CheckRecovery()
        {
            var source = new Recovery();
            if (!source.TryClaimRimeRecovery()) throw new System.Exception("Ordinary hit");
            source.Resolving = true;
            for (int i = 0; i < 18; ++i)
                if (source.TryClaimRimeRecovery() != (i == 0)) throw new System.Exception("Multi-hit stamina");
            source.Resolving = false;
            if (!source.TryClaimRimeRecovery()) throw new System.Exception("Hit after art");
        }

        public static double Cast(string name, int tier, double power)
        {
            WeaponArt art = (WeaponArt)System.Enum.Parse(typeof(WeaponArt), name);
            var rules = WeaponArtRules.For(art, (ItemRarity)tier);
            var common = WeaponArtRules.For(art, ItemRarity.Common);
            double multiplier = tier == 5 ? 1.10 : tier == 4 ? 1.05 : 1;
            if (System.Math.Abs(rules.Damage / common.Damage - multiplier) > .00001)
                throw new System.Exception("Art rank damage " + name);
            int hits = art == WeaponArt.Earthsplitter ? 1 : rules.Pulses;
            return power * hits * rules.Damage;
        }

        public static double[] Weights(float[] table, float phase)
        {
            var weights = new LootRarityWeights(table, phase);
            var result = new double[table.Length];
            for (int i = 0; i < table.Length; ++i) result[i] = weights[i];
            return result;
        }
    }
}
"@
Add-Type -TypeDefinition (@(
    (Read-GameFile 'Combat/WeaponArtRules.cs')
    (Read-GameFile 'Items/LootRarityWeights.cs')
    "namespace HeroesOfDragonland.Items { $rarity }"
    $checks
) -join [Environment]::NewLine)
$rules = [HeroesOfDragonland.Combat.BalanceCheck]
$rules::CheckRecovery()
$arts = [ordered]@{Sword='BladeDance'; Spear='Impale'; Greatsword='Earthsplitter'; Greataxe='Whirlwind'; Bow='ArrowRain'; Staff='Abyss'}
$tiers = 'Common','Uncommon','Rare','Mythic','Legendary','Arcane'
foreach ($order in 'Vigil','Rime','Briar') {
    foreach ($weapon in $arts.Keys) {
        $previous = 0
        for ($i = 0; $i -lt $tiers.Count; ++$i) {
            $asset = Read-GameFile "Data/Arsenal/$order$weapon$($tiers[$i])Weapon.asset"
            $power = Read-Number $asset 'baseDamage'
            if ($weapon -eq 'Bow') {
                $quiver = Read-GameFile "Data/Arsenal/$($order)Quiver$($tiers[$i]).asset"
                if ($quiver -notmatch 'stat: 13\s+operation: 0\s+value: (\d+)') { throw 'Quiver damage' }
                $power += [double]$Matches[1]
            }
            $damage = $rules::Cast($arts[$weapon], $i, $power)
            if ($damage -le $previous) { throw "Damage progression $order $weapon $i" }
            if ($i -eq 0) { $base = $damage }
            $previous = $damage
        }
        $limit = if ($weapon -eq 'Bow') { 2.3 } else { 2.0 }
        if ($damage / $base -gt $limit) { throw "Arcane burst $order $weapon" }
        Write-Output ('{0} {1} direct damage: {2:F2} -> {3:F2}' -f $order,$weapon,$base,$damage)
    }
}
foreach ($tier in 0..5) { $null = $rules::Cast('Bastion', $tier, 12) }

$stats = Read-GameFile 'Data/DefaultCharacterStats.asset'
$mana = Read-Number $stats 'maxMana'
$health = Read-Number $stats 'maxHealth'
foreach ($spell in 'FireProjectile','HealingSpell','MagicShield') {
    $asset = Read-GameFile "Data/Abilities/$spell.asset"
    $cost = Read-Number $asset 'manaCost'
    $effect = Read-Number $asset 'magnitude'
    $cooldown = Read-Number $asset 'cooldown'
    if ($cost -le 0 -or $effect -le 0 -or $effect -gt $health / 2 -or $cost -gt $mana -or
        $cooldown -le (Read-Number $asset 'castTime')) { throw "Invalid base spell $spell" }
    if ($spell -eq 'MagicShield' -and (Read-Number $asset 'duration') -ge $cooldown) { throw 'Permanent shield' }
    Write-Output ('{0}: {1:F2} effect/mana, {2} casts per full pool' -f $spell,($effect/$cost),[Math]::Floor($mana/$cost))
}

# Aggregate actual item weights by rarity. Quivers use just the tier weights.
$byId = @{}
Get-ChildItem (Join-Path $root 'Data/Items'),(Join-Path $root 'Data/Arsenal') -Filter '*.asset' | ForEach-Object {
    $asset = [IO.File]::ReadAllText($_.FullName)
    if ($asset -match '(?m)^  id: (\w+)' -and $asset.Contains('::HeroesOfDragonland.Items.ItemDefinition')) {
        $byId[$Matches[1]] = [int](Read-Number $asset 'rarity')
    }
}
$config = Read-GameFile 'Data/Battlefield/MatchBalance.asset'
$phases = [regex]::Matches($config, 'upgradedLootWeight: ([\d.]+)') | ForEach-Object { [float]$_.Groups[1].Value }
if ($phases.Count -ne 3 -or $phases[2] -ne 1) { throw 'Loot phases' }
foreach ($floor in 0..2) {
    $camp = @('Low','Medium','High')[$floor]
    $table = Read-GameFile "Data/Battlefield/$($camp)Loot.asset"
    $weights = [regex]::Matches($table, '(?m)^  - ([\d.]+)\r?$') | ForEach-Object { [float]$_.Groups[1].Value }
    $pool = [double[]]::new(6)
    foreach ($entry in [regex]::Matches($table, 'item: \{fileID: 11400000, guid: (\w+), type: 2\}\s+weight: ([\d.]+)')) {
        $id = $entry.Groups[1].Value
        if (!$byId.ContainsKey($id)) { throw "Unknown item $id" }
        $pool[$byId[$id]] += [double]$entry.Groups[2].Value
    }
    $last = 0
    foreach ($phase in $phases) {
        $w = $rules::Weights($weights, $phase)
        if ($w[$floor] -ne 1 -or [Math]::Abs($w[$floor+1] - $weights[$floor+1]*$phase) -gt .00001) { throw "$camp phase weights" }
        $sum = 0
        foreach ($i in 0..5) {
            if ($i -ne $floor -and $i -ne ($floor+1) -and $w[$i] -ne 0) { throw "$camp disabled tier $i" }
            $sum += $w[$i]*$pool[$i]
        }
        $chance = 1 - $pool[$floor]/$sum
        if ($chance -le $last -or $chance -ge 1) { throw "$camp progression" }
        $last = $chance
        Write-Output ('{0} x{1}: item {2:P2}, quiver {3:P2}' -f $camp,$phase,$chance,($w[$floor+1]/(1+$w[$floor+1])))
    }
}
Write-Output 'M111 PASS: 108 weapons, 7 arts, White Ash recovery, 3 spells, 9 camp/phase combinations.'
