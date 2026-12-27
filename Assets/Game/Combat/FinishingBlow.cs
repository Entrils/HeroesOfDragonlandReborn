using System;
using HeroesOfDragonland.AI;
using HeroesOfDragonland.EquipmentSystem;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Multiplayer;
using HeroesOfDragonland.Stats;
using HeroesOfDragonland.Teams;
using UnityEngine;

namespace HeroesOfDragonland.Combat
{
    [Flags]
    public enum ContactFlags { None = 0, Flesh = 1, Metal = 2, Fatal = 4, Execution = 8, Greataxe = 16 }

    public static class FinishingBlow
    {
        public const float Threshold = .2f;

        // Shared by the lock indicator and the authority. The indicator never grants a hit.
        public static bool Vulnerable(CharacterStats victim)
        {
            if (!victim || victim.IsDead || victim.CurrentHealth > victim.MaxHealth * Threshold ||
                !victim.TryGetComponent<EnemyBrain>(out var brain) || !brain.Definition || brain.Definition.Boss ||
                victim.TryGetComponent<NetworkFortressGuard>(out _) || victim.TryGetComponent<NetworkTestPlayer>(out _) ||
                victim.TryGetComponent<NetworkKingObjective>(out _) ||
                TeamIdentity.Find(victim.gameObject)?.Kind == CombatantKind.Player) return false;
            if (victim.TryGetComponent<NetworkEnemy>(out var npc) && npc.Object != null &&
                npc.Object.IsValid && !npc.HasStateAuthority) return !npc.Blocking;
            return !victim.TryGetComponent<CombatDefense>(out var guard) || !guard.IsBlocking;
        }

        internal static ContactFlags Surface(GameObject victim)
        {
            if (victim.TryGetComponent<EnemyBrain>(out var brain))
                return brain.Definition && brain.Definition.Archetype == EnemyArchetype.Knight
                    ? ContactFlags.Flesh | ContactFlags.Metal : ContactFlags.Flesh;
            if (!victim.TryGetComponent<MeleeAttack>(out _) && !victim.TryGetComponent<NetworkTestPlayer>(out _))
                return ContactFlags.Metal;
            bool armored = victim.TryGetComponent<Equipment>(out var gear)
                && gear.GetItem(EquipmentSlot.Chest)?.IsArsenal == true;
            return armored ? ContactFlags.Flesh | ContactFlags.Metal : ContactFlags.Flesh;
        }
    }
}
