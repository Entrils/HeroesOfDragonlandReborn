using System.Collections.Generic;
using UnityEngine;

namespace HeroesOfDragonland.Player
{
    // Input-layer ownership, independent of any UI. Never pauses the network simulation.
    [DisallowMultipleComponent]
    public sealed class LocalGameplayInputGate : MonoBehaviour
    {
        private readonly HashSet<Object> owners = new();
        private bool awaitingRelease;
        public bool IsBlocked => owners.Count > 0 || awaitingRelease;
        internal bool HasBlockOtherThan<T>() where T : Object
        {
            foreach (var owner in owners) if (owner is not T) return true;
            return false;
        }
        public void SetBlocked(Object owner, bool blocked)
        {
            if (owner == null) return;
            if (blocked) owners.Add(owner);
            else if (owners.Remove(owner)) awaitingRelease = true;
        }
        private void Update()
        {
            if (owners.RemoveWhere(owner => owner == null) > 0) awaitingRelease = true;
            if (owners.Count > 0 || !awaitingRelease) return;
            // Prevent the last menu click or a held rebound button from becoming gameplay input.
            awaitingRelease = PlayerBindings.AnyHeld();
        }
        private void OnDisable() { owners.Clear(); awaitingRelease = false; }
    }
}
