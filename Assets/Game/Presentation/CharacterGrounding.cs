using HeroesOfDragonland.Combat;
using UnityEngine;

namespace HeroesOfDragonland.Presentation
{
    // Applied after the Humanoid clip. Keep the bend plane and lengths from this frame's pose.
    internal sealed class CharacterGrounding
    {
        private sealed class Leg
        {
            private readonly Transform thigh, shin, foot;
            private readonly float sole;
            private Quaternion thighPose, shinPose, footPose, tilt;
            private Vector3 normal = Vector3.up;
            private float height;
            private bool applied;

            internal Leg(Transform root, Animator animator, bool left)
            {
                thigh = animator.GetBoneTransform(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
                shin = animator.GetBoneTransform(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
                foot = animator.GetBoneTransform(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
                sole = Mathf.Clamp(foot.position.y - root.position.y, .055f, .16f);
            }

            internal float Probe(Transform root, PhysicsScene scene, RaycastHit[] hits, float blend)
            {
                Vector3 origin = foot.position;
                float lift = origin.y - root.position.y - sole;
                float contact = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.025f, .13f, lift));
                origin.y = root.position.y + .32f;
                int count = contact > 0 ? scene.Raycast(origin, Vector3.down, hits, .64f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) : 0;
                float nearest = float.PositiveInfinity, offset = 0;
                Vector3 up = Vector3.up;
                for (int i = 0; i < count; i++)
                {
                    ref var hit = ref hits[i];
                    float rise = hit.point.y - root.position.y;
                    if (hit.distance >= nearest || hit.normal.y < .72f || Mathf.Abs(rise) > .24f) continue;
                    var surface = hit.collider;
                    if (surface is CharacterController || surface.attachedRigidbody ||
                        surface.GetComponentInParent<DamageReceiver>()) continue;
                    nearest = hit.distance;
                    offset = rise;
                    up = hit.normal;
                }
                height = Mathf.Lerp(height, offset, blend);
                normal = Vector3.Slerp(normal, up, blend);
                // A swinging foot must keep its authored clearance, even when leaving a step.
                Vector3 soleNormal = Vector3.RotateTowards(Vector3.up, normal, 32 * Mathf.Deg2Rad, 0);
                tilt = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, soleNormal), contact);
                return height * contact;
            }

            internal void Solve(Vector3 forward, float delta)
            {
                if (Mathf.Abs(delta) < .0001f && tilt.w > .999999f) return;
                Vector3 hip = thigh.position, knee = shin.position, ankle = foot.position;
                Vector3 axis = ankle + Vector3.up * delta - hip;
                float upper = (knee - hip).magnitude, lower = (ankle - knee).magnitude;
                if (upper < .01f || lower < .01f || axis.sqrMagnitude < .0001f) return;
                float reach = Mathf.Clamp(axis.magnitude, Mathf.Abs(upper - lower) + .001f, upper + lower - .0001f);
                axis.Normalize();
                float along = (upper * upper - lower * lower + reach * reach) / (2 * reach);
                float outwards = Mathf.Sqrt(Mathf.Max(0, upper * upper - along * along));
                Vector3 pole = Vector3.ProjectOnPlane(knee - hip, ankle - hip);
                if (pole.sqrMagnitude < .0004f) pole = forward;
                pole = Vector3.ProjectOnPlane(pole, axis).normalized;
                Vector3 joint = hip + axis * along + pole * outwards;
                thighPose = thigh.localRotation;
                shinPose = shin.localRotation;
                footPose = foot.localRotation;
                applied = true;
                Quaternion rotation = foot.rotation;
                thigh.rotation = Quaternion.FromToRotation(knee - hip, joint - hip) * thigh.rotation;
                shin.rotation = Quaternion.FromToRotation(foot.position - shin.position,
                    hip + axis * reach - shin.position) * shin.rotation;
                foot.rotation = tilt * rotation;
            }

            internal void Restore()
            {
                if (!applied) return;
                thigh.localRotation = thighPose;
                shin.localRotation = shinPose;
                foot.localRotation = footPose;
                applied = false;
            }

            internal void Reset()
            {
                height = 0;
                normal = Vector3.up;
            }
        }

        private readonly Transform root, hips;
        private readonly float breathPhase;
        private readonly Leg left, right;
        private readonly RaycastHit[] hits = new RaycastHit[8];
        private Vector3 restHips, lastPosition, lean;
        private float lastYaw, lastSpeed, drop;
        private bool sampled, applied;

        internal CharacterGrounding(Transform root, Animator animator)
        {
            this.root = root;
            breathPhase = root.GetEntityId().GetHashCode() % 17;
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            left = new Leg(root, animator, true);
            right = new Leg(root, animator, false);
        }

        internal Vector3 Apply(CharacterVisualState state, float landing, float dt)
        {
            if (state.Airborne || state.Staggered || state.Dead || state.Dodging)
            {
                Reset();
                return Vector3.zero;
            }
            if ((root.position - lastPosition).sqrMagnitude > 4) Reset();
            float blend = 1 - Mathf.Exp(-24 * dt);
            var scene = root.gameObject.scene.GetPhysicsScene();
            float l = left.Probe(root, scene, hits, blend);
            float r = right.Probe(root, scene, hits, blend);
            float crouch = Mathf.Clamp(Mathf.Min(l, r), -.13f, .07f);
            drop = Mathf.Lerp(drop, crouch, blend);
            float shift = drop - .035f * Mathf.Sin(Mathf.PI * landing / .16f);
            restHips = hips.localPosition;
            applied = true;
            if (Mathf.Abs(shift) > .00001f) hips.position += Vector3.up * shift;
            left.Solve(root.forward, l - shift);
            right.Solve(root.forward, r - shift);

            float yaw = root.eulerAngles.y;
            float turn = sampled && dt > 0 ? Mathf.Clamp(Mathf.DeltaAngle(lastYaw, yaw) / (220 * dt), -1, 1) : 0;
            float acceleration = sampled && dt > 0 ? Mathf.Clamp((state.Speed - lastSpeed) / (15 * dt), -1, 1) : 0;
            float pace = Mathf.Clamp01(state.Speed / 5);
            float stride = Mathf.Clamp(state.LocalVelocity.y / 5, -1, 1);
            float strafe = Mathf.Clamp(state.LocalVelocity.x / 4, -1, 1);
            float breath = .75f * Mathf.Sin(Time.time * 2.25f + breathPhase) * (1 - pace);
            var desired = new Vector3(3 * stride + 4 * acceleration + breath, 6 * turn, -5 * turn * pace - 3 * strafe);
            lean = Vector3.Lerp(lean, desired, 1 - Mathf.Exp(-10 * dt));
            lastPosition = root.position;
            lastSpeed = state.Speed;
            lastYaw = yaw;
            sampled = true;
            return state.Attacking || state.HitReacting ? Vector3.zero : state.Blocking ? lean * .35f : lean;
        }

        internal void Restore()
        {
            if (!applied) return;
            hips.localPosition = restHips;
            left.Restore();
            right.Restore();
            applied = false;
        }

        internal void Reset()
        {
            sampled = false;
            lean = Vector3.zero;
            drop = 0;
            left.Reset();
            right.Reset();
        }
    }
}
