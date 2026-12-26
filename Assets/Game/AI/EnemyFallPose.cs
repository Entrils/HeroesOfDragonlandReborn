using System.Collections.Generic;
using UnityEngine;

namespace HeroesOfDragonland.AI
{
    // Bend the rig from the actual pose at contact. Never rotate the nav agent or its colliders.
    internal sealed class EnemyFallPose
    {
        private struct Joint
        {
            public Transform Bone;
            public Quaternion Rest;
            public Vector3 Axis;
            public float Degrees;
        }

        private readonly List<Joint> joints = new(12);
        private readonly Transform model;
        private readonly bool animal;
        private readonly float height;
        private Vector3 origin, direction, desired;
        private Quaternion orientation;
        private float start;
        private bool execution, settled;

        internal EnemyFallPose(Transform model, EnemyArchetype kind)
        {
            this.model = model;
            animal = kind is EnemyArchetype.Wolf or EnemyArchetype.Bear;
            height = kind == EnemyArchetype.Bear ? .46f : animal ? .27f : .31f;
            origin = model.localPosition;
            orientation = model.localRotation;
            start = Time.time;
            direction = desired = animal ? Vector3.right : -Vector3.forward;
            foreach (var bone in model.GetComponentsInChildren<Transform>())
            {
                if (bone == model || !bone.parent) continue;
                float angle = bone.name switch
                {
                    "Chest" => animal ? 7 : 12, "Head" => 17, "Neck" => 8,
                    "LeftUpperLeg" => -35, "RightUpperLeg" => -24,
                    "LeftLowerLeg" => 63, "RightLowerLeg" => 43,
                    "LeftUpperArm" => -17, "RightUpperArm" => -31,
                    "LeftLowerArm" => -22, "RightLowerArm" => -12,
                    _ => 0
                };
                if (angle == 0) continue;
                joints.Add(new Joint
                {
                    Bone = bone, Rest = bone.localRotation, Degrees = angle,
                    Axis = bone.parent.InverseTransformDirection(model.right)
                });
            }
        }

        internal void Direct(Vector3 worldDirection, bool finisher)
        {
            if (Time.time - start > .25f) return;
            Vector3 local = model.parent.InverseTransformDirection(worldDirection);
            local.y = 0;
            if (local.sqrMagnitude > .001f)
            {
                desired = local.normalized;
                if (animal) desired = new Vector3(local.x < 0 ? -1 : 1, 0, local.z * .16f).normalized;
            }
            execution = finisher;
        }

        internal void Sample()
        {
            if (settled) return;
            float age = Time.time - start;
            settled = age > .8f;
            if (age <= .001f) direction = desired;
            else direction = Vector3.Slerp(direction, desired, 1 - Mathf.Exp(-24 * Time.deltaTime));
            direction.y = 0;
            if (direction.sqrMagnitude < .01f) direction = desired;
            direction.Normalize();
            float t = Mathf.Clamp01((age - (execution ? .073f : .018f)) / (execution ? .42f : .56f));
            float drop = t * t * (1.72f - .72f * t);
            float fold = Mathf.SmoothStep(0, 1, t * 2.45f) * (1 - .63f * Mathf.SmoothStep(0, 1, (t - .55f) * 2.22f));
            float bounceTime = Mathf.Max(0, age - (execution ? .493f : .578f));
            float bounce = Mathf.Sin(Mathf.Min(Mathf.PI, bounceTime * 21)) * (execution ? .052f : .03f);
            float lift = height * drop + bounce - (animal ? .04f : .13f) * Mathf.Sin(Mathf.PI * t);
            float push = Mathf.SmoothStep(0, 1, t * 1.6f) * (execution ? .34f : .12f);
            var tilt = Quaternion.AngleAxis(drop * 88 - bounce * 45, Vector3.Cross(Vector3.up, direction));
            model.SetLocalPositionAndRotation(origin + direction * push + Vector3.up * lift, tilt * orientation);
            foreach (var joint in joints)
                if (joint.Bone) joint.Bone.localRotation = Quaternion.AngleAxis(joint.Degrees * fold, joint.Axis) * joint.Rest;
        }

        internal void Restore()
        {
            foreach (var joint in joints)
                if (joint.Bone) joint.Bone.localRotation = joint.Rest;
        }
    }
}
