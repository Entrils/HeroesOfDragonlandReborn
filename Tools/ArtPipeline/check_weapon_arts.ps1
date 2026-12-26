$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
function Read-GameSource([string]$path) {
    Get-Content -Raw -Encoding UTF8 (Join-Path $root "Assets/Game/$path.cs")
}
$rules = Read-GameSource 'Combat/WeaponArtRules'
$press = Read-GameSource 'Combat/AttackPressSequence'
$rarity = [regex]::Match((Read-GameSource 'Items/ItemTypes'), 'public enum ItemRarity\s*\{[^}]+\}').Value
$kind = [regex]::Match((Read-GameSource 'Combat/WeaponComboDefinition'), 'public enum AttackInputKind\s*\{[^}]+\}').Value
$check = @'
namespace HeroesOfDragonland.Combat
{
    public static class WeaponArtCheck
    {
        private static void Check(bool ok, string action)
        {
            if (!ok) throw new System.Exception(action);
        }

        public static void Validate()
        {
            var presses = new AttackPressSequence();
            AttackInputKind hand;
            Check(!presses.TryRead(50, 20, out hand), "baseline");
            Check(presses.TryRead(51, 20, out hand) && hand == AttackInputKind.Light, "weapon");
            Check(!presses.TryRead(51, 20, out hand), "duplicate");
            Check(presses.TryRead(52, 21, out hand) && hand == AttackInputKind.Heavy, "shield priority");
            Check(!presses.TryRead(51, 20, out hand), "old packet");
            int[] pulses = {0, 3, 1, 1, 6, 3, 4, 6};
            foreach (WeaponArt art in System.Enum.GetValues(typeof(WeaponArt)))
            {
                var common = WeaponArtRules.For(art, ItemRarity.Common);
                if (art == WeaponArt.None) { Check(common.Cost == 0, "empty"); continue; }
                foreach (ItemRarity tier in System.Enum.GetValues(typeof(ItemRarity)))
                {
                    var rule = WeaponArtRules.For(art, tier);
                    string name = art + " " + tier;
                    Check(rule.Art == art && rule.Pulses == pulses[(int)art], name);
                    Check(rule.Mana == (art == WeaponArt.Abyss) && rule.Cost > 0, name);
                    Check(rule.First > 0 && rule.At(rule.Pulses - 1) < rule.Duration && rule.Duration < rule.Cooldown, name);
                    Check(rule.Rank == System.Math.Max(0, (int)tier - 3), name);
                    Check((rule.Damage > common.Damage && rule.Radius > common.Radius && rule.Cooldown < common.Cooldown)
                        == (tier >= ItemRarity.Legendary), name);
                    foreach (int hz in new int[] { 10, 30, 60, 120, 144, 240 })
                    {
                        float dt = 1f / hz, distance = 0;
                        int hits = 0;
                        for (float t = 0; t < rule.Duration; t += dt)
                        {
                            float step = rule.Dash(t + dt) - rule.Dash(t);
                            Check(step >= 0, name);
                            distance += step;
                            while (hits < rule.Pulses && t + dt >= rule.At(hits)) ++hits;
                        }
                        Check(hits == rule.Pulses, name);
                        float expected = art == WeaponArt.Impale ? 2.6f + .35f * rule.Rank : 0f;
                        Check(System.Math.Abs(distance - expected) < .001f, name);
                    }
                }
            }
        }
    }
}
'@
Add-Type -TypeDefinition "$rules`n$press`nnamespace HeroesOfDragonland.Items { $rarity }`nnamespace HeroesOfDragonland.Combat { $kind }`n$check"
[HeroesOfDragonland.Combat.WeaponArtCheck]::Validate()
Write-Output 'M105 passed: 7 arts x 6 rarities x 6 tick rates, input counters and dash distances.'
