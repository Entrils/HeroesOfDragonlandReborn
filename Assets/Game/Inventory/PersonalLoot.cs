using System;

namespace HeroesOfDragonland.InventorySystem
{
    // One instance per avatar per chest. Indexes are valid only for a particular revision.
    internal sealed class PersonalLoot
    {
        internal const int Browse = -2;
        internal const int All = -1;
        internal int Revision { get; private set; }
        internal InventorySlot[] Slots { get; private set; }
        private bool busy;
#if UNITY_EDITOR || DEBUG
        internal readonly string AuditId = Guid.NewGuid().ToString("N");
        internal long Generated;
#endif

        internal PersonalLoot(InventorySlot[] roll)
        {
            Slots = roll;
        }

        internal bool CanTake(int index, int revision)
        {
            return !busy && Slots.Length > 0 && revision == Revision && index >= All && index < Slots.Length;
        }

        // Deposit invokes commit before inventory observers. A refusal leaves this roll intact.
        internal bool TryTake(int index, int revision, Func<InventorySlot[], Action, bool> deposit)
        {
            if (!CanTake(index, revision)) return false;
            busy = true;
            try
            {
                var offered = index == All ? Slots : new[] { Slots[index] };
                return deposit(offered, () =>
                {
                    if (index == All) Slots = Array.Empty<InventorySlot>();
                    else
                    {
                        var next = new InventorySlot[Slots.Length - 1];
                        Array.Copy(Slots, next, index);
                        Array.Copy(Slots, index + 1, next, index, next.Length - index);
                        Slots = next;
                    }
                    Revision++;
                });
            }
            finally { busy = false; }
        }
    }
}
