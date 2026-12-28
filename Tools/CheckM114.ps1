# Exercise the shipped rules without Unity or a Fusion runner.
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../Assets/Game'
$rights = Get-Content -Raw -Encoding UTF8 (Join-Path $root 'World/Camps/CampLootRights.cs')
$loot = Get-Content -Raw -Encoding UTF8 (Join-Path $root 'Inventory/PersonalLoot.cs')
$teams = Get-Content -Raw -Encoding UTF8 (Join-Path $root 'Core/TeamId.cs')
$fixture = @'
namespace HeroesOfDragonland.InventorySystem
{
    using HeroesOfDragonland.World.Camps;
    public struct InventorySlot
    {
        public readonly string ItemId;
        public readonly int Amount;
        public InventorySlot(string id, int amount) { ItemId = id; Amount = amount; }
    }

    public static class CampLootChecks
    {
        private static void Check(bool success, string label)
        {
            if (!success) throw new Exception(label);
        }

        public static void Run()
        {
            var camp = new CampLootRights<int>();
            camp.Hit(0, 1, TeamId.TeamA);
            camp.Hit(0, 2, TeamId.TeamB);
            camp.Death(0, 1, TeamId.TeamA);
            camp.Hit(1, 3, TeamId.TeamB);
            camp.ResetEnemy(1);
            camp.Hit(1, 1, TeamId.TeamA);
            camp.Hit(1, 2, TeamId.TeamB);
            camp.Hit(1, 2, TeamId.TeamB);
            camp.Death(1, 4, TeamId.TeamB);
            Check(camp.Winners().SetEquals(new[] { 2, 4 }), "team of last kill, earlier contributor, reset, no bystanders");
            camp.Death(2, 0, TeamId.Unassigned);
            Check(camp.Winners().Count == 0, "no uncredited fallback");
            var boss = new CampLootRights<int>();
            for (int i = 0; i < 80; i++) boss.Hit(0, 1, TeamId.TeamA);
            boss.Death(0, 2, TeamId.TeamB);
            Check(boss.Winners().SetEquals(new[] { 2 }), "one final blow beats hit count");
            var roll = new[] { new InventorySlot("bow", 1), new InventorySlot("quiver", 1), new InventorySlot("potion", 3) };
            var first = new PersonalLoot(roll);
            var second = new PersonalLoot((InventorySlot[])roll.Clone());
            Check(!first.CanTake(-3, 0) && !first.CanTake(3, 0) && !first.CanTake(PersonalLoot.Browse, 0), "invalid index");
            Check(!first.TryTake(PersonalLoot.All, 0, (offer, commit) => false)
                && first.Revision == 0 && first.Slots == roll, "capacity failure keeps original roll");
            Check(first.TryTake(1, 0, (offer, commit) => {
                Check(offer.Length == 1 && offer[0].ItemId == "quiver", "selected stack");
                commit();
                Check(!first.CanTake(0, 1), "no reentrant collection");
                return true;
            }), "take one");
            Check(first.Slots.Length == 2 && first.Slots[1].ItemId == "potion" && second.Slots.Length == 3,
                "partial retry independent of teammate");
            Check(!first.TryTake(1, 0, (offer, commit) => { throw new Exception("stale deposit"); }), "stale index");
            Check(first.TryTake(PersonalLoot.All, 1, (offer, commit) => {
                Check(offer.Length == 2 && offer[1].Amount == 3, "take all remainder");
                commit(); return true;
            }), "take all");
            Check(first.Slots.Length == 0 && !first.CanTake(PersonalLoot.All, 2) && second.CanTake(0, 0), "empty and isolated");
            var rng = new Random(114);
            for (int trial = 0; trial < 1000; trial++)
            {
                var slots = new InventorySlot[rng.Next(1, 13)];
                var left = new Dictionary<string, int>();
                for (int i = 0; i < slots.Length; i++)
                {
                    slots[i] = new InventorySlot(i.ToString(), rng.Next(1, 10));
                    left.Add(slots[i].ItemId, slots[i].Amount);
                }
                var bag = new PersonalLoot(slots);
                while (bag.Slots.Length > 0)
                {
                    int rev = bag.Revision;
                    int index = rng.Next(-1, bag.Slots.Length);
                    Check(!bag.TryTake(index, rev, (offer, commit) => false), "rejected transfer");
                    Check(bag.TryTake(index, rev, (offer, commit) => {
                        foreach (var slot in offer)
                            Check(left[slot.ItemId] == slot.Amount && left.Remove(slot.ItemId), "unique amount");
                        commit(); return true;
                    }), "valid transfer");
                    Check(!bag.CanTake(index, rev), "no replay");
                }
                Check(left.Count == 0, "nothing lost");
            }
        }
    }
}
'@
Add-Type -TypeDefinition ("using System;" + [Environment]::NewLine + $rights + [Environment]::NewLine + $teams + [Environment]::NewLine + ($loot -replace '^using System;', '') + [Environment]::NewLine + $fixture)
[HeroesOfDragonland.InventorySystem.CampLootChecks]::Run()
Write-Output 'M114 PASS: last kill, participation, leash, two personal rolls, retries, stale requests and 1000 pickup sequences.'
