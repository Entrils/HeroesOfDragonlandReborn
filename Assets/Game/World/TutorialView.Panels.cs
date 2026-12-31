using HeroesOfDragonland.UI;
using UnityEngine;
using Lesson = HeroesOfDragonland.World.TutorialFlow.Lesson;
using Panel = HeroesOfDragonland.World.TutorialFlow.Panel;

namespace HeroesOfDragonland.World
{
    public sealed partial class TutorialView
    {
        private void DrawPanel()
        {
            bool won = flow.Step == Lesson.Finished;
            float x = width * .5f - 249, y = height * .5f - 157;
            Fill(0, 0, width, height, new Color(.01f, .03f, .06f, .54f));
            Plate(x, y, 498, 314);
            string heading = won ? L.Tr("Training complete") : L.Tr("Training paused");
            Label(x + 24, y + 15, 452, 38, heading, title, Gold);
            Fill(x + 24, y + 60, 450, 1, Rim);
            if (won)
            {
                Label(x + 24, y + 75, 450, 42, L.Tr("The enemy King fell. Your team wins."), center, Color.white);
                Label(x + 24, y + 119, 450, 40, Prompts.Length + " / " + Prompts.Length + "    ·    " +
                    L.Tr("Level") + " " + flow.Progression.Level + "    ·    " + L.Tr(flow.SpecializationName), center, Sky);
                Label(x + 24, y + 160, 450, 62, L.Tr("In 3v3, clear camps with your team, break the gate and defeat the King."), text, Color.white);
                if (Button(240, L.Tr("Return to main menu"), true)) TutorialProgress.ReturnToMenu();
                return;
            }
            if (flow.OpenPanel == Panel.Pause)
            {
                if (flow.ConfirmingExit)
                {
                    Label(x + 24, y + 72, 450, 94, L.Tr("Leave this training session? You can restart it from the main menu."), text, Color.white);
                    if (Button(180, L.Tr("Continue training"), true)) flow.SetPanel(Panel.None);
                    if (Button(237, L.Tr("Leave training"))) flow.Skip();
                }
                else
                {
                    if (flow.NeedsSupplies)
                    {
                        if (Button(68, L.Tr("Training supplies"))) flow.Restock();
                    }
                    else Label(x + 24, y + 70, 450, 44, L.Tr(Prompts[(int)flow.Step].Title), center, Sky);
                    if (Button(120, L.Tr("Resume"), true)) flow.SetPanel(Panel.None);
#if UNITY_EDITOR || DEBUG
                    if (Button(176, L.Tr("Feedback"))) ClosedAlphaFeedbackMenu.Open();
#endif
                    if (Button(232, L.Tr("Return to main menu"))) flow.RequestExit();
                }
                return;
            }

            bool Button(float top, string label, bool primary = false) =>
                GUI.Button(new Rect(x + 24, y + top, 450, 46), label, primary ? DragonlandMenuSkin.Primary : GUI.skin.button);
        }
    }
}
