using HeroesOfDragonland.Player;
using HeroesOfDragonland.Combat;
using HeroesOfDragonland.UI;
using UnityEngine;

namespace HeroesOfDragonland.World
{
    public sealed class TutorialView : MonoBehaviour
    {
        private static readonly (string Title, string Prompt)[] Prompts =
        {
            (L.Source("Move to the marker"), ""),
            (L.Source("Look around"), L.Source("Move the mouse to rotate the camera.")),
            (L.Source("Lock onto the dummy"), ""),
            (L.Source("Land a light attack"), ""),
            (L.Source("Land a heavy attack"), ""),
            (L.Source("Dodge"), ""),
            (L.Source("Block a strike"), ""),
            (L.Source("Parry a strike"), ""),
            (L.Source("Recover stamina"), L.Source("Dodge if the bar is full, then pause to recover stamina.")),
            (L.Source("Spend mana"), ""),
            (L.Source("Interact with the lever"), ""),
            (L.Source("Open a chest"), ""),
            (L.Source("Inspect your inventory"), ""),
            (L.Source("Equip your sword"), L.Source("Choose Equip sword in the bag.")),
            (L.Source("Clear the neutral camp"), L.Source("Defeat the camp guard. Camps award XP and leave loot.")),
            (L.Source("Loot the camp chest"), ""),
            (L.Source("Spend a level-up point"), ""),
            (L.Source("Breach the fortress"), L.Source("Attack the enemy gate to open a path to its King.")),
            (L.Source("Defeat the enemy King"), L.Source("Get through the breach and defeat the King to win."))
        };

        private TutorialFlow flow;
        private GUIStyle title, text, centered;
        private void Awake() => flow = GetComponent<TutorialFlow>();

        private void OnGUI()
        {
#if UNITY_EDITOR || DEBUG
            if (ClosedAlphaFeedbackMenu.CapturesInput) return;
#endif
            if (Application.isBatchMode || flow.Stats == null) return;
            using var theme = DragonlandMenuSkin.Use();
            title ??= new GUIStyle(GUI.skin.label) { fontSize = 21, fontStyle = FontStyle.Bold, wordWrap = true };
            text ??= new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true };
            title.font = text.font = L.GUIFont();
            centered ??= new GUIStyle(text) { alignment = TextAnchor.MiddleCenter };
            float width = Mathf.Min(510, Screen.width - 28);
            if (flow.Step == TutorialFlow.Lesson.Finished)
            {
                GUILayout.BeginArea(new Rect((Screen.width - width) * .5f, Screen.height * .3f, width, 155), GUI.skin.box);
                GUILayout.Label(L.Tr("Training complete"), title);
                GUILayout.Label(L.Tr("The enemy King fell. Your team wins."), text);
                if (GUILayout.Button(L.Tr("Return to main menu"), GUILayout.Height(36))) TutorialProgress.ReturnToMenu();
                GUILayout.EndArea();
                return;
            }

            GUILayout.BeginArea(new Rect(14, 14, width, 134), GUI.skin.box);
            var lesson = Prompts[(int)flow.Step];
            GUILayout.Label(L.Tr(lesson.Title), title);
            GUILayout.Label(CurrentPrompt(flow.Step, lesson.Prompt), text);
            GUILayout.Label(PlayerBindings.Hint(PlayerControl.Menu) + " · Pause training");
            GUILayout.EndArea();

            DrawResources();
            if (flow.OpenPanel == TutorialFlow.Panel.None)
            {
                DrawMarker();
                DrawWeaponArts();
                var cue = flow.DefenseCue;
                if (cue.Length > 0)
                {
                    var box = new Rect((Screen.width - width) * .5f, Screen.width < 830 ? 273 : 155, width, 35);
                    GUI.Box(box, "");
                    var tint = GUI.color;
                    GUI.color = new Color(1, .65f, .18f);
                    GUI.DrawTexture(new Rect(box.x + 4, box.yMax - 6, (box.width - 8) * flow.DefenseProgress, 3), Texture2D.whiteTexture);
                    GUI.color = tint;
                    GUI.Label(box, cue, centered);
                }
            }
            else DrawPanel(width);

            if (flow.Feedback.Length > 0)
                GUI.Box(new Rect((Screen.width - width) * .5f, Screen.height - 78, width, 36), flow.Feedback, centered);
        }

        private void DrawWeaponArts()
        {
            if (!flow.Stats.TryGetComponent<WeaponArts>(out var arts)) return;
            var main = arts.Equipped(false);
            var shield = arts.Equipped(true);
            float x = Screen.width * .5f - (main.Art != WeaponArt.None && shield.Art != WeaponArt.None ? 68 : 33);
            float y = Screen.height - (flow.Feedback.Length > 0 ? 172 : 100);
            void Draw(WeaponArtRules rule, bool offhand)
            {
                if (rule.Art == WeaponArt.None || !ForgeIcons.ArtSheet) return;
                GUI.Box(new Rect(x, y, 66, 86), "");
                var cell = new Rect(x + 6, y + 6, 54, 54);
                var color = GUI.color;
                float remaining = arts.Remaining(offhand);
                if (!arts.Affordable(rule) || remaining > 0) GUI.color = new Color(.42f, .42f, .42f);
                GUI.DrawTextureWithTexCoords(cell, ForgeIcons.ArtSheet, ForgeIcons.ArtRect(rule.Art));
                GUI.color = color;
                if (remaining > 0) GUI.Label(cell, Mathf.CeilToInt(remaining).ToString(), centered);
                var key = offhand ? PlayerControl.ShieldArt : PlayerControl.WeaponArt;
                GUI.Label(new Rect(x, y + 60, 66, 21), PlayerBindings.Hint(key), centered);
                x += 70;
            }
            Draw(main, false);
            Draw(shield, true);
        }

        private static string CurrentPrompt(TutorialFlow.Lesson step, string fallback)
        {
            string Key(PlayerControl action) => PlayerBindings.Hint(action);
            return step switch
            {
                TutorialFlow.Lesson.Move => L.Format("{0} / {1} / {2} / {3} · Follow the gold marker.", Key(PlayerControl.Forward), Key(PlayerControl.Left), Key(PlayerControl.Back), Key(PlayerControl.Right)),
                TutorialFlow.Lesson.Lock => L.Format("Aim at the dummy and press {0}.", Key(PlayerControl.Lock)),
                TutorialFlow.Lesson.Light => L.Format("Move into reach and press {0}.", Key(PlayerControl.Light)),
                TutorialFlow.Lesson.Heavy => L.Format("Press {0}. Heavy attacks hit harder and use more stamina.", Key(PlayerControl.Heavy)),
                TutorialFlow.Lesson.Dodge => L.Format("Press {0}. Hold a movement key to choose a direction.", Key(PlayerControl.Dodge)),
                TutorialFlow.Lesson.Block => L.Format("Face the guard and hold {0}.", Key(PlayerControl.Block)),
                TutorialFlow.Lesson.Parry => L.Format("Face the guard and press {0} just before impact.", Key(PlayerControl.Parry)),
                TutorialFlow.Lesson.Mana => L.Format("Press {0}, learn Fire Projectile, then cast it.", Key(PlayerControl.Skills)),
                TutorialFlow.Lesson.Interact => L.Format("Approach the lever and press {0}.", Key(PlayerControl.Interact)),
                TutorialFlow.Lesson.Chest or TutorialFlow.Lesson.CampLoot => L.Format("Approach the chest and press {0} to claim its loot.", Key(PlayerControl.Interact)),
                TutorialFlow.Lesson.Inventory => L.Format("Press {0} to open the bag and inspect the sword.", Key(PlayerControl.Inventory)),
                TutorialFlow.Lesson.Level => L.Format("Press {0} and spend one point on Vitality.", Key(PlayerControl.Skills)),
                _ => L.Tr(fallback)
            };
        }

        private void DrawResources()
        {
            float width = Mathf.Min(280, Screen.width - 28);
            float y = Screen.width < 830 ? 154 : 14;
            var stats = flow.Stats;
            GUILayout.BeginArea(new Rect(Screen.width - width - 14, y, width, 114), GUI.skin.box);
            DrawBar("Health", stats.CurrentHealth, stats.MaxHealth, new Color(.75f, .26f, .27f));
            DrawBar("Stamina", stats.CurrentStamina, stats.MaxStamina, new Color(.24f, .68f, .41f));
            DrawBar("Mana", stats.CurrentMana, stats.MaxMana, new Color(.28f, .54f, .92f));
            GUILayout.Label("Level " + flow.Progression.Level + "  ·  XP " + flow.Progression.CurrentXP + " / " + flow.Progression.XPRequiredForNextLevel);
            GUILayout.EndArea();
        }

        private void DrawBar(string name, float value, float max, Color fill)
        {
            Rect bar = GUILayoutUtility.GetRect(20, 21, GUILayout.ExpandWidth(true));
            var tint = GUI.color;
            GUI.color = new Color(.14f, .17f, .19f);
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            GUI.color = fill;
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(value / Mathf.Max(1, max)), bar.height), Texture2D.whiteTexture);
            GUI.color = tint;
            GUI.Label(bar, name + "  " + Mathf.CeilToInt(value) + " / " + Mathf.CeilToInt(max), centered);
        }

        private void DrawMarker()
        {
            var marker = flow.Marker;
            if (marker == null || flow.ViewCamera == null) return;
            var screen = flow.ViewCamera.WorldToScreenPoint(marker.position + Vector3.up * .55f);
            float center = Screen.width * .5f;
            if (screen.z <= 0) screen.x = screen.x > center ? 20 : Screen.width - 20;
            float x = Mathf.Clamp(screen.x, 20, Screen.width - 20);
            float y = Mathf.Clamp(Screen.height - screen.y, 156, Screen.height - 104);
            var tint = GUI.color;
            GUI.color = new Color(1, .79f, .32f);
            GUI.Label(new Rect(x - 20, y - 20, 40, 40), "◆", centered);
            GUI.color = tint;
        }

        private void DrawPanel(float width)
        {
            GUILayout.BeginArea(new Rect((Screen.width - width) * .5f, Screen.height * .32f, width, 225), GUI.skin.box);
            switch (flow.OpenPanel)
            {
                case TutorialFlow.Panel.Pause:
                    GUILayout.Label(L.Tr("Training paused"), title);
                    if (GUILayout.Button(L.Tr("Resume"))) flow.SetPanel(TutorialFlow.Panel.None);
#if UNITY_EDITOR || DEBUG
                    if (GUILayout.Button(L.Tr("Feedback"))) ClosedAlphaFeedbackMenu.Open();
#endif
                    if (flow.ConfirmingExit)
                    {
                        GUILayout.Label(L.Tr("Leave this training session? You can restart it from the main menu."));
                        if (GUILayout.Button(L.Tr("Continue training"))) flow.SetPanel(TutorialFlow.Panel.None);
                        if (GUILayout.Button(L.Tr("Leave training"))) flow.Skip();
                    }
                    else if (GUILayout.Button(L.Tr("Return to main menu"))) flow.RequestExit();
                    break;
                case TutorialFlow.Panel.Bag:
                    GUILayout.Label(L.Tr("Inventory"), title);
                    for (int i = 0; i < flow.Bag.SlotCount; i++)
                    {
                        var slot = flow.Bag.GetSlot(i);
                        if (!flow.Bag.TryResolveItem(slot.ItemId, out var item)) continue;
                        GUILayout.Label(item.DisplayName + " × " + slot.Amount, text);
                        if (item == flow.TrainingWeapon && flow.Step == TutorialFlow.Lesson.Equip
                            && GUILayout.Button(L.Tr("Equip sword · Main hand"))) flow.EquipTrainingWeapon(i);
                    }
                    GUILayout.Label("Main hand · " + (flow.Gear.EquippedWeapon != null ? flow.TrainingWeapon.DisplayName : "Empty"));
                    if (GUILayout.Button("Close [" + PlayerBindings.Hint(PlayerControl.Inventory) + "]")) flow.SetPanel(TutorialFlow.Panel.None);
                    break;
                case TutorialFlow.Panel.Skills:
                    GUILayout.Label(L.Tr("Skills & progression"), title);
                    if (flow.Step == TutorialFlow.Lesson.Mana)
                    {
                        string name = flow.PracticeSkill.DisplayName;
                        GUILayout.Label(name + " · " + flow.PracticeSkill.Ability.ManaCost + " mana", text);
                        if (!flow.PracticeSkillLearned)
                        {
                            if (GUILayout.Button("Learn " + name)) flow.LearnPracticeSkill();
                        }
                        else if (GUILayout.Button("Cast " + name)) flow.CastPracticeSkill();
                    }
                    else
                    {
                        GUILayout.Label("Level " + flow.Progression.Level + " · " + flow.Progression.ProgressionPoints + " attribute points", text);
                        if (GUILayout.Button(L.Tr("+1 Vitality"))) flow.AllocatePoint();
                    }
                    if (GUILayout.Button("Close [" + PlayerBindings.Hint(PlayerControl.Skills) + "]")) flow.SetPanel(TutorialFlow.Panel.None);
                    break;
            }
            GUILayout.EndArea();
        }
    }
}
