$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../Assets/Game'
function Read-ShopSource([string]$path) {
    Get-Content -Raw -Encoding UTF8 (Join-Path $root $path)
}

# Run the shipped store logic with one physical slot and no Unity or Fusion dependencies.
$shop = Read-ShopSource 'Inventory/BaseShop.cs'
$types = Read-ShopSource 'Items/ItemTypes.cs'
$category = [regex]::Match($types, 'public enum ItemCategory\s*\{[^}]+\}').Value
$rarity = [regex]::Match($types, 'public enum ItemRarity\s*\{[^}]+\}').Value
$slots = [regex]::Match((Read-ShopSource 'Items/EquipmentSlot.cs'), 'public enum EquipmentSlot\s*\{[^}]+\}').Value
$checks = @"
namespace HeroesOfDragonland.Items
{
    $category
    $rarity
    $slots
    internal class ItemDefinition
    {
        internal int Enchantment, Value;
        internal bool IsQuiver;
        internal ItemRarity Rarity;
        internal EquipmentSlot EquipmentSlot;
        internal ItemCategory Category;
    }
}
namespace HeroesOfDragonland.InventorySystem
{
    internal sealed class Inventory
    {
        internal ItemDefinition Entry = new ItemDefinition();
        internal int SlotCount = 1, Count;
        internal string ItemId;
        internal bool TryResolveItem(string id, out ItemDefinition item)
        { item = Entry; return id == "test"; }
        internal Inventory GetSlot(int slot)
        { if (slot != 0) throw new Exception("bad slot"); return this; }
        internal bool TryExchange(int slot, string id, Action commit)
        {
            if (slot != -1 || Count >= 2) return false;
            ItemId = id; Count++; commit(); return true;
        }
        internal bool TryConsumeAt(int slot, Action commit)
        {
            if (slot != 0 || Count == 0) return false;
            if (--Count == 0) ItemId = null;
            commit(); return true;
        }
    }
    public static class ShopChecks
    {
        private static void Check(bool ok, string label)
        { if (!ok) throw new Exception(label); }
        public static int CheckItem(int category, int rarity, int slot, int value, bool quiver)
        {
            var item = new ItemDefinition { Category = (ItemCategory)category, Rarity = (ItemRarity)rarity,
                EquipmentSlot = (EquipmentSlot)slot, Value = value, IsQuiver = quiver };
            int price = BaseShop.Price(item);
            Check(price > 0 && BaseShop.Resale(item) > 0 && BaseShop.Resale(item) == Math.Min(100, price / 2), "catalog price");
            bool listed = BaseShop.Stocks(item);
            Check(listed == (category == 2 || category == 4 || (slot != 0 && rarity <= 1)), "stock limits");
            item.Enchantment = 1;
            Check(!BaseShop.Stocks(item), "no generated variants for purchase");
            return listed ? price : 0;
        }
        public static void Run()
        {
            var bag = new Inventory();
            bag.Entry.Category = ItemCategory.Consumable;
            int gold = 100, commits = 0;
            Action<int> save = value => { gold = value; commits++; };
            Check(BaseShop.Trade(bag, -1, "test", 19, save) == TradeResult.InsufficientGold, "insufficient gold");
            Check(BaseShop.Trade(bag, -1, "unknown", gold, save) == TradeResult.NotForSale, "unknown ID");
            Check(BaseShop.Trade(bag, -1, "test", gold, save) == TradeResult.Bought && gold == 80, "zero-value potion fallback");
            Check(BaseShop.Trade(bag, -1, "test", gold, save) == TradeResult.Bought && gold == 60, "add to stack");
            Check(BaseShop.Trade(bag, -1, "test", gold, save) == TradeResult.Full && gold == 60 && bag.Count == 2, "full bag");
            Check(BaseShop.Trade(bag, -2, "test", gold, save) == TradeResult.Stale, "invalid negative slot");
            Check(BaseShop.Trade(bag, 1, "test", gold, save) == TradeResult.Stale, "out of range");
            Check(BaseShop.Trade(bag, 0, "test", int.MaxValue, save) == TradeResult.Unavailable, "overflow rejected");
            bag.ItemId = "other";
            Check(BaseShop.Trade(bag, 0, "test", gold, save) == TradeResult.Stale && commits == 2, "slot identity");
            bag.ItemId = "test";
            Check(BaseShop.Trade(bag, 0, "test", gold, save) == TradeResult.Sold && bag.Count == 1 && gold == 70, "sell one");
            bag.Entry.Category = ItemCategory.Weapon;
            bag.Entry.EquipmentSlot = EquipmentSlot.MainHand;
            bag.Entry.Rarity = ItemRarity.Legendary;
            bag.Entry.Value = 1001;
            Check(BaseShop.Trade(bag, -1, "test", 5000, save) == TradeResult.NotForSale, "loot-only weapon");
            Check(BaseShop.Trade(bag, 0, "test", gold, save) == TradeResult.Sold && gold == 170, "loot resale cap");
            Check(BaseShop.Trade(bag, 0, "test", gold, save) == TradeResult.Stale && commits == 4, "cannot sell empty slot");
        }
    }
}
"@
Add-Type -TypeDefinition ($shop + [Environment]::NewLine + $checks)
[HeroesOfDragonland.InventorySystem.ShopChecks]::Run()

$catalog = Read-ShopSource 'Data/Items/TestItemCatalog.asset'
$ids = @{}
foreach ($entry in [regex]::Matches($catalog, '(?m)^  - \{fileID: 11400000, guid: (\w+)')) {
    $ids.Add($entry.Groups[1].Value, $true)
}
$total = $ids.Count
$listed = 0
$offers = @{}
foreach ($asset in Get-ChildItem (Join-Path $root 'Data') -Recurse -Filter '*.asset') {
    $data = Get-Content -Raw -Encoding UTF8 -LiteralPath $asset.FullName
    $id = [regex]::Match($data, '(?m)^  id: ([0-9a-f]{32})').Groups[1].Value
    if (!$ids.ContainsKey($id)) { continue }
    # Older miscellaneous items omit the slot, which defaults to EquipmentSlot.None.
    $fields = @{ equipmentSlot = 0 }
    foreach ($number in [regex]::Matches($data, '(?m)^  (category|rarity|equipmentSlot|value): (\d+)')) {
        $fields[$number.Groups[1].Value] = [int]$number.Groups[2].Value
    }
    if ($fields.Count -ne 4) { throw "Missing item data $id" }
    $price = [HeroesOfDragonland.InventorySystem.ShopChecks]::CheckItem($fields.category, $fields.rarity, $fields.equipmentSlot, $fields.value, ($data -match '(?m)^  isQuiver: 1\r?$'))
    if ($price -gt 0) { $listed++; $offers.Add($asset.BaseName, $price) }
    $ids.Remove($id)
}
if ($ids.Count -gt 0 -or $listed -eq 0) { throw "Missing catalog assets: $($ids.Keys)" }
Write-Output "M117 PASS: $listed offers from $total items, prices, sales, full stack, slot mismatch and overflow."
