using UnityEngine;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.UI
{
    internal sealed class HudGold : VisualElement
    {
        private readonly Label amount = new(), gain = new();
        private float hideAt;
        private int pending;
        internal int Balance { get; private set; } = -1;

        internal HudGold()
        {
            name = "MatchGold";
            style.display = DisplayStyle.None;
            style.flexDirection = FlexDirection.Row;
            style.alignItems = Align.Center;
            style.marginTop = 3;
            style.color = HudMetalwork.Brass;
            var coin = new VisualElement();
            coin.style.width = coin.style.height = 14;
            coin.style.marginRight = 5;
            coin.generateVisualContent += DrawCoin;
            Add(coin);
            Add(L.Label("Gold"));
            amount.style.marginLeft = 6;
            gain.style.marginLeft = 10;
            amount.style.unityFontStyleAndWeight = gain.style.unityFontStyleAndWeight = FontStyle.Bold;
            gain.style.color = (Color)new Color32(255, 219, 92, 255);
            Add(amount);
            Add(gain);
        }

        // A new avatar's first snapshot is a balance, never a reward notification.
        internal void SetBalance(int value)
        {
            if (pending > 0 && (Time.unscaledTime >= hideAt || value < Balance))
            {
                pending = 0;
                gain.text = "";
            }
            if (value == Balance) return;
            if (Balance >= 0 && value > Balance)
            {
                pending += value - Balance;
                gain.text = "+" + pending;
                hideAt = Time.unscaledTime + 2f;
            }
            Balance = value;
            style.display = value < 0 ? DisplayStyle.None : DisplayStyle.Flex;
            amount.text = value < 0 ? "" : value.ToString();
        }

        private static void DrawCoin(MeshGenerationContext context)
        {
            var pen = context.painter2D;
            pen.BeginPath();
            pen.Arc(new Vector2(7, 7), 6, Angle.Degrees(0), Angle.Degrees(360));
            pen.fillColor = new Color32(192, 127, 34, 255);
            pen.Fill();
            pen.strokeColor = new Color32(255, 221, 110, 255);
            pen.lineWidth = 1.5f;
            pen.Stroke();
            pen.BeginPath();
            pen.MoveTo(new Vector2(7, 4));
            pen.LineTo(new Vector2(7, 10));
            pen.Stroke();
        }
    }
}
