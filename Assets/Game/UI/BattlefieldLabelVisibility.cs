using HeroesOfDragonland.Multiplayer;
using UnityEngine;

namespace HeroesOfDragonland.UI
{
    // Overhead map/debug text is not part of the third-person combat HUD.
    [DefaultExecutionOrder(500), DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    public sealed class BattlefieldLabelVisibility : MonoBehaviour
    {
        private static BattlefieldLabelVisibility active;
        private Camera view;
        private void OnEnable()
        {
            view = GetComponent<Camera>();
            active = this;
            foreach (var label in FindObjectsByType<TextMesh>()) HideDebugLabel(label);
        }

        // Chests and other unowned debug meshes can spawn after the camera.
        private float nextScan;
        private void LateUpdate()
        {
            if (Time.unscaledTime < nextScan) return;
            nextScan = Time.unscaledTime + .5f;
            foreach (var label in FindObjectsByType<TextMesh>())
                if (label.gameObject.scene == gameObject.scene && label.TryGetComponent<Renderer>(out var renderer)
                    && renderer.enabled && !label.GetComponentInParent<NetworkEnemyPresentation>())
                    renderer.enabled = false;
        }

        private void OnDisable()
        {
            if (active == this) active = null;
        }

        // Spawned actors own their labels. Leave the standalone debug scenes untouched.
        internal static bool HideDebugLabel(TextMesh label)
        {
            if (!active || !label || active.gameObject.scene != label.gameObject.scene) return false;
            if (label.TryGetComponent<Renderer>(out var renderer) && renderer.enabled) renderer.enabled = false;
            return true;
        }

        internal static bool PresentAttack(TextMesh label, NetworkEnemy enemy, bool attacking)
        {
            if (!active || !label || active.gameObject.scene != label.gameObject.scene) return false;
            var camera = active.view;
            bool warning = attacking && (camera.transform.position - label.transform.position).sqrMagnitude < 196f;
            if (warning)
            {
                var point = camera.WorldToViewportPoint(label.transform.position);
                warning = point.z > 0 && point.x > .1f && point.x < .9f && point.y > .1f && point.y < .9f;
            }
            if (label.TryGetComponent<Renderer>(out var renderer) && renderer.enabled != warning)
                renderer.enabled = warning;
            if (!warning) return true;
            var attacks = enemy.PresentedAttackSet;
            label.text = attacks != null && attacks.Count > 0 ? attacks.Get(enemy.AttackIndex).DisplayName : "ATTACK";
            label.characterSize = .065f;
            label.color = Color.red;
            label.transform.rotation = camera.transform.rotation;
            return true;
        }
    }
}
