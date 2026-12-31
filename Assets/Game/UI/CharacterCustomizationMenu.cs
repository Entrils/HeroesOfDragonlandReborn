using System.Collections.Generic;
using HeroesOfDragonland.Cosmetics;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Presentation;
using HeroesOfDragonland.Profiles;
using UnityEngine;

namespace HeroesOfDragonland.UI
{
    internal sealed class CharacterCustomizationMenu : System.IDisposable
    {
        private readonly PlayerProfile profile;
        private readonly AppearancePreview preview;
        private static readonly AppearanceSlot[][] Pages =
        {
            new[] { AppearanceSlot.Body, AppearanceSlot.Face, AppearanceSlot.Hairstyle },
            new[] { AppearanceSlot.SkinTone, AppearanceSlot.HairColor, AppearanceSlot.EyeColor },
            new[] { AppearanceSlot.Emblem, AppearanceSlot.Voice }
        };
        private readonly CharacterAppearance original;
        private readonly List<CharacterAppearance> history = new();
        private readonly System.Random random = new();
        private CharacterAppearance draft;
        private float zoom, yaw = 10;
        private bool compare, march;
        private int page;
        private Vector2 scroll;
        private GUIStyle card, selected, caption;
        private static readonly Color Gold = new Color32(247, 193, 103, 255);
        private static readonly Color Sky = new Color32(158, 221, 247, 255);

        internal CharacterCustomizationMenu(PlayerProfile profile, CharacterAppearanceVisual model)
        {
            this.profile = profile;
            original = draft = profile.EffectiveAppearance;
            if (model != null) preview = new AppearancePreview(model);
        }

        internal CharacterAppearance Draft => draft;
        internal void SelectPage(int index) => page = index;
        internal void Choose(AppearanceSlot slot, int value)
        {
            Change(draft.With(slot, value));
            if (slot == AppearanceSlot.Body) zoom = 0;
            else if (slot != AppearanceSlot.Emblem && slot != AppearanceSlot.Voice) zoom = 1;
        }

        private void Change(CharacterAppearance value)
        {
            compare = false;
            if (draft.Code == value.Code) return;
            if (history.Count == 32) history.RemoveAt(0);
            history.Add(draft);
            draft = value;
        }

        internal void Undo()
        {
            compare = false;
            if (history.Count == 0) return;
            draft = history[^1];
            history.RemoveAt(history.Count - 1);
        }

        internal void Shuffle()
        {
            var next = draft;
            for (int i = 0; i < 2; i++)
                foreach (var slot in Pages[i]) next = next.With(slot, random.Next(CharacterAppearance.Count(slot)));
            Change(next);
        }

        internal void Save()
        {
            if (draft.Code != original.Code) profile.SetAppearance(draft);
        }

        internal bool Draw()
        {
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
            {
                Event.current.Use();
                return true;
            }
            var area = GUILayoutUtility.GetRect(1, 1, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            if (Event.current.type == EventType.Layout) return false;
            bool stacked = area.width < 650 && preview != null;
            float minHeight = stacked ? 670 : 398;
            bool overflow = area.height < minHeight;
            float w = area.width - (overflow ? 18 : 0), h = Mathf.Max(area.height, minHeight);
            scroll = GUI.BeginScrollView(area, scroll, new Rect(0, 0, w, h));
            if (card == null)
            {
                card = new GUIStyle(GUI.skin.button) { padding = new RectOffset(3, 3, 2, 2) };
                selected = new GUIStyle(card) { fontStyle = FontStyle.Bold };
                selected.normal.background = card.hover.background;
                selected.normal.textColor = selected.hover.textColor = Gold;
                caption = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 12 };
                caption.normal.textColor = Sky;
            }
            card.fontSize = selected.fontSize = w < 820 ? 12 : 14;
            GUI.Label(new Rect(0, 0, w, 34), L.Tr("Customize character"), DragonlandMenuSkin.Heading);
            if (w >= 700) GUI.Label(new Rect(w - 356, 0, 356, 34), L.Tr("Drag to rotate  ·  Scroll to zoom"), caption);
            Bar(new Rect(0, 39, w, 1), Gold);
            float width = preview == null ? 0 : stacked ? w : Mathf.Min(424, w * .405f);
            float height = stacked ? 258 : h - 103;
            if (preview != null) DrawPreview(new Rect(0, 51, width, height));
            float x = stacked || preview == null ? 0 : width + 18;
            float y = stacked ? 51 + height + 12 : 51;
            DrawOptions(new Rect(x, y, w - x, h - y - 52));
            bool close = DrawFooter(w, h);
            GUI.EndScrollView();
            preview?.ShowCharacter(compare ? original : draft, zoom, yaw, march);
            return close;
        }

        private void DrawPreview(Rect bounds)
        {
            var rect = new Rect(bounds.x, bounds.y, bounds.width, bounds.height - 44);
            Bar(rect, new Color(.045f, .075f, .116f));
            preview.SetAspect(rect.width / rect.height);
            GUI.DrawTexture(rect, preview.Texture, ScaleMode.StretchToFill, false);
            var e = Event.current;
            int id = GUIUtility.GetControlID(FocusType.Passive, rect);
            if (rect.Contains(e.mousePosition) && e.type == EventType.MouseDown && e.button == 0)
            {
                GUIUtility.hotControl = id;
                e.Use();
            }
            if (GUIUtility.hotControl == id)
            {
                if (e.type == EventType.MouseDrag) { yaw += e.delta.x * .8f; e.Use(); }
                else if (e.type == EventType.MouseUp) { GUIUtility.hotControl = 0; e.Use(); }
            }
            if (rect.Contains(e.mousePosition) && e.type == EventType.ScrollWheel)
            {
                zoom = Mathf.Clamp01(zoom - .065f * e.delta.y);
                e.Use();
            }
            Bar(new Rect(rect.x, rect.yMax - 2, rect.width, 2), compare ? Gold : Sky);
            float side = Mathf.Min(42, rect.width * .14f);
            if (GUI.Button(new Rect(6, rect.center.y - 20, side, 40), "‹", card)) yaw -= 30;
            if (GUI.Button(new Rect(rect.xMax - side - 6, rect.center.y - 20, side, 40), "›", card)) yaw += 30;
            if (GUI.Button(new Rect(6, rect.y + 5, 102, 27), march ? L.Tr("Team B") : L.Tr("Team A"), card)) march = !march;
            if (compare) GUI.Label(new Rect(0, rect.yMax - 30, rect.width, 26), L.Tr("Saved look"), DragonlandMenuSkin.Section);
            var row = new Rect(0, rect.yMax + 8, rect.width, 36);
            if (GUI.Button(Cell(row, 0, 3), L.Tr("Full body"), zoom < .5f ? selected : card)) zoom = 0;
            if (GUI.Button(Cell(row, 1, 3), L.Tr("Face"), zoom >= .5f ? selected : card)) zoom = 1;
            if (GUI.Button(Cell(row, 2, 3), L.Tr("Front view"), card)) yaw = 0;
        }

        private void DrawOptions(Rect bounds)
        {
            var tabs = new Rect(bounds.x, bounds.y, bounds.width, 36);
            for (int i = 0; i < Pages.Length; i++)
            {
                string text = i == 0 ? L.Tr("Features") : i == 1 ? L.Tr("Colors") : L.Tr("Identity");
                if (GUI.Button(Cell(tabs, i, 3), text, i == page ? DragonlandMenuSkin.Primary : card))
                    SelectPage(i);
            }
            var slots = Pages[page];
            float step = Mathf.Min(125, (bounds.height - 93) / 3);
            for (int i = 0; i < slots.Length; i++)
            {
                float y = bounds.y + 42 + step * i;
                var slot = slots[i];
                GUI.Label(new Rect(bounds.x, y, bounds.width, 25), FieldLabel(slot), DragonlandMenuSkin.Section);
                var row = new Rect(bounds.x, y + 26, bounds.width, Mathf.Min(78, step - 30));
                int count = CharacterAppearance.Count(slot);
                for (int index = 0; index < count; index++)
                {
                    var rect = Cell(row, index, count);
                    bool active = index == draft.Get(slot);
                    var swatch = CharacterAppearance.Swatch(slot, index);
                    var text = L.Tr(CharacterAppearance.Name(slot, index));
                    bool palette = page == 1 && rect.height >= 48;
                    if (GUI.Button(rect, palette ? "" : text, active ? selected : card)) Choose(slot, index);
                    if (palette)
                    {
                        Bar(new Rect(rect.x + 7, rect.y + 6, rect.width - 14, rect.height - 31), swatch);
                        GUI.Label(new Rect(rect.x, rect.yMax - 25, rect.width, 22), text, caption);
                    }
                    else if (swatch.a > 0) Bar(new Rect(rect.x + 5, rect.y + 3, rect.width - 10, 4), swatch);
                    if (active) Bar(new Rect(rect.x + 4, rect.yMax - 4, rect.width - 8, 3), Gold);
                }
            }
            if (page == 2) GUI.Label(new Rect(bounds.x, bounds.y + 46 + 2 * step, bounds.width, step - 6),
                L.Tr("Voice is saved for future use."), caption);
            var tools = new Rect(bounds.x, bounds.yMax - 36, bounds.width, 36);
            if (GUI.Button(Cell(tools, 0, 3), L.Tr("Randomize"), card)) Shuffle();
            GUI.enabled = history.Count > 0;
            if (GUI.Button(Cell(tools, 1, 3), L.Tr("Undo"), card)) Undo();
            GUI.enabled = true;
            if (GUI.Button(Cell(tools, 2, 3), L.Tr("Reset draft"), card)) Change(default);
        }

        private bool DrawFooter(float width, float height)
        {
            var buttons = new Rect(0, height - 38, width, 38);
            Bar(new Rect(0, buttons.y - 8, width, 1), Sky);
            GUI.enabled = draft.Code != original.Code && preview != null;
            if (GUI.Button(Cell(buttons, 0, 3), compare ? L.Tr("Show draft") : L.Tr("Compare"), compare ? selected : card))
                compare = !compare;
            GUI.enabled = true;
            if (GUI.Button(Cell(buttons, 1, 3), L.Tr("Cancel"), card)) return true;
            GUI.enabled = !compare;
            bool save = GUI.Button(Cell(buttons, 2, 3), L.Tr("Save appearance"), DragonlandMenuSkin.Primary);
            GUI.enabled = true;
            if (save)
            {
                Save();
                return true;
            }
            return false;
        }

        private static Rect Cell(Rect row, int i, int count)
        {
            float stride = (row.width + 6) / count;
            return new Rect(row.x + i * stride, row.y, stride - 6, row.height);
        }

        private static void Bar(Rect rect, Color color)
        {
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        private static string FieldLabel(AppearanceSlot slot) => slot switch
        {
            AppearanceSlot.Body => L.Tr("Body type"),
            AppearanceSlot.Face => L.Tr("Face"),
            AppearanceSlot.Hairstyle => L.Tr("Hairstyle"),
            AppearanceSlot.HairColor => L.Tr("Hair color"),
            AppearanceSlot.SkinTone => L.Tr("Skin tone"),
            AppearanceSlot.EyeColor => L.Tr("Eye color"),
            AppearanceSlot.Emblem => L.Tr("Lobby emblem"),
            _ => L.Tr("Voice")
        };

        public void Dispose() => preview?.Dispose();
    }

    internal sealed class AppearancePreview : System.IDisposable
    {
        private readonly GameObject stage;
        private readonly CharacterAppearanceVisual model;
        private readonly Camera camera;
        private readonly CharacterVisual visual;
        private readonly List<GameObject> sampleParts = new();
        private CosmeticDefinition displayedCosmetic;
        private readonly RenderTexture target;
        internal RenderTexture Texture => target;
        internal void SetAspect(float aspect) => camera.aspect = aspect;
#if UNITY_EDITOR || DEBUG
        internal CharacterAppearanceVisual PreviewModel => model;
#endif

        internal AppearancePreview(CharacterAppearanceVisual prefab)
        {
            // Separate by distance so the lobby and preview cameras never render each other's subjects.
            stage = new GameObject("Character customization preview") { hideFlags = HideFlags.DontSave };
            stage.transform.position = new Vector3(0, -300, 0);
            model = Object.Instantiate(prefab, stage.transform, false);
            // The player prefab anchors the visual one metre below its capsule centre.
            model.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            visual = model.GetComponent<CharacterVisual>();
            // Hold the authored idle pose steady while comparing face and body presets.
            if (visual != null && visual.Animator != null) visual.Animator.speed = 0f;
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                renderer.forceMeshLod = 0; // Keep face and cloth details visible in the portrait at every preset.
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            var cameraObject = new GameObject("Preview camera");
            cameraObject.transform.SetParent(stage.transform, false);
            camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.045f, .075f, .116f);
            camera.orthographic = true;
            camera.farClipPlane = 8f;
            camera.depth = -10f;
            target = new RenderTexture(640, 768, 24) { name = "Character Preview" };
            camera.targetTexture = target;
            camera.aspect = (float)target.width / target.height;
            var lightObject = new GameObject("Preview key light");
            lightObject.transform.SetParent(stage.transform, false);
            lightObject.transform.localPosition = new Vector3(.9f, 2f, 1.2f);
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 4f;
            light.intensity = 2.7f;
            light.color = new Color(1f, .9f, .83f);
            var rim = new GameObject("Preview rim light").AddComponent<Light>();
            rim.transform.SetParent(stage.transform, false);
            rim.transform.localPosition = new Vector3(-.85f, 1.95f, -.7f);
            rim.type = LightType.Point;
            rim.color = new Color(.46f, .76f, 1);
            rim.range = 3;
            rim.intensity = 3;
            Update(default, false);
        }

        internal void Update(CharacterAppearance appearance, bool closeUp)
            => ShowCharacter(appearance, closeUp ? 1 : 0, 10, false);

        internal void ShowCharacter(CharacterAppearance appearance, float zoom, float yaw, bool march)
        {
            model.Apply(appearance);
            model.SetMarchOutfit(march);
            model.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            float height = Mathf.Lerp(.94f, 1.68f, zoom);
            camera.orthographicSize = Mathf.Lerp(1.01f, .23f, zoom);
            camera.transform.localPosition = new Vector3(0, height + .04f, 3f);
            camera.transform.LookAt(stage.transform.position + Vector3.up * height);
        }

        internal void ShowCosmetic(CosmeticDefinition cosmetic, CharacterAppearance appearance, EquipmentVisualCatalog catalog,
            ItemDefinition armor, ItemDefinition weapon)
        {
            Update(appearance, cosmetic?.Category == CosmeticCategory.CharacterAppearance);
            if (visual == null || cosmetic == displayedCosmetic) return;
            foreach (var sample in sampleParts) EquipmentVisualSafety.Release(sample);
            sampleParts.Clear();
            model.SetHelmet(false);
            displayedCosmetic = cosmetic;

            var gesture = cosmetic?.Gesture ?? VictoryGesture.None;
            if (visual.Animator != null) visual.Animator.enabled = gesture == VictoryGesture.None;
            CosmeticPresentation.Pose(visual, gesture);

            if (cosmetic?.Category == CosmeticCategory.ArmorSkin) ShowSample(cosmetic, catalog, armor);
            if (cosmetic?.Category == CosmeticCategory.WeaponSkin) ShowSample(cosmetic, catalog, weapon);
        }

        private void ShowSample(CosmeticDefinition cosmetic, EquipmentVisualCatalog catalog, ItemDefinition item)
        {
            var definition = catalog != null ? catalog.Resolve(item) : null;
            if (definition == null || !definition.TryValidate(out _)) return;
            var properties = new MaterialPropertyBlock();
            foreach (var part in definition.Parts)
            {
                var instance = EquipmentVisualSafety.Spawn(part.Prefab != null ? part.Prefab : item.Weapon?.WeaponPrefab,
                    part.Resolve(visual));
                if (instance == null) continue;
                part.Pose.Apply(instance.transform);
                CosmeticPresentation.Tint(instance, cosmetic.Color, properties);
                sampleParts.Add(instance);
            }
        }

        public void Dispose()
        {
            camera.enabled = false;
            camera.targetTexture = null;
            stage.SetActive(false);
            target.Release();
            Object.Destroy(target);
            Object.Destroy(stage);
        }
    }
}
