using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace HeroesOfDragonland.UI.Minimap
{
    // Passive schematic UI. It never renders a camera view of hidden scene objects.
    [DefaultExecutionOrder(270), DisallowMultipleComponent, RequireComponent(typeof(UIDocument))]
    public sealed partial class TacticalMinimapView : MonoBehaviour
    {
        [SerializeField] private TacticalMapSource source;
        [SerializeField] private bool showWorldObjectiveIcons;
        private VisualElement root, panel, map, background, symbols, worldLayer;
        private Label compass;
        private readonly List<Label> worldIcons = new();
        private readonly List<(MapMarker marker, Vector2 uv)> plotted = new(80);
        private Texture2D chart;
        private TacticalMapDefinition drawnDefinition;
        private int revision = -1;
        public int VisibleMarkerCount { get; private set; }
        private void OnEnable()
        {
            root = GetComponent<UIDocument>().rootVisualElement; root.Clear(); root.pickingMode = PickingMode.Ignore;
            worldLayer = new VisualElement(); Fill(worldLayer); root.Add(worldLayer);
            panel = new VisualElement { name = "TacticalMinimap" }; panel.pickingMode = PickingMode.Ignore;
            panel.style.position = Position.Absolute; panel.style.right = 22; panel.style.top = 22;
            panel.style.color = HudGlass.Gold;
            panel.AddToClassList(HudGlass.Underlay);
            GameplayHudView.StyleSurface(panel);
            panel.style.paddingLeft = panel.style.paddingRight = 8; panel.style.paddingTop = panel.style.paddingBottom = 8;
            compass = new Label("N ↑"); compass.style.fontSize = 13;
            compass.style.marginBottom = 4;
            compass.style.unityFontStyleAndWeight = FontStyle.Bold;
            compass.style.unityTextAlign = TextAnchor.MiddleCenter; panel.Add(compass);
            map = new VisualElement(); map.pickingMode = PickingMode.Ignore;
            map.style.position = Position.Relative; map.style.overflow = Overflow.Hidden; map.style.backgroundColor = new Color(.065f, .06f, .055f);
            background = new VisualElement(); Fill(background); map.Add(background);
            chart = Resources.Load<Texture2D>("Dragonland/BorderwoodChart");
            CreateFog();
            symbols = new VisualElement(); Fill(symbols);
            symbols.generateVisualContent += TacticalMapInk.Frame;
            symbols.generateVisualContent += DrawMarkers;
            map.Add(symbols); panel.Add(map);
            root.Add(panel); CreatePingPresentation(); revision = -1; drawnDefinition = null; plotted.Clear(); worldIcons.Clear();
            root.RegisterCallback<GeometryChangedEvent>(GeometryChanged); Layout();
        }
        private void GeometryChanged(GeometryChangedEvent change) => Layout();
        private static void Fill(VisualElement element)
        { element.pickingMode = PickingMode.Ignore; element.style.position = Position.Absolute; element.style.left = element.style.top = element.style.right = element.style.bottom = 0; }
        private void Layout()
        {
            if (!TacticalMapRules.Finite(root.resolvedStyle.width) || root.resolvedStyle.width <= 0) return;
            float side = Mathf.Clamp(root.resolvedStyle.width * .16f, 160, 238);
            map.style.width = map.style.height = side; panel.style.width = side + 16;
        }
        private static Color TeamColor(MapTeam team) => team == MapTeam.A ? new Color(.4f, .75f, 1) : team == MapTeam.B ? new Color(1, .48f, .35f) : new Color(.9f, .8f, .56f);
        private static string Glyph(MapMarker marker)
        {
            string glyph = marker.Kind switch { MapMarkerKind.LocalPlayer => "▲", MapMarkerKind.Ally => "●", MapMarkerKind.Fortress => "□",
                MapMarkerKind.King => "K", MapMarkerKind.Camp => "◇", MapMarkerKind.BossCamp => "◆", MapMarkerKind.Objective => "+", _ => "!" };
            if (marker.State == MapMarkerState.Cleared) glyph += "x";
            else if (marker.State == MapMarkerState.Unknown) glyph += "?";
            else if (marker.State == MapMarkerState.Unavailable) glyph += "-";
            return glyph;
        }
        private static Label Icon(List<Label> pool, VisualElement parent, int index)
        {
            while (pool.Count <= index)
            {
                var icon = new Label(); icon.pickingMode = PickingMode.Ignore; icon.style.position = Position.Absolute;
                icon.style.fontSize = 12; icon.style.unityFontStyleAndWeight = FontStyle.Bold;
                icon.style.backgroundColor = new Color(.025f, .03f, .035f, .9f); icon.style.paddingLeft = icon.style.paddingRight = 2;
                icon.style.translate = new Translate(Length.Percent(-50), Length.Percent(-50)); parent.Add(icon); pool.Add(icon);
            }
            return pool[index];
        }
        private void LateUpdate()
        {
            bool visible = source != null && source.isActiveAndEnabled && source.Visible;
            panel.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            DrawPings(visible);
            if (!visible) { revision = -1; VisibleMarkerCount = 0; foreach (var icon in worldIcons) icon.style.display = DisplayStyle.None; return; }
            if (revision != source.Revision)
            {
                revision = source.Revision; var definition = source.Definition;
                if (drawnDefinition != definition) { drawnDefinition = definition; DrawRegions(definition); }
                plotted.Clear();
                foreach (var marker in source.Markers)
                {
                    if (plotted.Count >= 80) break;
                    if (TacticalMapRules.Project(marker.Position, definition.Center.x, definition.Center.y,
                        definition.Size.x, definition.Size.y, out var u, out var v))
                        plotted.Add((marker, new Vector2((float)u, (float)v)));
                }
                UpdateFog(definition);
                symbols.MarkDirtyRepaint();
                VisibleMarkerCount = plotted.Count;
                compass.text = "N ↑    ·    " + TacticalMapRules.Compass(source.Heading) + " " + Mathf.RoundToInt(source.Heading) + "°";
            }
            DrawWorldIcons();
        }
        private void DrawMarkers(MeshGenerationContext context)
        {
            float side = symbols.contentRect.width;
            if (side < 24) return;
            // Keep the player arrow readable even on top of a camp or gate.
            for (int pass = 0; pass < 2; pass++)
            foreach (var (marker, uv) in plotted)
            {
                if ((marker.Kind == MapMarkerKind.LocalPlayer) != (pass == 1)) continue;
                float inset = pass == 1 ? 11 : 8;
                var point = new Vector2(Mathf.Clamp(uv.x * side, inset, side - inset),
                    Mathf.Clamp(uv.y * side, inset, side - inset));
                TacticalMapInk.Draw(context.painter2D, marker, point, TeamColor(marker.Team));
            }
        }

        private void DrawRegions(TacticalMapDefinition definition)
        {
            background.Clear();
            if (chart != null && definition.name == "BattlefieldTacticalMap")
            {
                background.style.backgroundImage = new StyleBackground(chart);
                return;
            }
            background.style.backgroundImage = StyleKeyword.None;
            float side = Mathf.Max(definition.Size.x, definition.Size.y);
            foreach (var region in definition.Regions)
            {
                var rectangle = new VisualElement(); rectangle.pickingMode = PickingMode.Ignore; rectangle.style.position = Position.Absolute;
                rectangle.style.left = Length.Percent(50 + (region.center.x - definition.Center.x - region.size.x * .5f) / side * 100);
                rectangle.style.top = Length.Percent(50 - (region.center.y - definition.Center.y + region.size.y * .5f) / side * 100);
                rectangle.style.width = Length.Percent(region.size.x / side * 100); rectangle.style.height = Length.Percent(region.size.y / side * 100);
                rectangle.style.backgroundColor = region.color; background.Add(rectangle);
            }
        }
        private void DrawWorldIcons()
        {
            int count = 0; var camera = Camera.main;
            if (camera != null) foreach (var marker in source.Markers)
            {
                if (marker.Kind is MapMarkerKind.LocalPlayer or MapMarkerKind.Ally or MapMarkerKind.RevealedEnemy or MapMarkerKind.Ward) continue;
                bool tower = marker.Kind == MapMarkerKind.Watchtower;
                if (!tower && !showWorldObjectiveIcons) continue;
                var point = new Vector3((float)marker.Position.X, (float)marker.Position.Y + 3, (float)marker.Position.Z);
                if (tower)
                {
                    if (source.PingViewer == null || (source.PingViewer.transform.position - point).sqrMagnitude > 22 * 22) continue;
                    point.y = marker.State == MapMarkerState.Active ? 4.65f : 1.15f;
                }
                var screen = camera.WorldToViewportPoint(point);
                if (screen.z <= 0 || screen.x < 0 || screen.x > 1 || screen.y < 0 || screen.y > 1) continue;
                var icon = Icon(worldIcons, worldLayer, count++);
                icon.text = tower ? marker.Label : Glyph(marker);
                icon.style.color = tower && marker.State == MapMarkerState.Cleared ? Color.gray : TeamColor(marker.Team);
                icon.style.left = Length.Percent(screen.x * 100); icon.style.top = Length.Percent((1 - screen.y) * 100); icon.style.display = DisplayStyle.Flex;
            }
            for (int i = count; i < worldIcons.Count; i++) worldIcons[i].style.display = DisplayStyle.None;
        }
        private void OnDisable()
        {
            if (fog) Destroy(fog);
            root?.UnregisterCallback<GeometryChangedEvent>(GeometryChanged);
            root?.Clear(); plotted.Clear(); worldIcons.Clear(); mapPings.Clear(); worldPings.Clear(); revision = -1; VisibleMarkerCount = 0;
        }
    }
}
