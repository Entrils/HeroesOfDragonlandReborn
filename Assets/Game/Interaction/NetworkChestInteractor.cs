using System;
using HeroesOfDragonland.InventorySystem;
using HeroesOfDragonland.Player;
using HeroesOfDragonland.UI;
using HeroesOfDragonland.World;
using HeroesOfDragonland.World.Camps;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HeroesOfDragonland.Multiplayer
{
    // Local intent/presentation only. The chest RPC resolves the actual avatar on the server.
    [DisallowMultipleComponent, RequireComponent(typeof(NetworkInventory))]
    public sealed class NetworkChestInteractor : MonoBehaviour
    {
        private NetworkInventory owner;
        private Inventory bag;
        private NetworkLootChest target;
        private NetworkLootChest pending;
        private float sentAt;
        private string message;
        private float messageUntil;
        public event Action<bool, string> InteractionResolved;
        internal event Action<NetworkLootChest> BrowseRequested;
        private (CampDifficulty? camp, int seconds, int language, string key, bool pad, long revision) lastPrompt;
        private string prompt;
        public string Prompt
        {
            get
            {
                if (!CanInteract) return "";
                if (pending != null) return L.Tr("Opening chest…");
                if (target == null || target.Object == null || !target.Object.IsValid || !target.AvailableTo(owner.Object)) return "";
                CampDifficulty? camp = target.SourceCamp?.Definition?.Difficulty;
                int seconds = target.RemainingSeconds;
                string key = PlayerBindings.Hint(PlayerControl.Interact);
                bool pad = Gamepad.current != null;
                var state = (camp, seconds, L.Current, key, pad, bag.Revision);
                if (prompt == null || state != lastPrompt)
                {
                    lastPrompt = state;
                    prompt = ChestText.Prompt(camp, pad ? key + " / Y" : key, ChestRewards.FreeSlots(bag), bag.SlotCount, seconds);
                }
                return prompt;
            }
        }
        private bool CanInteract => owner != null && owner.CanRequest && Application.isFocused
            && NetworkMatch.AllowsGameplay(owner.Runner) && !GetComponent<NetworkCharacterStats>().Dead
            && owner.Runner.GetComponentInParent<LocalGameplayInputGate>() is not { IsBlocked: true };
        private void Awake()
        {
            owner = GetComponent<NetworkInventory>();
            bag = GetComponent<Inventory>();
        }
        private void Update()
        {
            if (!owner.CanRequest) return;
            if (pending != null && Time.unscaledTime - sentAt > 3f)
            { Unsubscribe(); Show(L.Tr("No chest response. Try again.")); }
            target = null;
            if (!CanInteract) return;
            float nearest = float.PositiveInfinity;
            foreach (var candidate in FindObjectsByType<NetworkLootChest>())
            {
                if (candidate.Object == null || !candidate.Object.IsValid || candidate.Runner != owner.Runner
                    || !candidate.AvailableTo(owner.Object)) continue;
                var chest = candidate.GetComponent<LootChest>();
                float distance = (chest.InteractionPoint - (transform.position + Vector3.up)).sqrMagnitude;
                if (distance >= nearest || !HeroesOfDragonland.Interaction.InteractionReach.CanReach(
                    transform, chest.transform, chest.InteractionPoint, chest.InteractionRange)) continue;
                target = candidate;
                nearest = distance;
            }
            if (pending == null && target != null
                && (PlayerBindings.Pressed(PlayerControl.Interact)
                    || (Gamepad.current?.buttonNorth.wasPressedThisFrame ?? false)))
            {
                if (target.Personal)
                {
                    if (BrowseRequested != null) BrowseRequested.Invoke(target);
                    else Show(L.Tr("Chest is unavailable."));
                    return;
                }
                pending = target;
                sentAt = Time.unscaledTime;
                pending.OpenResolved += Resolved;
                if (!pending.RequestOpen()) { Unsubscribe(); Show(L.Tr("Chest is unavailable.")); }
            }
        }
        private void Resolved(bool accepted, string result)
        {
            int missing = pending.MissingSlots;
            Unsubscribe();
            Show(ChestText.Result(result, missing), accepted);
        }
        private void Show(string result, bool accepted = false)
        {
            message = result;
            messageUntil = Time.unscaledTime + 3f;
            InteractionResolved?.Invoke(accepted, result);
        }
        private void Unsubscribe()
        {
            if (pending != null) pending.OpenResolved -= Resolved;
            pending = null;
        }
        private void OnDisable()
        {
            Unsubscribe();
            target = null;
            messageUntil = 0;
        }
        private void OnGUI()
        {
            if (InteractionResolved != null || !CanInteract) return;
            string text = Time.unscaledTime < messageUntil ? message : Prompt;
            if (!string.IsNullOrEmpty(text)) GUI.Box(new Rect(Screen.width / 2f - 260, Screen.height - 85, 520, 52), text);
        }
    }
}
