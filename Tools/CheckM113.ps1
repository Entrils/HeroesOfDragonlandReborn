# Windows PowerShell, without the Unity editor. Compile the actual receipt logic.
$ErrorActionPreference = 'Stop'
$rules = Get-Content -Raw -Encoding UTF8 (Join-Path $PSScriptRoot '../Assets/Game/Inventory/ChestRewards.cs')
$fixture = @'
namespace HeroesOfDragonland.Items
{
    public class ItemDefinition { public int MaximumStackSize; }
}
namespace HeroesOfDragonland.InventorySystem
{
    using HeroesOfDragonland.Items;
    public struct InventorySlot
    {
        public string ItemId;
        public int Amount;
        public bool IsEmpty { get { return ItemId == null; } }
        public InventorySlot(string id, int amount) { ItemId = id; Amount = amount; }
    }
    public class Inventory
    {
        public InventorySlot[] Slots;
        public int SlotCount { get { return Slots.Length; } }
        public InventorySlot GetSlot(int index) { return Slots[index]; }
        public bool TryResolveItem(string id, out ItemDefinition item)
        {
            item = new ItemDefinition { MaximumStackSize = Limit(id) };
            return true;
        }
        public static int Limit(string id) { return id == "potion" ? 5 : id == "bomb" ? 3 : 1; }
    }
    public static class ReceiptChecks
    {
        // Independent oracle: insert one unit at a time, expanding the bag only when necessary.
        private static int Extra(Inventory bag, InventorySlot[] rewards)
        {
            var slots = new List<InventorySlot>(bag.Slots);
            foreach (var reward in rewards)
            for (int i = 0; i < reward.Amount; i++)
            {
                int index = slots.FindIndex(s => s.ItemId == reward.ItemId && s.Amount < Inventory.Limit(s.ItemId));
                if (index < 0) index = slots.FindIndex(s => s.IsEmpty);
                if (index < 0) slots.Add(new InventorySlot(reward.ItemId, 1));
                else slots[index] = new InventorySlot(reward.ItemId, slots[index].Amount + 1);
            }
            return slots.Count - bag.SlotCount;
        }
        public static void Run()
        {
            var offered = new[] { new InventorySlot("potion", 3), new InventorySlot("potion", 2),
                new InventorySlot("bow", 1), new InventorySlot("quiver", 1) };
            var retained = new[] { new InventorySlot("potion", 2), new InventorySlot("quiver", 1) };
            var totals = ChestRewards.Amounts(offered, retained);
            if (totals["potion"] != 3 || totals["bow"] != 1 || totals["quiver"] != 0)
                throw new Exception("Only committed amounts belong in a receipt");
            var bag = new Inventory { Slots = new InventorySlot[1] };
            if (ChestRewards.MissingSlots(bag, offered) != 2) throw new Exception("Shared free slot");
            bag.Slots[0] = new InventorySlot("potion", 3);
            if (ChestRewards.MissingSlots(bag, new[] { new InventorySlot("potion", 2) }) != 0)
                throw new Exception("No empty slots, but a matching stack can fit");
            var random = new Random(113);
            string[] ids = { "bow", "quiver", "potion", "bomb", "sword-gale", "sword-fang" };
            for (int test = 0; test < 3000; test++)
            {
                bag.Slots = new InventorySlot[random.Next(1, 33)];
                int free = 0;
                for (int i = 0; i < bag.SlotCount; i++)
                {
                    if (random.Next(3) == 0) { free++; continue; }
                    var id = ids[random.Next(ids.Length)];
                    bag.Slots[i] = new InventorySlot(id, random.Next(1, Inventory.Limit(id) + 1));
                }
                var rewards = new InventorySlot[random.Next(0, 9)];
                for (int i = 0; i < rewards.Length; i++)
                    rewards[i] = new InventorySlot(ids[random.Next(ids.Length)], random.Next(1, 8));
                if (ChestRewards.FreeSlots(bag) != free || ChestRewards.MissingSlots(bag, rewards) != Extra(bag, rewards))
                    throw new Exception("Inventory size mismatch in case " + test);
            }
        }
    }
}
'@
Add-Type -TypeDefinition ($rules + [Environment]::NewLine + $fixture)
[HeroesOfDragonland.InventorySystem.ReceiptChecks]::Run()
Write-Output 'M113 PASS: receipts, retained items, partial stacks, shared slots and 3000 seeded capacity checks.'
