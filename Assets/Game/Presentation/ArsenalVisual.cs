using System.Collections.Generic;
using HeroesOfDragonland.Items;
using UnityEngine;

namespace HeroesOfDragonland.Presentation
{
    // One rigid mesh per design. Reuse it across finishes and mirror paired pieces.
    internal static class ArsenalVisual
    {
        private static readonly Dictionary<(int, ItemRarity, bool), Material> finishes = new();
        private static readonly Color32[] lights =
        {
            new(0,0,0,255), new(82,230,123,255), new(62,157,255,255),
            new(186,86,255,255), new(255,154,39,255), new(72,255,245,255)
        };
        private static Material cinders;
        internal static int PartCount(EquipmentSlot slot) => slot is EquipmentSlot.Hands or
            EquipmentSlot.Legs or EquipmentSlot.Boots or EquipmentSlot.Shoulders ? 2 : 1;

        private static Material Finish(ItemDefinition item)
        {
            int order = item.ArsenalOrder;
            var key = (order, item.Rarity, item.Weapon?.Archetype == WeaponArchetype.Staff);
            if (finishes.TryGetValue(key, out var mat) && mat != null) return mat;
            mat = new Material(Resources.Load<Shader>("Arsenal/ForgedMetal"))
                { name = "Forged " + order + " " + item.Rarity, hideFlags = HideFlags.HideAndDontSave };
            mat.SetColor("_Plate", order switch
            {
                1 => new Color32(60,82,109,255), 2 => new Color32(84,46,54,255), _ => new Color32(88,82,77,255)
            });
            mat.SetColor("_Gold", order switch
            {
                1 => new Color32(177,192,209,255), 2 => new Color32(195,109,58,255), _ => new Color32(202,144,71,255)
            });
            mat.SetFloat("_Rank", (int)item.Rarity);
            mat.SetColor("_Soul", lights[(int)item.Rarity]);
            if (item.Rarity == ItemRarity.Common)
            {
                mat.SetColor("_Plate", new Color32(100, 97, 91, 255));
                mat.SetColor("_Gold", new Color32(109, 99, 82, 255));
            }
            if (item.Weapon?.Archetype == WeaponArchetype.Staff)
                mat.SetColor("_EmissionColor", (Color)lights[(int)item.Rarity] * .32f);
            return finishes[key] = mat;
        }

        // One rigid layer per rarity. Inactive layers take no part in the LOD or shadow passes.
        private static Renderer[] Layers(GameObject root, Material material, ItemRarity quality)
        {
            var visible = new List<Renderer>(6);
            foreach (var mesh in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                int rank = mesh.name.StartsWith("Rank", System.StringComparison.Ordinal) && mesh.name.Length > 4
                    ? mesh.name[4] - '0' : 0;
                if (rank > (int)quality) { mesh.gameObject.SetActive(false); continue; }
                mesh.sharedMaterial = material;
                visible.Add(mesh);
            }
            return visible.ToArray();
        }

        private static void Coat(GameObject piece, ItemDefinition item)
        {
            var surface = Finish(item);
            var near = Layers(piece, surface, item.Rarity);
            var lod = Resources.Load<GameObject>("Arsenal/Distance/" + item.ArsenalModel + "LOD");
            if (!lod) return;
            var distant = EquipmentVisualSafety.Spawn(lod, piece.transform);
            if (!distant) return;
            var far = Layers(distant, surface, item.Rarity);
            var group = piece.AddComponent<LODGroup>();
            float threshold = item.EquipmentSlot switch
            {
                EquipmentSlot.MainHand => .14f,
                EquipmentSlot.OffHand => .09f,
                EquipmentSlot.Ring1 => .009f,
                _ => .048f
            };
            group.SetLODs(new[]
            {
                new LOD(threshold, near),
                new LOD(.001f, far)
            });
            group.RecalculateBounds();
        }

        internal static bool Wear(CharacterVisual visual, GameObject prefab, ItemDefinition item,
            EquipmentSlot slot, List<GameObject> parts)
        {
            var animator = visual.Animator;
            if (animator == null || !animator.isHuman || !prefab) return false;
            var skins = visual.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < PartCount(slot); ++i)
            {
                bool left = slot == EquipmentSlot.Ring1 || (slot != EquipmentSlot.Ring2 && i == 0);
                float side = left ? -1f : 1f;
                HumanBodyBones bone;
                Vector3 center;
                var rotation = Quaternion.identity;
                switch (slot)
                {
                    case EquipmentSlot.Head:
                        bone = HumanBodyBones.Head; center = new(0, 1.685f, 0); break;
                    case EquipmentSlot.Chest:
                        bone = HumanBodyBones.Chest; center = new(0, 1.28f, 0); break;
                    case EquipmentSlot.Shoulders:
                        bone = left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm;
                        center = new(.273f * side, 1.436f, 0); break;
                    case EquipmentSlot.Hands:
                    case EquipmentSlot.Ring1:
                    case EquipmentSlot.Ring2:
                        bone = left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand;
                        center = slot == EquipmentSlot.Hands ? new(.837f * side, 1.42f, 0)
                            : new(.916f * side, 1.47f, .013f);
                        rotation = Quaternion.Euler(0, 0, 90 * side);
                        break;
                    case EquipmentSlot.Legs:
                        bone = left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg;
                        center = new(.11f * side, .306f, 0); break;
                    case EquipmentSlot.Boots:
                        bone = left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot;
                        center = new(.11f * side, .102f, 0); break;
                    default: return false;
                }
                var parent = animator.GetBoneTransform(bone);
                var part = EquipmentVisualSafety.Spawn(prefab, parent);
                if (!part) return false;
                parts.Add(part);
                // Fit in the bind pose, even for mid-attack equips on remote players.
                var mount = BindMount(skins, visual.transform, parent);
                part.transform.localPosition = mount.MultiplyPoint3x4(center);
                part.transform.localRotation = mount.rotation * rotation;
                part.transform.localScale = Vector3.Scale(mount.lossyScale, new Vector3(side, 1, 1));
                Coat(part, item);
            }
            return true;
        }

        private static Matrix4x4 BindMount(SkinnedMeshRenderer[] skins, Transform root, Transform bone)
        {
            foreach (var skin in skins)
            {
                if (!skin.sharedMesh) continue;
                int index = System.Array.IndexOf(skin.bones, bone);
                if (index >= 0 && index < skin.sharedMesh.bindposeCount)
                    return skin.sharedMesh.bindposes[index] * skin.transform.worldToLocalMatrix * root.localToWorldMatrix;
            }
            return bone.worldToLocalMatrix * root.localToWorldMatrix;
        }

        internal static void Grip(Transform part, ItemDefinition item)
        {
            part.localPosition = Vector3.zero;
            if (item.IsQuiver)
            {
                // Strap against the outside of the drawing hand, leaving the fingers free.
                part.localPosition = new Vector3(.06f, -.115f, -.025f);
                part.localRotation = Quaternion.Euler(0, 180, -78);
            }
            else if (item.EquipmentSlot == EquipmentSlot.OffHand)
            {
                part.localRotation = Quaternion.identity;
                part.localPosition = Vector3.forward * .04f;
            }
            else part.localRotation = item.Weapon.Archetype == WeaponArchetype.Bow
                ? Quaternion.Euler(0, -90, 0) : Quaternion.Euler(90, 0, 0);
        }

        private static void Socket(Transform parent, string name, float height)
        {
            var point = new GameObject(name).transform;
            point.SetParent(parent, false);
            point.localPosition = Vector3.up * height;
        }

        internal static void Arm(GameObject instance, ItemDefinition item)
        {
            if (item.IsArsenal)
            {
                Grip(instance.transform, item);
                Coat(instance, item);
            }
            if (item.Rarity == ItemRarity.Common) return;
            if (!cinders) cinders = new Material(Resources.Load<Shader>("Arsenal/Cinders"))
                { hideFlags = HideFlags.HideAndDontSave };
            int rank = (int)item.Rarity;
            bool shield = !item.IsQuiver && item.EquipmentSlot == EquipmentSlot.OffHand;
            bool bow = item.Weapon?.Archetype == WeaponArchetype.Bow;
            float length = item.Weapon?.Archetype switch
            {
                WeaponArchetype.Greatsword or WeaponArchetype.Spear => 1.4f,
                WeaponArchetype.Staff => 1.24f, _ => 1f
            };
            if (item.IsArsenal && !shield && !bow && !item.IsQuiver)
            {
                Socket(instance.transform, "Socket_Grip", 0);
                Socket(instance.transform, "Socket_Tip", length);
                if (item.Weapon.Archetype == WeaponArchetype.Staff)
                    Socket(instance.transform, "Socket_Focus", 1.185f);
            }
            Vector3 axis = item.IsArsenal || bow ? Vector3.up : Vector3.forward;
            var aura = new GameObject("Cinders " + item.Rarity);
            aura.SetActive(false);
            aura.transform.SetParent(instance.transform, false);
            aura.transform.localPosition = item.IsQuiver ? Vector3.up * .32f : shield ? Vector3.forward * .11f : bow ? Vector3.right * .08f : axis * (.61f * length);
            var ps = aura.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 68;
            main.startSpeed = new ParticleSystem.MinMaxCurve(.025f, .07f + rank * .038f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(.32f, .54f + .12f * rank);
            main.startSize = new ParticleSystem.MinMaxCurve(.016f, .036f + .013f * rank);
            main.startColor = (Color)lights[rank];
            var emission = ps.emission;
            emission.rateOverTime = 3 + rank * rank * 2;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = item.IsQuiver ? new(.19f, .22f, .15f) : shield ? new(.48f, .55f, .06f) : bow ? new(.15f, 1.54f, .04f)
                : axis * (.78f * length) + Vector3.one * .045f;
            shape.randomDirectionAmount = .86f;
            if (rank >= (int)ItemRarity.Mythic)
            {
                var spin = ps.velocityOverLifetime;
                spin.enabled = true;
                spin.space = ParticleSystemSimulationSpace.Local;
                if (shield) spin.orbitalZ = rank * .16f;
                else if (axis == Vector3.up) spin.orbitalY = rank * .32f;
                else spin.orbitalZ = rank * .32f;
            }
            var life = ps.colorOverLifetime;
            life.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .16f), new GradientAlphaKey(0, 1) });
            life.color = fade;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = cinders;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            aura.SetActive(true);
        }
    }
}
