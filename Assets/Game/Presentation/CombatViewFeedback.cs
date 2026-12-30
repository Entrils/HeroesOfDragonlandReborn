using HeroesOfDragonland.Player;
using HeroesOfDragonland.Combat;
using HeroesOfDragonland.Profiles;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace HeroesOfDragonland.Presentation
{
    [DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    internal sealed class CombatViewFeedback : MonoBehaviour
    {
        private Camera view;
        private ThirdPersonCamera follow;
        private Transform observedTarget;
        private bool HasView => view.isActiveAndEnabled && follow != null && follow.isActiveAndEnabled
            && observedTarget != null && follow.Target == observedTarget;
        private Gamepad pad;
        private float shake, rumble, duration = .12f;
        private Vector3 kick;
        private float Envelope => Mathf.Clamp01((float)(until - Time.unscaledTimeAsDouble) / duration);
        private double until, nextPulse;
        private readonly (Vector3 incoming, Color tint, double until)[] indicators = new (Vector3, Color, double)[3];
        private bool shifted;

        internal static void Pulse(ThirdPersonCamera camera, Vector3 direction, float shake, float rumble, bool received,
            DamageImpactCue cue)
        {
            var feedback = camera.GetComponent<CombatViewFeedback>();
            if (feedback == null) feedback = camera.gameObject.AddComponent<CombatViewFeedback>();
            if (!feedback.isActiveAndEnabled || !Application.isFocused) return;
            var now = Time.unscaledTimeAsDouble;
            if (feedback.observedTarget != camera.Target)
            {
                feedback.ResetPulses();
                feedback.follow = camera;
                feedback.observedTarget = camera.Target;
            }
            shake = Mathf.Clamp(shake, 0, .025f);
            if (now >= feedback.nextPulse || shake > feedback.shake)
            {
                feedback.duration = Mathf.Lerp(.09f, .16f, shake / .025f);
                feedback.until = now + feedback.duration;
                feedback.nextPulse = now + .105;
                feedback.shake = shake;
                var local = camera.transform.InverseTransformDirection(direction.normalized);
                feedback.kick = new Vector3(local.x, local.y - local.z * .65f, 0).normalized;
                if (feedback.kick == Vector3.zero) feedback.kick = Vector3.up;
                if (!received) feedback.kick = -feedback.kick;
                feedback.rumble = Mathf.Clamp01(rumble);
            }
            if (received && direction.sqrMagnitude > .01f)
            {
                var tint = cue switch
                {
                    DamageImpactCue.Blocked => new Color(.32f, .78f, 1),
                    DamageImpactCue.Parried => new Color(1, .88f, .58f),
                    DamageImpactCue.GuardBreak => new Color(1, .26f, .075f),
                    _ => new Color(1, .47f, .24f)
                };
                int slot = 0;
                Vector3 incoming = -direction.normalized;
                for (int i = 0; i < feedback.indicators.Length; i++)
                {
                    var mark = feedback.indicators[i];
                    if (mark.until > now && Vector3.Dot(mark.incoming, incoming) > .94f) { slot = i; break; }
                    if (mark.until < feedback.indicators[slot].until) slot = i;
                }
                feedback.indicators[slot] = (incoming, tint, now + .25);
            }
        }

        private void Awake() => view = GetComponent<Camera>();
        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += BeginCamera;
            RenderPipelineManager.endCameraRendering += EndCamera;
        }

        private void BeginCamera(ScriptableRenderContext context, Camera camera) { if (camera == view) Begin(); }
        private void EndCamera(ScriptableRenderContext context, Camera camera) { if (camera == view) End(); }
        private void OnPreCull() { if (GraphicsSettings.currentRenderPipeline == null) Begin(); }
        private void OnPostRender() { if (GraphicsSettings.currentRenderPipeline == null) End(); }

        private void Begin()
        {
            float envelope = Envelope;
            if (!HasView || !follow.CombatImpulses || envelope <= 0 || shifted) return;
            float strength = 1 - Mathf.Clamp01(LocalPlayerProfile.Current.Data.Settings.CameraShakeReduction);
            if (strength <= 0) return;
            float phase = (1 - envelope) * 12;
            var offset = kick * (Mathf.Cos(phase) * shake * strength * envelope * envelope);
            view.worldToCameraMatrix = Matrix4x4.Translate(offset) * view.worldToCameraMatrix;
            shifted = true;
        }

        private void End()
        {
            if (!shifted) return;
            view.ResetWorldToCameraMatrix();
            shifted = false;
        }

        private void Update()
        {
            float envelope = Envelope;
            if (!Application.isFocused || !HasView || envelope <= 0) { StopRumble(); return; }
            if (pad != Gamepad.current) { StopRumble(); pad = Gamepad.current; }
            if (pad != null && pad.added) pad.SetMotorSpeeds(rumble * envelope, rumble * envelope * .55f);
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !HasView || !Application.isFocused) return;
            foreach (var mark in indicators)
                DrawDirection(mark.incoming, mark.tint, (float)(mark.until - Time.unscaledTimeAsDouble) / .25f);
        }

        private void DrawDirection(Vector3 incoming, Color tint, float alpha)
        {
            if (alpha <= 0) return;
            Vector3 relative = view.transform.InverseTransformDirection(incoming);
            var direction = new Vector2(relative.x, -relative.z).normalized;
            if (direction == Vector2.zero) return;
            var center = new Vector2(Screen.width * .5f, Screen.height * .5f);
            var point = center + direction * Mathf.Min(Screen.width, Screen.height) * .16f;
            var oldColor = GUI.color;
            var oldMatrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(Vector2.SignedAngle(Vector2.down, direction), point);
            GUI.color = new Color(.02f, .04f, .07f, alpha * .76f);
            GUI.DrawTexture(new Rect(point.x - 15, point.y - 3, 30, 6), Texture2D.whiteTexture);
            tint.a = alpha;
            GUI.color = tint;
            GUI.DrawTexture(new Rect(point.x - 14, point.y - 2, 28, 4), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(point.x - 3, point.y - 5, 6, 3), Texture2D.whiteTexture);
            GUI.matrix = oldMatrix;
            GUI.color = oldColor;
        }

        private void StopRumble()
        {
            if (pad != null && pad.added) pad.SetMotorSpeeds(0, 0);
            pad = null;
        }

        private void ResetPulses()
        {
            until = nextPulse = 0;
            System.Array.Clear(indicators, 0, indicators.Length);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (focused) return;
            ResetPulses();
            StopRumble();
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= BeginCamera;
            RenderPipelineManager.endCameraRendering -= EndCamera;
            End();
            StopRumble();
            ResetPulses();
        }
    }
}
