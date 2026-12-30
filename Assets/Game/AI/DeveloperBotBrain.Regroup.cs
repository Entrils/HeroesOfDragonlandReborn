using Fusion;
using HeroesOfDragonland.EquipmentSystem;
using HeroesOfDragonland.Stats;
using UnityEngine;

namespace HeroesOfDragonland.Multiplayer
{
    public sealed partial class DeveloperBotBrain
    {
        private NetworkObject retreatThreat;
        private float regroupUntil, regroupAt, restockUntil, restockAt;
        private Vector3 regroupPoint;

        private void ReadOpposition()
        {
            retreatThreat = null;
            float closest = float.MaxValue;
            foreach (var enemy in enemies)
            {
                if (enemy.GetComponent<Equipment>()?.EquippedWeapon is { } weapon)
                    Loadout.Plan.Observe(weapon.Archetype, age);
                float distance = Distance(enemy.transform.position);
                if (distance >= closest) continue;
                closest = distance;
                retreatThreat = enemy.Object;
            }
        }

        private bool TryRegroup(float danger)
        {
            if (HasOrder && playerOrder || age < defendKingUntil || Health < Tuning.retreatHealth)
            {
                regroupUntil = 0;
                return false;
            }
            if (age < regroupUntil && Distance(regroupPoint) > 2)
            {
                Navigate(DeveloperBotGoal.Rally, regroupPoint);
                return true;
            }
            regroupUntil = 0;
            if (age < regroupAt || danger > 10 || enemies.Count < 2 || !retreatThreat) return false;

            float StrengthOf(NetworkTestPlayer actor)
            {
                var vital = actor.GetComponent<CharacterStats>();
                float health = Fraction(vital.CurrentHealth, vital.MaxHealth);
                float stamina = Fraction(vital.CurrentStamina, vital.MaxStamina);
                return (.35f + .65f * health) * (.8f + .2f * stamina);
            }
            float friendly = StrengthOf(player), hostile = 0;
            Vector3 safety = hasGate ? ownGate : home;
            float best = float.MaxValue;
            foreach (var ally in allies)
            {
                float distance = Distance(ally.transform.position);
                if (distance <= 10) friendly += StrengthOf(ally);
                if (distance < 4 || distance >= best ||
                    Planar(ally.transform.position - retreatThreat.transform.position).magnitude < danger + 3) continue;
                safety = ally.transform.position;
                best = distance;
            }
            foreach (var enemy in enemies)
                if (Distance(enemy.transform.position) <= 12) hostile += StrengthOf(enemy);
            if (hostile < friendly * 1.65f || Distance(safety) <= 3) return false;

            regroupPoint = safety;
            regroupUntil = age + 3.5f;
            regroupAt = age + 18;
            seenTarget = default;
            Regroups++;
            Report(TeamPingKind.Enemy, retreatThreat.transform.position);
            Navigate(DeveloperBotGoal.Rally, safety);
            return true;
        }

        private bool TryRestock(float elapsed)
        {
            if (player.AtBaseShop)
            {
                restockUntil = 0;
                return false;
            }
            // One short shopping detour between camp rotations. Never interrupt the siege.
            if (elapsed < 150 || (age >= restockUntil && (age < restockAt || player.MatchGold < 180 || Distance(home) > 28)))
                return false;
            if (age >= restockUntil)
            {
                restockUntil = age + 9;
                restockAt = age + 90;
            }
            Navigate(DeveloperBotGoal.Restock, home);
            nextLoadout = 0;
            return true;
        }
    }
}
