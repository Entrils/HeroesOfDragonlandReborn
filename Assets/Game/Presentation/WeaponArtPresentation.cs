using HeroesOfDragonland.Combat;
using HeroesOfDragonland.Multiplayer;
using HeroesOfDragonland.Presentation.Vfx;
using UnityEngine;

namespace HeroesOfDragonland.Presentation
{
    // Additive pose over locomotion. Only the visible skeleton turns during the axe spin.
    [DefaultExecutionOrder(245), DisallowMultipleComponent]
    internal sealed class WeaponArtPresentation : MonoBehaviour
    {
        private NetworkPlayerCombat network;
        private WeaponArts local;
        private CharacterVisual visual;
        private BowPresentation bow;
        private WeaponArtTrails trails;
        private readonly Transform[] posed = new Transform[10];
        private readonly Quaternion[] saved = new Quaternion[10];
        private int count;
        private Animator rig;
        private float clock;
        private int startTick;
        private WeaponArt last;

        private void Awake()
        {
            network = GetComponent<NetworkPlayerCombat>();
            local = GetComponent<WeaponArts>();
        }

        private void Update() => Restore();
        private void Restore()
        {
            while (count > 0)
            {
                --count;
                if (posed[count]) posed[count].localRotation = saved[count];
            }
        }

        private void OnDisable()
        {
            Restore();
            trails?.Hide();
            last = WeaponArt.None;
        }

        private void LateUpdate()
        {
            if (Application.isBatchMode) return;
            var rules = local.Rules;
            var facing = local.Facing;
            var center = local.Center;
            float t = local.Elapsed;
            if (network != null)
            {
                if (network.Object == null || !network.Object.IsValid || !network.Runner.IsRunning)
                { OnDisable(); return; }
                rules = WeaponArtRules.For(network.ActiveArt, network.ArtRarity);
                facing = network.ArtFacing;
                center = network.ArtCenter;
                // Interpolate between simulation ticks while keeping the pose aligned on late join.
                float age = Mathf.Max(0, network.Runner.Tick.Raw - network.ArtStartTick) * network.Runner.DeltaTime;
                if (last != rules.Art || startTick != network.ArtStartTick) clock = age;
                else clock = Mathf.Clamp(clock + Time.deltaTime, age, age + network.Runner.DeltaTime);
                startTick = network.ArtStartTick;
                t = clock;
            }
            if (rules.Art == WeaponArt.None || t >= rules.Duration)
            {
                if (last != WeaponArt.None) trails?.Hide();
                last = WeaponArt.None;
                return;
            }
            if (!visual) visual = GetComponentInChildren<CharacterVisual>(true);
            if (visual && visual.Animator && visual.Animator.isHuman)
            {
                rig = visual.Animator;
                Pose(rules, t);
            }
            trails ??= new WeaponArtTrails(transform);
            trails.Draw(rules, t, BowShot.Origin(transform), center, facing);
            last = rules.Art;
        }

        private void Rotate(Transform bone, Quaternion rotation)
        {
            if (!bone) return;
            posed[count] = bone;
            saved[count++] = bone.localRotation;
            bone.rotation = rotation * bone.rotation;
        }

        private void Point(HumanBodyBones start, HumanBodyBones end, Vector3 direction, float weight)
        {
            Transform a = rig.GetBoneTransform(start), b = rig.GetBoneTransform(end);
            if (a && b) Rotate(a, Quaternion.Slerp(Quaternion.identity,
                Quaternion.FromToRotation(b.position - a.position, direction), weight));
        }

        private void Arm(bool left, Vector3 upper, Vector3 lower, float weight)
        {
            var elbow = left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm;
            Point(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm, elbow, upper, weight);
            Point(elbow, left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand, lower, weight);
        }

        private static float Ease(float a, float b, float t) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));

        private void Pose(WeaponArtRules rules, float t)
        {
            float weight = Ease(0, rules.First * .63f, t) * (1 - Ease(rules.Duration - .24f, rules.Duration, t));
            float strike = Ease(rules.First - .14f, rules.First + .06f, t);
            Vector3 f = transform.forward, r = transform.right, u = Vector3.up;
            var spine = rig.GetBoneTransform(HumanBodyBones.Spine);
            void Torso(float twist, float pitch) => Rotate(spine, Quaternion.AngleAxis(twist * weight, u)
                * Quaternion.AngleAxis(pitch * weight, r));
            switch (rules.Art)
            {
                case WeaponArt.BladeDance:
                    float swing = -Mathf.Sin((t - rules.First) * Mathf.PI / rules.Interval);
                    float high = Mathf.Sin(2 * (t - rules.First) * Mathf.PI / rules.Interval);
                    Torso(swing * 39, 9 + high * 5);
                    Arm(false, f + r * (swing * 1.3f + .2f) - u * .36f,
                        f + r * swing + u * (.28f - .6f * high), weight);
                    break;
                case WeaponArt.Bastion:
                    float bash = strike - Ease(.31f, .58f, t);
                    Torso(12 + bash * 21, 4 + bash * 19);
                    Arm(true, f - u * (1 - bash) - r * .24f, f * (bash + .1f) + u * (1.1f - bash), weight);
                    break;
                case WeaponArt.Impale:
                    float thrust = Ease(.16f, .38f, t) - Ease(.45f, .7f, t);
                    Torso(36 - thrust * 68, 3 + thrust * 24);
                    Arm(false, Vector3.Lerp(r - u - f, f - .22f * u, thrust), f + u * .18f, weight);
                    Arm(true, f - r - u, -f - u, weight * thrust);
                    break;
                case WeaponArt.Earthsplitter:
                    Torso(14 - strike * 24, -23 + strike * 57);
                    Vector3 chop = Vector3.Slerp(u + f * .3f, f - u * .9f, strike);
                    Arm(false, chop + r * .15f, chop - r * .52f, weight);
                    Arm(true, chop - r * .15f, chop + r * .52f, weight);
                    break;
                case WeaponArt.Whirlwind:
                    float turn = Ease(.1f, rules.Duration - .13f, t);
                    Rotate(rig.GetBoneTransform(HumanBodyBones.Hips), Quaternion.AngleAxis(720 * turn, u));
                    Vector3 radial = Quaternion.AngleAxis(720 * turn, u) * f;
                    Vector3 side = Vector3.Cross(u, radial);
                    Torso(-28, 12);
                    Arm(false, radial + side * .65f - u * .5f, radial - side * .45f, weight);
                    Arm(true, radial - u * .55f, radial + side * .9f, weight);
                    break;
                case WeaponArt.ArrowRain:
                    float draw = Ease(0, .38f, t);
                    float release = 1 - Ease(.42f, .63f, t);
                    Torso(22 * release, -32 * release);
                    if (!bow) bow = GetComponent<BowPresentation>();
                    bow?.ArtDraw(draw, release);
                    break;
                case WeaponArt.Abyss:
                    Torso(22 - strike * 34, -9 + strike * 19);
                    Arm(false, f + r * .38f + u * (1 - strike), f * strike + u * (1.4f - strike), weight);
                    Arm(true, f - r - u * .6f, f + u * (.7f + .3f * Mathf.Sin(t * 11)), weight);
                    break;
            }
        }
    }
}
