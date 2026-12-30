using UnityEngine;

namespace HeroesOfDragonland.Presentation
{
    [DisallowMultipleComponent]
    public sealed class CharacterAppearanceVisual : MonoBehaviour
    {
        public const string BodyShape = "Cosmetic_BodyTrim";
        public const string BroadShape = "Cosmetic_BodyBroad";
        public const string CheekShape = "Cosmetic_Cheeks";
        public const string CropShape = "Cosmetic_Crop";
        public const string QuiffShape = "Cosmetic_Quiff";
        public const string NarrowFaceShape = "Cosmetic_FaceNarrow";
        public const string SquareFaceShape = "Cosmetic_FaceSquare";
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        [SerializeField] private SkinnedMeshRenderer[] body = System.Array.Empty<SkinnedMeshRenderer>();
        [SerializeField] private SkinnedMeshRenderer face, hair, brows, eyes;
        [SerializeField] private Renderer[] skin = System.Array.Empty<Renderer>();
        [SerializeField] private GameObject ashwingOutfit, marchOutfit;
        [SerializeField] private Renderer[] outfitHair = System.Array.Empty<Renderer>();
        private MaterialPropertyBlock properties;
        private bool helmet;
        private int hairstyle;
        public int AppliedCode { get; private set; } = -1;

        public void Apply(CharacterAppearance appearance)
        {
            if (AppliedCode == appearance.Code) return;
            int bodyPreset = appearance.Get(AppearanceSlot.Body);
            foreach (var renderer in body)
            {
                SetShape(renderer, BodyShape, bodyPreset < 3 ? bodyPreset * 50f : 0f);
                // Leave room under the March diagonal strap and the Ashwing breastplate.
                SetShape(renderer, BroadShape, bodyPreset == 3 ? 55f : 0f);
            }
            int facePreset = appearance.Get(AppearanceSlot.Face);
            SetShape(face, NarrowFaceShape, facePreset == 1 ? 100f : 0f);
            SetShape(face, SquareFaceShape, facePreset == 2 ? 100f : 0f);
            SetShape(face, CheekShape, facePreset == 3 ? 100f : 0f);
            hairstyle = appearance.Get(AppearanceSlot.Hairstyle);
            SetShape(hair, CropShape, hairstyle == 2 ? 100f : 0f);
            SetShape(hair, QuiffShape, hairstyle == 3 ? 100f : 0f);
            RefreshHair();

            int skinTone = appearance.Get(AppearanceSlot.SkinTone);
            var skinTint = skinTone switch
            {
                1 => new Color(1.10f, 1.03f, 1.01f),
                2 => new Color(.82f, .69f, .57f),
                3 => new Color(.51f, .34f, .29f),
                _ => Color.white
            };
            foreach (var renderer in skin) SetColor(renderer, 0, skinTint);
            SetColor(eyes, 2, skinTint); // Lid margin follows skin, while cornea stays untouched.

            int hairColor = appearance.Get(AppearanceSlot.HairColor);
            var hairTint = hairColor switch
            {
                1 => new Color(.29f, .35f, .46f),
                2 => new Color(2.15f, 1.08f, .72f),
                3 => new Color(1.68f, 2.03f, 2.40f),
                _ => Color.white
            };
            if (hair != null)
            {
                int slots = hair.sharedMaterials.Length;
                for (int i = 0; i < slots; i++) SetColor(hair, i, hairTint);
            }
            SetColor(brows, 0, hairTint);
            foreach (var piece in outfitHair)
                if (piece != null)
                    for (int i = 0; i < piece.sharedMaterials.Length; i++) SetColor(piece, i, hairTint);

            int eyeColor = appearance.Get(AppearanceSlot.EyeColor);
            var eyeTint = eyeColor switch
            {
                1 => new Color(1.65f, 1.42f, .91f),
                2 => new Color(.72f, 1.85f, 1.24f),
                3 => new Color(.67f, 1.68f, 3.25f),
                _ => Color.white
            };
            SetColor(eyes, 0, eyeTint);
            AppliedCode = appearance.Code;
        }

        public void SetHelmet(bool value)
        {
            helmet = value;
            RefreshHair();
        }

        private void RefreshHair()
        {
            if (hair != null) hair.forceRenderingOff = helmet || hairstyle == 1;
            // The Ashwing add-on protrudes through the Scout fringe. The base mesh supplies
            // the complete swept cut. March has its own longer locks and beard.
            foreach (var piece in outfitHair)
                if (piece != null) piece.forceRenderingOff = helmet || hairstyle != 0 ||
                    (ashwingOutfit && piece.transform.IsChildOf(ashwingOutfit.transform));
        }

        public void SetMarchOutfit(bool march)
        {
            if (ashwingOutfit != null && ashwingOutfit.activeSelf == march) ashwingOutfit.SetActive(!march);
            if (marchOutfit != null && marchOutfit.activeSelf != march) marchOutfit.SetActive(march);
        }

        private static void SetShape(SkinnedMeshRenderer renderer, string shape, float weight)
        {
            if (renderer == null || renderer.sharedMesh == null) return;
            int index = renderer.sharedMesh.GetBlendShapeIndex(shape);
            if (index >= 0) renderer.SetBlendShapeWeight(index, weight);
        }

        private void SetColor(Renderer renderer, int slot, Color tint)
        {
            if (renderer == null) return;
            var materials = renderer.sharedMaterials;
            if (slot >= materials.Length || materials[slot] == null || !materials[slot].HasProperty(BaseColor)) return;
            properties ??= new MaterialPropertyBlock();
            renderer.GetPropertyBlock(properties, slot);
            properties.SetColor(BaseColor, materials[slot].GetColor(BaseColor) * tint);
            renderer.SetPropertyBlock(properties, slot);
        }
    }
}
