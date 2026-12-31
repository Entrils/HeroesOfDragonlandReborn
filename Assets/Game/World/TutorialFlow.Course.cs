using HeroesOfDragonland.Abilities;
using HeroesOfDragonland.Interaction;
using UnityEngine.UIElements;
using HeroesOfDragonland.Combat;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Multiplayer;
using HeroesOfDragonland.Player;
using HeroesOfDragonland.Skills;
using HeroesOfDragonland.Stats;
using HeroesOfDragonland.UI;
using UnityEngine;

namespace HeroesOfDragonland.World
{
    public sealed partial class TutorialFlow
    {
        [SerializeField] private MatchBalanceConfig balance;
        [SerializeField] private ItemDefinition scroll;
        [SerializeField] private TeamSpawnArea home;
        private const int Fire = 3;
        private CharacterStats secondTarget;
        private CharacterController motor;
        private TutorialArena arena;
        private LocalGameplayInputGate inputGate;
        private AbilityCaster caster;
        private WeaponArts arts;
        private bool airborne;
        private int reserve, specialization;
        internal TutorialSupplies Supplies { get; private set; }
        internal string CastKey => SkillHotbar.KeyHint(skills, Fire);
        internal int Reserve => reserve;
        internal int Specialization => specialization;
        internal string SpecializationName => skills.Specialization?.DisplayName ?? "Session skills";
        internal bool CanInteract => Step != Lesson.Finished && OpenPanel == Panel.None && Stats && !Stats.IsDead;
        internal bool Busy => melee.IsBusy || arts.Busy || caster.IsCasting || dodge.IsBusy || defense.ActionsBlocked || parry.IsBusy || player.LocalBow.Drawing;
        internal bool HasTower => arena && arena.Tower;
        internal InventoryEquipmentPresenter Backpack { get; private set; }
        internal SessionSkillsPanel SkillPanel { get; private set; }
        internal bool WindowOpen => SkillPanel.IsOpen || Backpack.View.IsOpen;
        private GameplayHudView hud;
        private UIDocument[] documents;
        private int spentBeforeCamp;
        private int Spent => Progression.Level - skills.SkillPoints;
        internal int MagicPoints => skills.InvestedPoints(SkillBranch.Magic);
        internal bool Specialized => skills.Specialization != null;
        internal Vector3 Landing => arena.Landing;
        internal int TreeSize => skills.NodeCount;
        internal bool HasControl => !canSave || (player.enabled && UnityEngine.Cursor.lockState == CursorLockMode.Locked);
        internal float Distance => Marker ? PlanarDistance(player.transform.position, Marker.position) : 0;
        internal CharacterStats TargetStats => Marker ? Marker.GetComponent<CharacterStats>() : null;

        private void StartCourse()
        {
            arena = GetComponent<TutorialArena>();
            motor = player.GetComponent<CharacterController>();
            caster = player.GetComponent<AbilityCaster>();
            caster.Presentation += SpellCue;
            arts = player.GetComponent<WeaponArts>();
            inputGate = gameObject.AddComponent<LocalGameplayInputGate>();
            secondTarget = Instantiate(trainingTarget, trainingTarget.transform.position + Vector3.right * 2,
                trainingTarget.transform.rotation);
            secondTarget.name = "Practice dummy II";
            secondTarget.gameObject.SetActive(false);
            Supplies = new TutorialSupplies(this, home, balance, scroll);
            player.InputGate = inputGate;
            Backpack = GetComponentInChildren<InventoryEquipmentPresenter>();
            SkillPanel = GetComponentInChildren<SessionSkillsPanel>();
            hud = GetComponentInChildren<GameplayHudView>();
            documents = GetComponentsInChildren<UIDocument>();
            Backpack.BindOffline(Supplies, inputGate);
            SkillPanel.BindOffline(skills, inputGate, Backpack.View, () => CanInteract, Show);
            player.GetComponent<PlayerInteractor>().BrowseChest = Backpack.BrowseOffline;
            hud.Offline = true;
            hud.SetMatch("", L.Tr("Training grounds"), "");
            hud.SetLocal(true);
            Bag.LootReceived += hud.ShowLoot;
            for (int i = 0; i < skills.NodeCount; i++)
            {
                var node = skills.GetDefinition(i);
                if (node.Branch != SkillBranch.Magic) continue;
                if (node.Effect == SkillEffect.Mana) reserve = i;
                if (node.IsSpecialization) specialization = i;
            }
        }

        private void SpellCue(AbilityDefinition definition, AbilityCue cue, Vector3 origin, Vector3 direction, uint id)
        {
            if (Step == Lesson.Cast && cue == AbilityCue.Released && definition == PracticeSkill.Ability)
                Advance(L.Tr("Mana spent · It regenerates over time."));
        }

        private void SetWindowsVisible(bool visible)
        {
            if (!visible)
            {
                Backpack.Close();
                SkillPanel.SetOpen(false);
            }
            foreach (var doc in documents)
                doc.rootVisualElement.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void LateUpdate()
        {
            if (!hud || !CanInteract) return;
            hud.SetIdentity(L.Tr("Lvl") + " " + Progression.Level);
            hud.SetHealth(Stats.CurrentHealth, Stats.MaxHealth);
            hud.SetMana(Stats.CurrentMana, Stats.MaxMana);
            hud.SetStamina(Stats.CurrentStamina, Stats.MaxStamina);
            hud.SetExperience(Progression.CurrentXP, Progression.XPRequiredForNextLevel, Progression.IsMaximumLevel);
            hud.Gold.SetBalance(Supplies.Gold);
            hud.SetActiveSkills(skills);
            var quick = Supplies.Slots.Selected;
            hud.SetQuickItem(quick.SlotCount, quick.Index, quick.Item?.DisplayName, quick.Quantity, quick.Item);
            hud.SetTacticalState(Supplies.Remaining, 0);
        }

        private void ReadItems()
        {
            var slots = Supplies.Slots;
            if (PlayerBindings.Pressed(PlayerControl.PreviousSlot)) slots.SelectPrevious();
            else if (PlayerBindings.Pressed(PlayerControl.NextSlot)) slots.SelectNext();
            if (Supplies.Assigned && PlayerBindings.Pressed(PlayerControl.UseSlot)) Travel();
            else Supplies.ReadPotions(Show);
        }

        internal void Travel()
        {
            if (!CanInteract || WindowOpen || !HasTower) return;
            if (Time.time < Supplies.ScrollReadyAt) { Show(L.Tr("Item is on cooldown.")); return; }
            if (!Supplies.Travel(arena.Landing, Busy)) { Show(L.Tr("Finish your action and stand on solid ground.")); return; }
            targeting.Unlock();
            if (Step == Lesson.Travel) Advance();
        }

        private void PracticeLevel()
        {
            if (!Progression.IsMaximumLevel)
                Progression.TryAddExperience(Progression.XPRequiredForNextLevel - Progression.CurrentXP,
                    Progression.SessionId, "practice-bonus-" + Progression.Level, out _);
        }

        internal bool NeedsSupplies =>
            (Step is Lesson.Equip or Lesson.Art && Gear.GetItem(EquipmentSlot.MainHand) != trainingWeapon && Bag.GetAmount(trainingWeapon.Id) == 0) ||
            (Step is Lesson.Shop or Lesson.Assign or Lesson.Travel && Bag.GetAmount(scroll.Id) == 0 && Supplies.Gold < Supplies.Price);

        internal void Restock()
        {
            if (OpenPanel != Panel.Pause || !NeedsSupplies) return;
            bool full = false;
            if (Step is Lesson.Equip or Lesson.Art) full = !Bag.TryAdd(trainingWeapon);
            else Supplies.FundScroll();
            SetPanel(Panel.None);
            Show(full ? L.Tr("Bag full.") : L.Tr("Training supplies"));
        }

        private void CheckTrainingGoals()
        {
            switch (Step)
            {
                case Lesson.Mana:
                    if (PracticeSkillLearned) Advance();
                    else if (skills.SkillPoints == 0 && !WindowOpen)
                    {
                        if (Progression.IsMaximumLevel) { Advance(); Advance(); }
                        else PracticeLevel();
                    }
                    break;
                case Lesson.Inventory:
                    if (Backpack.View.IsOpen && !Backpack.Browsing && !Backpack.Shopping) Advance();
                    break;
                case Lesson.Equip:
                case Lesson.Art:
                    if (Gear.GetItem(EquipmentSlot.MainHand) == trainingWeapon)
                    {
                        if (Step == Lesson.Equip) Advance();
                    }
                    else if (!WindowOpen && Step == Lesson.Art) Step = Lesson.Equip;
                    break;
                case Lesson.Shop:
                case Lesson.Assign:
                case Lesson.Travel:
                    if (Bag.GetAmount(scroll.Id) == 0)
                        Step = Lesson.Shop;
                    else if (Step == Lesson.Shop) Advance();
                    else if (Step == Lesson.Assign && Supplies.Assigned) Advance();
                    else if (Step == Lesson.Travel && !Supplies.Assigned) Step = Lesson.Assign;
                    break;
                case Lesson.Level:
                    if (Spent > spentBeforeCamp || Progression.IsMaximumLevel && skills.SkillPoints == 0) Advance();
                    else if (skills.SkillPoints == 0 && !WindowOpen) PracticeLevel();
                    break;
                case Lesson.Specialize:
                    if (Specialized || skills.SkillPoints == 0) Advance(L.Tr(SpecializationName));
                    break;
            }
        }
    }
}
