using System;
using HeroesOfDragonland.EquipmentSystem;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Stats;
using HeroesOfDragonland.Teams;
using HeroesOfDragonland.Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HeroesOfDragonland.Combat
{
    // One state per victim. No client RPC accepts an effect, a target, a stack or an amount.
    internal sealed class RelicEffects
    {
        private struct Buildup
        {
            private GameObject attacker;
            private int count;
            private float left;

            internal bool Add(GameObject source)
            {
                if (left <= 0 || attacker != source) count = 0;
                attacker = source;
                if (count == 0) left = 5;
                if (++count < 3) return false;
                count = 0;
                return true;
            }

            internal void Tick(float seconds) => left -= seconds;
        }

        private Buildup frost, wounds;
        private GameObject bleeder;
        private int bleedTicks;
        private float bleedDelay, bleedDamage;
        internal void Bleed(GameObject source, float damage)
        {
            if (bleedTicks == 0) bleedDelay = .8f;
            bleeder = source;
            bleedDamage = damage;
            bleedTicks = 3;
        }

        private GameObject igniter;
        private int ticks;
        internal bool Burning => ticks > 0;
        internal bool Bleeding => bleedTicks > 0;
        internal void Cleanse() { ticks = bleedTicks = 0; igniter = bleeder = null; }
        private float untilTick, burnDamage;

        internal void Tick(DamageReceiver victim, float seconds)
        {
            frost.Tick(seconds);
            wounds.Tick(seconds);
            if (bleedTicks > 0)
            {
                bleedDelay -= seconds;
                while (bleedDelay <= 0 && bleedTicks > 0 && victim.IsAlive)
                {
                    bleedDelay += .8f;
                    bleedTicks--;
                    if (victim.Secondary(bleedDamage, bleeder, "Hemorrhage", ImpactWeapon.Greatsword) > 0)
                        Signal(victim, RelicPower.Rend);
                }
            }
            if (ticks <= 0) return;
            if (!igniter || !igniter.activeInHierarchy ||
                !igniter.TryGetComponent<CharacterStats>(out var source) || source.IsDead || !source.CanMutate)
            { ticks = 0; return; }
            untilTick -= seconds;
            while (untilTick <= 0 && ticks > 0 && victim.IsAlive)
            {
                ticks--;
                untilTick += 1;
                if (victim.Secondary(burnDamage, igniter, "Burn", ImpactWeapon.Magic) > 0)
                    Signal(victim, RelicPower.Fire);
            }
        }

        internal void OnHit(DamageReceiver victim, CharacterStats target, GameObject source,
            DamageImpact? hit, float applied, bool blocked, bool guardBroken)
        {
            if (target.CanMutate && !target.IsDead && victim.TryGetComponent<Equipment>(out var defense))
            {
                if (blocked && !guardBroken && defense.SetCount(ArmorOrder.Vigil) == 6)
                    target.Heal(4);
                var shield = defense.GetItem(EquipmentSlot.OffHand);
                if (hit?.Weapon == ImpactWeapon.Magic && RelicRules.Power(shield) == RelicPower.Mirror &&
                    applied > 0 && source.TryGetComponent<DamageReceiver>(out var caster))
                {
                    float reflected = applied * (.1f + .05f * (int)shield.Rarity);
                    if (caster.Secondary(reflected, victim.gameObject, "Mirror shield", ImpactWeapon.Magic) > 0)
                        Signal(caster, RelicPower.Mirror, victim.transform.position + Vector3.up);
                }
            }

            if (blocked || applied <= 0 || !hit.HasValue || !source.TryGetComponent<Equipment>(out var gear)
                || !source.TryGetComponent<CharacterStats>(out var owner) || owner.IsDead || !owner.CanMutate) return;
            if (gear.SetCount(ArmorOrder.Rime) == 6 &&
                (!source.TryGetComponent<WeaponArts>(out var arts) || arts.TryClaimRimeRecovery()))
                owner.RestoreStamina(5);
            if (gear.SetCount(ArmorOrder.Briar) == 6) owner.Heal(applied * .06f);

            var item = hit.Value.Relic;
            var power = RelicRules.Power(item);
            // A spell only inherits the staff focus, never a sword/bow held while casting.
            if (hit.Value.Weapon == ImpactWeapon.Magic && power != RelicPower.Drain) power = RelicPower.None;
            int rank = item != null ? (int)item.Rarity : 0;
            bool killedDirectly = target.IsDead;
            if (power == RelicPower.Drain)
            {
                owner.Heal(applied * (.06f + .03f * rank));
                Signal(source.GetComponent<DamageReceiver>(), power, victim.transform.position + Vector3.up);
            }

            if (power == RelicPower.Storm)
                Chain(victim, source, applied * .55f, rank >= 4 ? 2 : 1);
            if (victim.IsAlive)
            {
                switch (power)
                {
                    case RelicPower.Fire:
                        if (ticks == 0) untilTick = 1;
                        igniter = source;
                        ticks = 3;
                        burnDamage = rank + 1;
                        Signal(victim, power);
                        break;
                    case RelicPower.Frost:
                        if (frost.Add(source) && victim.GetComponent<CombatDefense>().Freeze(.4f + .1f * rank))
                            Signal(victim, power);
                        break;
                    case RelicPower.Rend:
                        if (wounds.Add(source) && victim.Secondary(10 + 5 * rank, source, "Hemorrhage", ImpactWeapon.Greatsword) > 0)
                            Signal(victim, power);
                        break;
                }
            }
            if (killedDirectly)
            {
                var best = gear.BestRelic();
                if (best >= ItemRarity.Legendary) owner.Heal(12);
                if (best >= ItemRarity.Arcane) owner.RestoreMana(15);
            }
        }

        private Collider[] nearby;

        private void Chain(DamageReceiver first, GameObject source, float damage, int jumps)
        {
            var scene = source.scene.GetPhysicsScene();
            var colliders = nearby ??= new Collider[48];
            var previous = first;
            for (int jump = 0; jump < jumps; jump++)
            {
                Vector3 start = previous.transform.position + Vector3.up;
                int count = scene.OverlapSphere(start, 5, colliders, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                DamageReceiver nearest = null;
                float distance = 5.01f;
                for (int i = 0; i < count; i++)
                {
                    var next = colliders[i].GetComponentInParent<DamageReceiver>();
                    if (!next || next == first || next == previous || next.gameObject == source || !next.IsAlive
                        || !TeamIdentity.CanDamage(source, next.gameObject)) continue;
                    var delta = next.transform.position + Vector3.up - start;
                    float length = delta.magnitude;
                    if (length >= distance || length < .01f) continue;
                    if (scene.Raycast(start, delta / length, out var obstruction, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                        && obstruction.collider.GetComponentInParent<DamageReceiver>() != next) continue;
                    nearest = next;
                    distance = length;
                }
                Array.Clear(colliders, 0, count);
                if (!nearest || nearest.Secondary(damage, source, "Chain lightning", ImpactWeapon.Magic) <= 0) break;
                Signal(nearest, RelicPower.Storm, start);
                damage *= .65f;
                previous = nearest;
            }
        }

        private static void Signal(DamageReceiver victim, RelicPower power, Vector3? from = null)
        {
            if (!victim) return;
            Vector3 at = victim.transform.position + Vector3.up;
            if (victim.TryGetComponent<NetworkCharacterStats>(out var network))
                network.ShowRelic(power, from ?? at, at);
            else Presentation.RelicFeedback.Play(power, from ?? at, at);
        }
    }
}
