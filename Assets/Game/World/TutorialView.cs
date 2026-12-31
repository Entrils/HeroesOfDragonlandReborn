using HeroesOfDragonland.Player;
using HeroesOfDragonland.UI;
using UnityEngine;
using Lesson = HeroesOfDragonland.World.TutorialFlow.Lesson;
using Panel = HeroesOfDragonland.World.TutorialFlow.Panel;

namespace HeroesOfDragonland.World
{
    public sealed partial class TutorialView : MonoBehaviour
    {
        private TutorialFlow flow;
        private GUIStyle title, text, small, center, caption;
        private float width, height, scale;
        private static readonly Color Gold = new Color32(255, 207, 123, 255);
        private static readonly Color Sky = new Color32(140, 223, 245, 255);
        private static readonly Color Ink = new Color32(5, 16, 29, 237);
        private static readonly Color Rim = new Color32(94, 139, 154, 225);

        private void Awake()
        {
            flow = GetComponent<TutorialFlow>();
        }

        private void OnGUI()
        {
#if UNITY_EDITOR || DEBUG
            if (ClosedAlphaFeedbackMenu.CapturesInput) return;
#endif
            if (Application.isBatchMode || !flow.Stats || flow.Supplies == null) return;
            using var theme = DragonlandMenuSkin.Use();
            title ??= new GUIStyle(DragonlandMenuSkin.Heading) { fontSize = 21, wordWrap = true };
            text ??= new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.MiddleLeft };
            small ??= new GUIStyle(text) { fontSize = 13, fontStyle = FontStyle.Bold };
            center ??= new GUIStyle(text) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            caption ??= new GUIStyle(small) { alignment = TextAnchor.MiddleCenter };
            scale = Mathf.Clamp(Mathf.Min(Screen.width / 1024f, Screen.height / 600f), .45f, 1.65f);
            width = Screen.width / scale;
            height = Screen.height / scale;
            var matrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            try
            {
                if (flow.Step == Lesson.Finished || flow.OpenPanel != Panel.None) { DrawPanel(); return; }
                if (flow.WindowOpen) return;
                GUI.BeginGroup(new Rect(width - 456, 0, 456, 165));
                DrawObjective();
                GUI.EndGroup();
                DrawMarker();
                if (flow.DefenseCue.Length > 0) DrawDefense();
                else if (flow.Feedback.Length > 0)
                    Ribbon(flow.Feedback, height - 148, Sky);
                if (!flow.HasControl && Application.isFocused)
                    Ribbon(PlayerBindings.Hint(PlayerControl.Resume) + "   " + L.Tr("Resume"), height * .38f, Gold);
            }
            finally { GUI.matrix = matrix; }
        }

        private static void Fill(float x, float y, float w, float h, Color color)
        {
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
            GUI.color = previous;
        }

        private static void Plate(float x, float y, float w, float h)
        {
            Fill(x, y, w, h, Rim);
            Fill(x + 1, y + 1, w - 2, h - 2, Ink);
            Fill(x + 1, y, 34, 2, Gold);
            Fill(x + w - 35, y + h - 2, 34, 2, Gold);
        }

        private static void Label(float x, float y, float w, float h, string message, GUIStyle style, Color color)
        {
            style.normal.textColor = color;
            GUI.Label(new Rect(x, y, w, h), message, style);
        }

        private void Ribbon(string message, float y, Color color)
        {
            Plate(width * .5f - 184, y, 368, 40);
            Label(width * .5f - 180, y, 360, 40, message, center, color);
        }

        private void DrawObjective()
        {
            const float wide = 420;
            int index = (int)flow.Step;
            var step = Prompts[index];
            Plate(18, 18, wide, 142);
            Label(34, 26, 260, 22, L.Tr("Training grounds") + "    " + (index + 1).ToString("00") + " / " + Prompts.Length, small, Gold);
            Label(306, 26, 120, 22, PlayerBindings.Hint(PlayerControl.Menu) + "   " + L.Tr("Pause"), caption, Sky);
            Label(34, 51, 392, 34, L.Tr(step.Title), title, Color.white);
            Label(34, 83, 390, 54, CurrentPrompt(flow.Step, step.Prompt), text, Color.white);
            float dx = (wide - 32) / Prompts.Length;
            for (int i = 0; i < Prompts.Length; i++)
                Fill(34 + dx * i, 144, dx - 2, 4, i < index ? Sky : i == index ? Gold : Rim);
        }

        private void DrawDefense()
        {
            float y = height - 191;
            Ribbon(flow.DefenseCue, y, flow.ParryNow ? Gold : Color.white);
            float left = width * .5f - 176;
            Fill(left, y + 33, 352 * flow.DefenseProgress, 4, flow.ParryNow ? Sky : Gold);
        }

        private void DrawMarker()
        {
            if (!flow.Marker || !flow.ViewCamera) return;
            var camera = flow.ViewCamera;
            float lift = flow.Step switch
            {
                Lesson.Move => .5f, Lesson.Gate => 3.25f, Lesson.Travel => 6, Lesson.Camp => 1.4f,
                Lesson.Chest or Lesson.CampLoot or Lesson.Interact => 1.2f, _ => 2.45f
            };
            var point = camera.WorldToScreenPoint(flow.Marker.position + Vector3.up * lift);
            float x = point.x / scale, y = height - point.y / scale;
            bool behind = point.z < 0;
            if (behind) x = x > width * .5f ? 0 : width;
            string arrow = x < 42 ? "◀" : x > width - 42 ? "▶" : "◆";
            x = Mathf.Clamp(x, 44, width - 44);
            y = Mathf.Clamp(behind ? height * .5f : y, x > width - 474 || x < width * .33f ? 201 : 64, height - 161);
            var target = flow.TargetStats;
            Fill(x - 35, y - 34, 70, 24, Ink);
            Label(x - 35, y - 34, 70, 24, Mathf.CeilToInt(flow.Distance) + " " + L.Tr("m"), caption, Gold);
            if (target && !target.IsDead)
                Fill(x - 35, y - 11, 70 * Mathf.Clamp01(target.CurrentHealth / target.MaxHealth), 3, new Color(1, .34f, .22f));
            Label(x - 18, y - 10 + 3 * Mathf.Sin(Time.time * 4), 36, 24, arrow, center, Gold);
        }
    }
}
