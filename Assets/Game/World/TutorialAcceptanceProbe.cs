#if UNITY_EDITOR || DEBUG
using System;
using System.Linq;
using HeroesOfDragonland.Combat;
using HeroesOfDragonland.Interaction;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Player;
using HeroesOfDragonland.Presentation;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.World
{
    // Development-only offline traversal. Uses real moves, impacts, interactions and rewards.
    [DefaultExecutionOrder(200)]
    public sealed class TutorialAcceptanceProbe : MonoBehaviour
    {
        private TutorialFlow flow;
        private PlayerController player;
        private PlayerMovement movement;
        private MeleeAttack melee;
        private CombatDefense defense;
        private ParryDefense parry;
        private PlayerDodge dodge;
        private TargetLock targeting;
        private PlayerInteractor interactor;
        private TutorialFlow.Lesson last = (TutorialFlow.Lesson)(-1);
        private float entered;
        private bool began, success;
        private string screenshotPath, captureFolder;
        private int initialGold;
        private bool jumped, captured;

        internal void Bind(TutorialFlow tutorial) => flow = tutorial;
        private void Start()
        {
            Application.targetFrameRate = 60;
            player = flow.Stats.GetComponent<PlayerController>();
            var scout = player.GetComponentInChildren<CharacterVisual>();
            if (scout == null || !scout.GetComponentsInChildren<SkinnedMeshRenderer>()
                    .Any(renderer => renderer.enabled && renderer.sharedMesh != null && renderer.sharedMesh.name.Contains("Scout")))
                throw new InvalidOperationException("[TutorialCheck] FAIL Border Scout model is missing.");
            movement = player.GetComponent<PlayerMovement>();
            melee = player.GetComponent<MeleeAttack>();
            defense = player.GetComponent<CombatDefense>();
            dodge = player.GetComponent<PlayerDodge>();
            parry = player.GetComponent<ParryDefense>();
            targeting = player.GetComponent<TargetLock>();
            interactor = player.GetComponent<PlayerInteractor>();
            var args = Environment.GetCommandLineArgs();
            if (flow.TreeSize != 21 || !flow.Supplies.AtBase || flow.Supplies.Gold != 100 || flow.Supplies.Price != 40)
                throw new InvalidOperationException("[TutorialCheck] FAIL tree, base or wallet.");
            initialGold = flow.Supplies.Gold;
            flow.SkillPanel.SetOpen(true);
            if (!flow.SkillPanel.IsOpen) throw new Exception("[TutorialCheck] FAIL skills before first lesson");
            flow.Backpack.Open();
            if (flow.SkillPanel.IsOpen || !flow.Backpack.View.IsOpen) throw new Exception("[TutorialCheck] FAIL inventory over skills");
            flow.SkillPanel.SetOpen(true);
            if (!flow.SkillPanel.IsOpen || flow.Backpack.View.IsOpen || Time.timeScale != 1)
                throw new Exception("[TutorialCheck] FAIL skills over inventory");
            flow.Backpack.ToggleShop();
            if (!flow.Backpack.Shopping || flow.SkillPanel.IsOpen) throw new Exception("[TutorialCheck] FAIL shop over skills");
            flow.Backpack.Close();
            Debug.Log("[TutorialCheck] PASS free window switching before first lesson.");
            int folder = Array.IndexOf(args, "-hodrTutorialFrames");
            if (folder >= 0 && folder + 1 < args.Length && !Application.isBatchMode)
            {
                captureFolder = args[folder+1];
                if (HeroesOfDragonland.Profiles.LocalPlayerProfile.IsTestProfile)
                    HeroesOfDragonland.UI.L.Select(1);
            }
            int capture = Array.IndexOf(args, "-hodrTutorialScreenshot");
            if (capture >= 0 && capture + 1 < args.Length && !Application.isBatchMode) screenshotPath = args[capture + 1];
            if (Array.IndexOf(args, "-hodrTutorialSkip") >= 0)
            {
                success = true;
                flow.SetPanel(TutorialFlow.Panel.Pause);
                if (Time.timeScale != 0) throw new InvalidOperationException("[TutorialCheck] FAIL pause did not stop the arena.");
                SceneManager.sceneLoaded += ReturnAfterSkip;
                flow.RequestExit();
                flow.Skip();
            }
        }

        private void Update()
        {
            if (success || player == null) return;
            if (last != flow.Step)
            {
                last = flow.Step;
                entered = Time.unscaledTime;
                began = captured = false;
                Debug.Log("[TutorialCheck] " + last);
            }
            if (Time.unscaledTime - entered > 22)
            {
                enabled = false;
                Debug.LogError("[TutorialCheck] FAIL timed out at " + last);
                Application.Quit(1);
                return;
            }
            player.enabled = false;
            var bag = flow.Backpack;
            var panel = flow.SkillPanel;
            if (last == TutorialFlow.Lesson.Shop && !began)
            {
                player.GetComponent<WeaponArts>().Cancel();
                Approach(new Vector3(0, 0, 15), 1);
                bag.ToggleShop();
                if (bag.View.IsOpen) throw new Exception("[TutorialCheck] FAIL remote shop");
                Approach(new Vector3(3, 0, 10), 1.5f);
                began = true;
            }
            if (last == TutorialFlow.Lesson.Shop && !bag.Shopping)
            {
                bag.ToggleShop();
                if (bag.Shopping) bag.SelectOffer(flow.Supplies.Scroll);
                return;
            }
            if ((last == TutorialFlow.Lesson.Mana || last == TutorialFlow.Lesson.Specialize || last == TutorialFlow.Lesson.Level) && !panel.IsOpen)
            {
                panel.SetOpen(true);
                panel.Select(last == TutorialFlow.Lesson.Mana ? 3 : last == TutorialFlow.Lesson.Level ? flow.Reserve : flow.Specialization);
                return;
            }
            if (last == TutorialFlow.Lesson.Assign && !bag.View.IsOpen)
            {
                bag.Open();
                SelectItem(flow.Supplies.Scroll);
                return;
            }
            if ((last == TutorialFlow.Lesson.Chest || last == TutorialFlow.Lesson.CampLoot) && !bag.Browsing)
            {
                Approach(flow.Marker.position, 1.3f);
                if (interactor.TryInteract(out _) && bag.Browsing)
                {
                    bag.SelectChest(0);
                    entered = Time.unscaledTime;
                }
                return;
            }
            if (captureFolder != null && !captured)
            {
                if (Time.unscaledTime - entered < .42f) return;
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(captureFolder, last + ".png"));
                captured = true;
                return;
            }
            var marker = flow.Marker;
            switch (last)
            {
                case TutorialFlow.Lesson.Move: movement.Tick(Vector3.forward, false, Time.deltaTime); break;
                case TutorialFlow.Lesson.Look:
                    flow.ViewCamera.GetComponent<ThirdPersonCamera>().ApplyLook(new Vector2(45, 0), true, Time.deltaTime);
                    break;
                case TutorialFlow.Lesson.Jump:
                    movement.Tick(Vector3.zero, !jumped, Time.deltaTime);
                    jumped |= !movement.IsGrounded;
                    break;
                case TutorialFlow.Lesson.Switch:
                    targeting.Switch(1);
                    break;
                case TutorialFlow.Lesson.Lock:
                    Approach(marker.position, 1.5f);
                    flow.ViewCamera.transform.LookAt(marker.position + Vector3.up);
                    targeting.Toggle();
                    break;
                case TutorialFlow.Lesson.Light: Swing(marker.position, false); break;
                case TutorialFlow.Lesson.Heavy: Swing(marker.position, true); break;
                case TutorialFlow.Lesson.Dodge:
                    movement.Tick(Vector3.zero, false, Time.deltaTime);
                    dodge.TryDodge(Vector3.back);
                    break;
                case TutorialFlow.Lesson.Block:
                    Approach(marker.position, 1.6f);
                    defense.SetBlockIntent(true, false);
                    break;
                case TutorialFlow.Lesson.Parry:
                    defense.SetBlockIntent(false, false);
                    Approach(marker.position, 1.6f);
                    if (screenshotPath != null && flow.DefenseProgress > .5f)
                    {
                        ScreenCapture.CaptureScreenshot(screenshotPath);
                        screenshotPath = null;
                    }
                    if (flow.ParryNow) parry.TryStart(Vector3.forward);
                    break;
                case TutorialFlow.Lesson.Stamina:
                    if (!began)
                    {
                        began = true;
                        flow.Stats.TrySpendStamina(24);
                    }
                    break;
                case TutorialFlow.Lesson.Mana:
                    if (panel.GetComponent<UIDocument>().rootVisualElement.Q("SkillTree") == null)
                        throw new Exception("[TutorialCheck] FAIL missing tree");
                    panel.Learn();
                    if (flow.PracticeSkillLearned) panel.SetOpen(false);
                    break;
                case TutorialFlow.Lesson.Cast:
                    if (!began)
                    {
                        float mana = flow.Stats.CurrentMana;
                        flow.CastPracticeSkill();
                        began = flow.Stats.CurrentMana < mana;
                    }
                    break;
                case TutorialFlow.Lesson.Interact:
                    Approach(marker.position, 1.2f);
                    interactor.TryInteract(out _);
                    break;
                case TutorialFlow.Lesson.Chest:
                    if (!began) { bag.Close(); began = true; break; }
                    bag.TakeSelected();
                    if (bag.Browsing) bag.TakeAll();
                    break;
                case TutorialFlow.Lesson.Inventory:
                    bag.Open();
                    SelectItem(flow.TrainingWeapon);
                    break;
                case TutorialFlow.Lesson.Equip:
                    if (bag.View.DisplayedSlotCount != flow.Bag.SlotCount) throw new Exception("[TutorialCheck] FAIL slot count");
                    bag.RequestEquip();
                    if (flow.Gear.GetItem(EquipmentSlot.MainHand) == flow.TrainingWeapon) bag.Close();
                    break;
                case TutorialFlow.Lesson.Art:
                    Approach(marker.position, 1.45f);
                    var arts = player.GetComponent<WeaponArts>();
                    if (!arts.Busy) arts.TryStart(false, Vector3.forward, Vector3.forward);
                    break;
                case TutorialFlow.Lesson.Shop:
                    var offers = bag.GetComponent<UIDocument>().rootVisualElement.Q<ScrollView>("ShopOffers");
                    if (offers == null || offers.contentContainer.childCount < 100) throw new Exception("[TutorialCheck] FAIL full shop catalog");
                    bag.RequestTrade();
                    bag.RequestTrade();
                    if (flow.Bag.GetAmount(flow.Supplies.Scroll.Id) == 0) break;
                    if (flow.Supplies.Gold != initialGold - flow.Supplies.Price || flow.Bag.GetAmount(flow.Supplies.Scroll.Id) != 1)
                        throw new Exception("[TutorialCheck] FAIL shop debit");
                    Debug.Log("[TutorialCheck] PASS real shop, offers " + offers.contentContainer.childCount);
                    bag.Close();
                    break;
                case TutorialFlow.Lesson.Assign:
                    if (!bag.AssignSelectedToQuickSlot() || !flow.Supplies.Assigned) throw new Exception("[TutorialCheck] FAIL quick slot");
                    bag.Close();
                    break;
                case TutorialFlow.Lesson.Travel:
                    movement.Tick(Vector3.zero, false, Time.deltaTime);
                    flow.Travel();
                    if (flow.Step != last && (flow.Supplies.Assigned || flow.Bag.GetAmount(flow.Supplies.Scroll.Id) != 0 ||
                        Vector3.Distance(player.transform.position, flow.Landing) > .1f))
                        throw new Exception("[TutorialCheck] FAIL tower travel");
                    break;
                case TutorialFlow.Lesson.Camp:
                    if (!began)
                    {
                        began = true;
                        var equipment = player.GetComponent<CharacterEquipmentVisual>();
                        var sword = equipment != null ? equipment.GetVisual(EquipmentSlot.MainHand) : null;
                        if (sword == null || sword.name != "PV_IronSword(Clone)")
                            throw new InvalidOperationException("[TutorialCheck] FAIL equipped training sword model is missing.");
                        var rig = player.GetComponentInChildren<CharacterVisual>();
                        if (sword.transform.parent != rig.GetSocket(CharacterSocket.RightHand))
                            throw new InvalidOperationException("[TutorialCheck] FAIL training sword is not held in the right hand.");
                        var chest = GameObject.Find("Training chest").GetComponent<LootChest>();
                        if (chest.Revision != 1)
                            throw new InvalidOperationException("[TutorialCheck] FAIL training chest awarded more than once.");
                        Debug.Log("[TutorialCheck] PASS single training chest claim and IronSword in hand.");
                    }
                    foreach (var enemy in flow.PracticeCamp.Enemies)
                        if (!enemy.GetComponent<HeroesOfDragonland.Stats.CharacterStats>().IsDead)
                        {
                            if (!enemy.GetComponentsInChildren<SkinnedMeshRenderer>().Any(renderer =>
                                renderer.enabled && renderer.sharedMesh != null && renderer.sharedMesh.name.Contains("TimberWolf")))
                                throw new InvalidOperationException("[TutorialCheck] FAIL camp wolf model is missing.");
                            Swing(enemy.transform.position, false);
                            break;
                        }
                    break;
                case TutorialFlow.Lesson.CampLoot:
                    if (flow.Supplies.Gold != initialGold - flow.Supplies.Price + flow.Supplies.CampGold)
                        throw new Exception("[TutorialCheck] FAIL camp gold");
                    var reward = flow.PracticeCamp.SpawnedChest;
                    var lid = reward.transform.Find("Production visual/CampChest_Lid");
                    if (lid == null || lid.GetComponent<MeshRenderer>() is not { enabled: true })
                        throw new InvalidOperationException("[TutorialCheck] FAIL camp chest model is missing.");
                    Approach(reward.InteractionPoint, 1.4f);
                    var closedRotation = lid.localRotation;
                    long beforeLoot = flow.Bag.Revision;
                    if (flow.Busy) break;
                    bag.TakeAll();
                    if (bag.Browsing) break;
                    if (!reward.IsOpen || flow.Bag.Revision <= beforeLoot || reward.Revision != 1 || Quaternion.Angle(closedRotation, lid.localRotation) < 30)
                        throw new InvalidOperationException("[TutorialCheck] FAIL camp chest did not grant loot.");
                    Debug.Log("[TutorialCheck] PASS Border Scout, Timber Wolf and modeled camp chest with collectible loot.");
                    break;
                case TutorialFlow.Lesson.Level:
                    panel.Learn();
                    if (flow.MagicPoints == 2) panel.SetOpen(false);
                    break;
                case TutorialFlow.Lesson.Specialize:
                    panel.Learn();
                    if (flow.Specialized) throw new Exception("[TutorialCheck] FAIL missing confirmation");
                    panel.Learn();
                    if (!flow.Specialized || flow.MagicPoints != 2 || flow.Progression.Level != 4)
                        throw new Exception("[TutorialCheck] FAIL magic branch");
                    panel.SetOpen(false);
                    Debug.Log("[TutorialCheck] PASS skill tree, rank and specialization confirmation.");
                    break;
                case TutorialFlow.Lesson.Gate:
                case TutorialFlow.Lesson.King:
                    Swing(marker.position, false);
                    break;
                case TutorialFlow.Lesson.Finished:
                    success = true;
                    SceneManager.sceneLoaded += ReturnAfterVictory;
                    TutorialProgress.ReturnToMenu();
                    break;
            }
        }

        private void SelectItem(ItemDefinition item)
        {
            for (int i = 0; i < flow.Bag.SlotCount; i++)
                if (flow.Bag.GetSlot(i).ItemId == item.Id) { flow.Backpack.SelectInventory(i); return; }
            throw new Exception("[TutorialCheck] FAIL missing " + item.Id);
        }

        private static void ReturnAfterSkip(Scene scene, LoadSceneMode mode)
        {
            SceneManager.sceneLoaded -= ReturnAfterSkip;
            CheckMenu(scene);
            Debug.Log("[TutorialCheck] PASS pause, skip and return to main menu.");
            Application.Quit();
        }

        private static void ReturnAfterVictory(Scene scene, LoadSceneMode mode)
        {
            SceneManager.sceneLoaded -= ReturnAfterVictory;
            CheckMenu(scene);
            Debug.Log("[TutorialCheck] PASS all 27 lessons, offline King victory and return to main menu.");
            Application.Quit();
        }

        private static void CheckMenu(Scene scene)
        {
            if (scene.path != HeroesOfDragonland.Multiplayer.MenuSessionRoute.MenuPath || Time.timeScale != 1)
                throw new InvalidOperationException("[TutorialCheck] FAIL main menu did not resume correctly.");
        }

        private void Swing(Vector3 position, bool heavy)
        {
            if (melee.IsBusy) return;
            Approach(position, 1.35f);
            if (heavy) melee.TryHeavyAttack(Vector3.forward);
            else melee.TryAttack(Vector3.forward);
        }

        private void Approach(Vector3 point, float distance)
        {
            var capsule = player.GetComponent<CharacterController>();
            capsule.enabled = false;
            player.transform.SetPositionAndRotation(new Vector3(point.x, .015f, point.z - distance), Quaternion.identity);
            capsule.enabled = true;
            Physics.SyncTransforms();
        }
    }
}
#endif
