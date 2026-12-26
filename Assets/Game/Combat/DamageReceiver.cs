using System;
using HeroesOfDragonland.Stats;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Multiplayer;
using UnityEngine;

namespace HeroesOfDragonland.Combat
{
    public enum DamageImpactCue { MeleeHit, Blocked, Parried, GuardBreak, OtherDamage }
    public enum ImpactWeapon { Unarmed, Sword, Greatsword, Spear, Staff, Bow, Magic }
    public readonly struct DamageImpact
    {
        public readonly ImpactWeapon Weapon;
        public readonly Vector3 Point, Direction;
        public readonly bool Heavy;
        public readonly ItemDefinition Relic;
        public DamageImpact(ImpactWeapon weapon, Vector3 point, Vector3 direction, bool heavy = false, ItemDefinition relic = null)
        { Weapon = weapon; Point = point; Direction = direction; Heavy = heavy; Relic = relic; }
    }
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterStats), typeof(CombatDefense))]
    public sealed class DamageReceiver : MonoBehaviour, IDamageable
    {
        [SerializeField] private bool deactivateOnDeath;
        private CharacterStats stats;
        public bool IsAlive => isActiveAndEnabled && stats != null && !stats.IsDead;
        public event Action<float, GameObject> DamageTaken;
        // Accepted outcomes only, including a fully blocked hit. Observers cannot alter damage.
        public event Action<DamageImpactCue, GameObject> ImpactResolved;
        public event Action<DamageImpactCue, GameObject, DamageImpact> ContactResolved;
        public static event Action<DamageReceiver, DamageImpactCue, GameObject, DamageImpact> LocalImpactResolved;
        private void PresentImpact(DamageImpactCue cue, GameObject source, DamageImpact? contact)
        {
            var impact = contact ?? new DamageImpact(ImpactWeapon.Unarmed, transform.position + Vector3.up * .8f,
                source != null ? (transform.position - source.transform.position).normalized : Vector3.zero);
            if (ImpactResolved != null && cue != DamageImpactCue.OtherDamage
                && (impact.Weapon is not (ImpactWeapon.Bow or ImpactWeapon.Magic) || cue != DamageImpactCue.MeleeHit))
                foreach (Action<DamageImpactCue, GameObject> listener in ImpactResolved.GetInvocationList())
                    try { listener(cue == DamageImpactCue.GuardBreak ? DamageImpactCue.Blocked : cue, source); }
                    catch (Exception exception) { Debug.LogException(exception, this); }
            if (ContactResolved != null)
                foreach (Action<DamageImpactCue, GameObject, DamageImpact> listener in ContactResolved.GetInvocationList())
                    try { listener(cue, source, impact); } catch (Exception exception) { Debug.LogException(exception, this); }
            if (!stats.UsesNetworkClock && LocalImpactResolved != null)
                foreach (Action<DamageReceiver, DamageImpactCue, GameObject, DamageImpact> listener in LocalImpactResolved.GetInvocationList())
                    try { listener(this, cue, source, impact); } catch (Exception exception) { Debug.LogException(exception, this); }
        }

        private void Awake() => stats = GetComponent<CharacterStats>();
        private void OnEnable() => stats.Died += HandleDeath;
        private RelicEffects relics;
        private void OnDisable() { stats.Died -= HandleDeath; ResetRelics(); }
        internal void TickRelics(float seconds) => relics?.Tick(this, seconds);
        internal void ResetRelics() => relics = null;

        internal float Secondary(float amount, GameObject source, string action, ImpactWeapon kind)
        {
            if (!source || source == gameObject || !source.TryGetComponent<CharacterStats>(out var attacker)
                || !attacker.CanMutate || attacker.IsDead || !attacker.isActiveAndEnabled) return 0;
            return Resolve(amount, source, action, new DamageImpact(kind, transform.position + Vector3.up,
                (transform.position - source.transform.position).normalized), true, out _);
        }

        public float TakeDamage(float amount, GameObject source) => TakeDamage(amount, source, null);

        internal float TakeDamage(float amount, GameObject source, string action, DamageImpact? contact = null)
            => TakeDamage(amount, source, action, contact, out _);

        internal float TakeDamage(float amount, GameObject source, string action, DamageImpact? contact, out bool confirmed)
        {
            return Resolve(amount, source, action, contact, false, out confirmed);
        }

        private float Resolve(float amount, GameObject source, string action, DamageImpact? contact, bool secondary, out bool confirmed)
        {
            confirmed = false;
            if (!IsAlive || !HeroesOfDragonland.Teams.TeamIdentity.CanDamage(source, gameObject)) return 0f;
            foreach (var policy in GetComponents<IDamagePolicy>())
            {
                // A server-owned burn can tick after the melee window closes. Other policies
                // (including guards and objectives) still apply to every individual tick.
                bool allowed = secondary ? policy switch
                {
                    NetworkEnemy enemy => enemy.AllowsRelic(source),
                    NetworkPlayerCombat player => player.AllowsRelic(source),
                    _ => policy.AllowsDamage(source)
                } : policy.AllowsDamage(source);
                if (!allowed) return 0f;
            }
            if (!stats.CanMutate || amount <= 0 || float.IsNaN(amount) || float.IsInfinity(amount)) return 0;
            foreach (var provider in GetComponents<IInvulnerabilityProvider>())
                if (provider.IsInvulnerable) return 0;
            var defense = GetComponent<CombatDefense>();
            IMeleeImpactSource impact = null;
            if (!secondary && source != null)
                foreach (var candidate in source.GetComponents<IMeleeImpactSource>())
                    if (candidate.IsResolvingMeleeHit) { impact = candidate; break; }
            if (GetComponent<ParryDefense>() is { } parry && parry.TryResolve(impact))
            { confirmed = true; PresentImpact(DamageImpactCue.Parried, source, contact); return 0; }
            bool blocked = defense != null && defense.IsBlocking;
            if (!secondary && source != null && source.TryGetComponent<NetworkInventory>(out var attackerInventory))
                amount *= attackerInventory.OutgoingPotionMultiplier;
            if (TryGetComponent<NetworkInventory>(out var defenderInventory))
                amount *= defenderInventory.IncomingPotionMultiplier;
            if (!float.IsFinite(amount) || amount < 0f) return 0f;
            int previousGuardBreak = defense != null ? defense.GuardBreakSequence : 0;
            if (blocked) amount = defense.BlockDamage(amount);
            bool guardBroken = blocked && defense.GuardBreakSequence != previousGuardBreak;
            float applied = stats.ApplyDamage(amount, source, action, contact?.Weapon ?? ImpactWeapon.Unarmed);
            if (applied > 0 && !blocked && defense != null)
            {
                if (impact != null) defense.ApplyPoiseDamage(impact.PoiseDamage);
            }
            if (!secondary && source != null && source != gameObject && (blocked || applied > 0))
            {
                var state = relics ??= new RelicEffects();
                state.OnHit(this, stats, source, contact, applied, blocked, guardBroken);
                if (stats.IsDead) ResetRelics();
            }
            if (applied > 0f) DamageTaken?.Invoke(applied, source);
            confirmed = blocked || applied > 0;
            if (blocked) PresentImpact(guardBroken ? DamageImpactCue.GuardBreak : DamageImpactCue.Blocked, source, contact);
            else if (applied > 0)
                PresentImpact(!secondary && (impact != null || contact.HasValue) ? DamageImpactCue.MeleeHit : DamageImpactCue.OtherDamage, source, contact);
            return applied;
        }

        private void HandleDeath()
        {
            ResetRelics();
            GetComponent<CombatDefense>()?.ResetState();
            if (deactivateOnDeath) gameObject.SetActive(false);
        }
    }
}
