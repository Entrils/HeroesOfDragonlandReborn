namespace HeroesOfDragonland.Items
{
    // Serialized values: preserve these numbers when adding future slots.
    public enum EquipmentSlot { None = 0, MainHand = 1, OffHand = 2, Head = 3, Chest = 4, Hands = 5, Legs = 6,
        Shoulders = 7, Boots = 8, Ring1 = 9, Ring2 = 10 } // 11 was the retired quiver slot.

    public static class EquipmentSlots
    {
        public const int Count = (int)EquipmentSlot.Ring2;
        public static bool IsValid(EquipmentSlot slot) => slot >= EquipmentSlot.MainHand && (int)slot <= Count;
    }
}
