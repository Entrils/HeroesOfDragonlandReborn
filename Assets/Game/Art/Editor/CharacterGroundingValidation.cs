using System;
using System.Threading.Tasks;
using HeroesOfDragonland.Presentation;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HeroesOfDragonland.Art.Editor
{
    public static class CharacterGroundingValidation
    {
        public static string Status { get; private set; } = "Not run";

        [MenuItem("Heroes of Dragonland/Characters/Validate M125 Grounding")]
        public static async void Run()
        {
            if (!Application.isPlaying || Status == "Running") return;
            Status = "Running";
            var origin = new Vector3(0, 100, 0);
            var fixture = new GameObject("M125 temporary platforms");
            try
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Characters/Prefabs/PV_BorderScout.prefab");
                var actor = Object.Instantiate(prefab, origin, Quaternion.identity, fixture.transform);
                var separation = Vector3.right * 4;
                var control = Object.Instantiate(prefab, origin + separation, Quaternion.identity, fixture.transform)
                    .GetComponent<CharacterVisual>();
                var controlLeft = control.Animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                var controlRight = control.Animator.GetBoneTransform(HumanBodyBones.RightFoot);
                var visual = actor.GetComponent<CharacterVisual>();
                var animator = visual.Animator;
                var left = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                var right = animator.GetBoneTransform(HumanBodyBones.RightFoot);
                var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                var spine = animator.GetBoneTransform(HumanBodyBones.Spine);
                Transform Pad(float x)
                {
                    var box = new GameObject("Foot support").AddComponent<BoxCollider>();
                    box.transform.SetParent(fixture.transform);
                    box.size = new Vector3(1, .2f, 2);
                    box.center = Vector3.down * .1f;
                    box.transform.position = origin + Vector3.right * x;
                    return box.transform;
                }
                var a = Pad(-.5f);
                var b = Pad(.5f);
                async Task Pose(CharacterVisualState state, float seconds)
                {
                    Physics.SyncTransforms();
                    float elapsed = 0;
                    do
                    {
                        await Awaitable.NextFrameAsync();
                        visual.Apply(state, Time.deltaTime);
                        control.Apply(state, Time.deltaTime);
                        await Awaitable.EndOfFrameAsync();
                        elapsed += Time.deltaTime;
                    } while (elapsed < seconds);
                }

                await Pose(default, .3f);
                // Hold one real idle sample to isolate the additive pose from clip motion.
                animator.speed = control.Animator.speed = 0;
                await Pose(default, .1f);
                Vector3 l = left.position, r = right.position;
                float y = hips.position.y;
                Quaternion rotation = left.rotation;
                Check(l.x < origin.x && r.x > origin.x, "initial stance");
                a.position += Vector3.up * .12f;
                b.position -= Vector3.up * .06f;
                await Pose(default, .45f);
                float error = Mathf.Max(Vector3.Distance(left.position, l + Vector3.up * .12f),
                    Vector3.Distance(right.position, r - Vector3.up * .06f));
                Check(error < .005f && Mathf.Abs(hips.position.y - y + .06f) < .005f, "step error " + error);
                Check(actor.transform.position == origin && !animator.applyRootMotion, "unchanged gameplay origin");

                a.position = origin - Vector3.right * .5f;
                b.position = origin + Vector3.right * .5f;
                a.rotation = b.rotation = Quaternion.Euler(-18, 0, 0);
                await Pose(default, .4f);
                float angle = Quaternion.Angle(left.rotation, a.rotation * rotation);
                Check(angle < 1 && Mathf.Abs(left.position.y - l.y - (l.z - origin.z) * Mathf.Tan(18 * Mathf.Deg2Rad)) < .005f,
                    "slope alignment " + angle);
                a.gameObject.SetActive(false);
                b.gameObject.SetActive(false);
                await Pose(default, .4f);
                Check(Vector3.Distance(left.position, l) < .002f && Quaternion.Angle(left.rotation, rotation) < .15f,
                    "no stale support over a gap");
                await Pose(new CharacterVisualState { LocalVelocity = new Vector2(4, 0), Speed = 4, LockedOn = true }, .35f);
                var bent = spine.localRotation;
                visual.enabled = false;
                Check(Quaternion.Angle(bent, spine.localRotation) > .8f, "weight transfer");
                visual.enabled = true;
                animator.speed = control.Animator.speed = 1;
                a.gameObject.SetActive(true);
                a.rotation = Quaternion.identity;
                a.position += Vector3.up * .12f;
                await Pose(default, .35f);
                Check(left.position.y - controlLeft.position.y > .10f, "step before jump");
                // Compare simultaneous samples of the same airborne clip over a step and over a gap.
                float Difference() => Mathf.Max(Vector3.Distance(left.position + separation, controlLeft.position),
                    Vector3.Distance(right.position + separation, controlRight.position));
                await Pose(new CharacterVisualState { Airborne = true, VerticalSpeed = 2 }, .2f);
                Check(Difference() < .002f && visual.AirState == CharacterAirState.Jump,
                    "free airborne foot " + Difference());
                await Pose(default, .55f);
                Check(Mathf.Abs(left.position.y - controlLeft.position.y - .12f) < .005f, "landing recovery");
                visual.enabled = false;
                control.enabled = false;
                Check(Difference() < .002f, "disable restores both legs " + Difference());
                Status = $"PASS step error {error * 1000:F2} mm, slope error {angle:F2} deg, gap, strafe, jump, landing and reset";
                Debug.Log("[M125] " + Status);
            }
            catch (Exception e)
            {
                Status = "FAIL " + e.Message;
                Debug.LogException(e);
            }
            finally { Object.Destroy(fixture); }
        }

        private static void Check(bool success, string message)
        {
            if (!success) throw new InvalidOperationException("[M125] " + message);
        }
    }
}
