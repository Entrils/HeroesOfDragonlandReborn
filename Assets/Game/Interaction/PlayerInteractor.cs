using HeroesOfDragonland.Player;
using HeroesOfDragonland.InventorySystem;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HeroesOfDragonland.Interaction
{
    [DisallowMultipleComponent, RequireComponent(typeof(Inventory))]
    public sealed class PlayerInteractor : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float range = 3f;
        internal System.Func<HeroesOfDragonland.World.LootChest, bool> BrowseChest { get; set; }
        public void Tick(bool acceptInput)
        {
            if (isActiveAndEnabled && acceptInput && (PlayerBindings.Pressed(PlayerControl.Interact) || Gamepad.current?.buttonNorth.wasPressedThisFrame == true))
            {
                TryInteract(out string message);
                Debug.Log(message, this);
            }
        }
        public bool TryInteract(out string message)
        {
            IInteractable nearest = null;
            float best = float.PositiveInfinity;
            foreach (var collider in Physics.OverlapSphere(transform.position + Vector3.up, range,
                         Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                var candidate = collider.GetComponentInParent<IInteractable>();
                if (candidate == null || !(candidate is Component component)) continue;
                float distance = (candidate.InteractionPoint - (transform.position + Vector3.up)).sqrMagnitude;
                if (distance >= best || !InteractionReach.CanReach(transform, component.transform, candidate.InteractionPoint, range)) continue;
                best = distance;
                nearest = candidate;
            }
            if (nearest is HeroesOfDragonland.World.LootChest chest && BrowseChest != null)
            {
                bool opened = BrowseChest(chest);
                message = opened ? "Chest opened." : "Chest is unavailable.";
                return opened;
            }
            if (nearest != null) return nearest.TryInteract(GetComponent<Inventory>(), out message);
            message = "No reachable interactable nearby.";
            return false;
        }
    }
}
