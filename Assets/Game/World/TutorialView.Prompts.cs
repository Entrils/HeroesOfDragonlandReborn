using HeroesOfDragonland.Player;
using HeroesOfDragonland.UI;

namespace HeroesOfDragonland.World
{
    public sealed partial class TutorialView
    {
        private static readonly (string Title, string Prompt)[] Prompts =
        {
            (L.Source("Move to the marker"), ""),
            (L.Source("Look around"), L.Source("Move the mouse to rotate the camera.")),
            (L.Source("Jump"), ""),
            (L.Source("Lock onto the dummy"), ""),
            (L.Source("Switch targets"), ""),
            (L.Source("Land a light attack"), ""),
            (L.Source("Land a heavy attack"), ""),
            (L.Source("Dodge"), ""),
            (L.Source("Block a strike"), ""),
            (L.Source("Parry a strike"), ""),
            (L.Source("Recover stamina"), L.Source("Dodge if the bar is full, then pause to recover stamina.")),
            (L.Source("Fire Projectile"), ""),
            (L.Source("Spend mana"), ""),
            (L.Source("Interact with the lever"), ""),
            (L.Source("Open a chest"), ""),
            (L.Source("Inspect your inventory"), ""),
            (L.Source("Equip your sword"), L.Source("Select the sword in your bag and choose Equip.")),
            (L.Source("Weapon art"), ""),
            (L.Source("Base shop"), ""),
            (L.Source("Assign to quick slot"), ""),
            (L.Source("Watchtower"), ""),
            (L.Source("Clear the neutral camp"), L.Source("Defeat the camp guard. Camps award XP and leave loot.")),
            (L.Source("Loot the camp chest"), ""),
            (L.Source("Spend a level-up point"), ""),
            (L.Source("Specialization"), ""),
            (L.Source("Breach the fortress"), L.Source("Attack the enemy gate to open a path to its King.")),
            (L.Source("Defeat the enemy King"), L.Source("Get through the breach and defeat the King to win."))
        };

        private string CurrentPrompt(TutorialFlow.Lesson step, string fallback)
        {
            string Key(PlayerControl action)
            {
                string label = PlayerBindings.Hint(action);
                string key = PlayerBindings.Binding(action, 0);
                if (string.IsNullOrEmpty(key)) key = PlayerBindings.Binding(action, 1);
                return key is { Length: 1 } && key[0] is >= 'A' and <= 'Z' && key != label
                    ? key + " (" + label + ")" : label;
            }
            if (flow.NeedsSupplies)
                return L.Format("Need a replacement? Press {0} and choose Training supplies.", Key(PlayerControl.Menu));
            return step switch
            {
                TutorialFlow.Lesson.Move => L.Format("{0} / {1} / {2} / {3} · Follow the gold marker.", Key(PlayerControl.Forward), Key(PlayerControl.Left), Key(PlayerControl.Back), Key(PlayerControl.Right)),
                TutorialFlow.Lesson.Jump => L.Format("Jump with {0} and land in the courtyard.", Key(PlayerControl.Jump)),
                TutorialFlow.Lesson.Switch => L.Format("Press {0} or {1} to lock onto the second dummy.", Key(PlayerControl.TargetLeft), Key(PlayerControl.TargetRight)),
                TutorialFlow.Lesson.Lock => L.Format("Aim at the dummy and press {0}.", Key(PlayerControl.Lock)),
                TutorialFlow.Lesson.Light => L.Format("Move into reach and press {0}.", Key(PlayerControl.Light)),
                TutorialFlow.Lesson.Heavy => L.Format("Press {0}. Heavy attacks hit harder and use more stamina.", Key(PlayerControl.Heavy)),
                TutorialFlow.Lesson.Dodge => L.Format("Press {0}. Hold a movement key to choose a direction.", Key(PlayerControl.Dodge)),
                TutorialFlow.Lesson.Block => L.Format("Face the guard and hold {0}.", Key(PlayerControl.Block)),
                TutorialFlow.Lesson.Parry => L.Format("Face the guard and press {0} just before impact.", Key(PlayerControl.Parry)),
                TutorialFlow.Lesson.Mana => L.Format("Open skills with {0} and learn Fire Projectile.", Key(PlayerControl.Skills)),
                TutorialFlow.Lesson.Cast => L.Format("Stand still and press {0} to cast Fire Projectile.", flow.CastKey),
                TutorialFlow.Lesson.Art => L.Format("Use your sword technique with {0}.", Key(PlayerControl.WeaponArt)),
                TutorialFlow.Lesson.Shop => flow.Supplies.AtBase ? L.Format("Press {0} and buy a Watchtower Scroll for {1} gold.", Key(PlayerControl.Shop), flow.Supplies.Price)
                    : L.Tr("Return to your base to trade."),
                TutorialFlow.Lesson.Assign => L.Format("Open your bag with {0}, select the scroll and assign it with {1}.", Key(PlayerControl.Inventory), Key(PlayerControl.AssignSlot)),
                TutorialFlow.Lesson.Travel => L.Format("Press {0} to travel to the blue watchtower.", Key(PlayerControl.UseSlot)),
                TutorialFlow.Lesson.Specialize => L.Format("Press {0}. Invest two points in one branch and confirm a specialization, or spend your remaining points.", Key(PlayerControl.Skills)),
                TutorialFlow.Lesson.Interact => L.Format("Approach the lever and press {0}.", Key(PlayerControl.Interact)),
                TutorialFlow.Lesson.Chest or TutorialFlow.Lesson.CampLoot => L.Format("Open the chest with {0}. Take the loot one stack at a time or all at once.", Key(PlayerControl.Interact)),
                TutorialFlow.Lesson.Inventory => L.Format("Press {0} to open the bag and inspect the sword.", Key(PlayerControl.Inventory)),
                TutorialFlow.Lesson.Equip => "[" + Key(PlayerControl.Inventory) + "]  " + L.Tr(fallback),
                TutorialFlow.Lesson.Level => L.Format("Press {0} and spend a skill point. Try Mana Reserve in Magic.", Key(PlayerControl.Skills)),
                _ => L.Tr(fallback)
            };
        }

    }
}
