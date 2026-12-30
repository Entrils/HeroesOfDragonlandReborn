using System;
using HeroesOfDragonland.Combat;
using UnityEngine;

namespace HeroesOfDragonland.Multiplayer
{
    [Serializable]
    public sealed class MatchCombatBalance
    {
        [SerializeField, Range(.01f, 1)] private float physicalPvP = .45f;
        [SerializeField, Range(.01f, 1)] private float magicPvP = .5f;
        [Tooltip("PvP damage before armor at 30 attack power. Higher power has diminishing returns.")]
        [SerializeField, Min(1)] private float swordAndStaff = 13;
        [SerializeField, Min(1)] private float twoHanded = 14.4f;
        [SerializeField, Min(1)] private float spear = 12;
        [SerializeField, Min(1)] private float bow = 11;
        [SerializeField, Range(.1f, 1)] private float powerExponent = .45f;
        [SerializeField, Range(.01f, 1)] private float gateEarly = .025f;
        [SerializeField, Range(.01f, 1)] private float gateLate = .22f;
        [SerializeField, Min(0)] private float gateRampStart = 360;
        [SerializeField, Min(1)] private float gateRampEnd = 660;
        [SerializeField, Range(.01f, 1)] private float kingEarly = .02f;
        [SerializeField, Range(.01f, 1)] private float kingLate = .6f;
        [SerializeField, Min(0)] private float kingRampStart = 840;
        [SerializeField, Min(1)] private float kingRampEnd = 1260;

        internal bool IsValid => Fraction(physicalPvP) && Fraction(magicPvP) && Fraction(powerExponent)
            && Positive(swordAndStaff) && Positive(twoHanded) && Positive(spear) && Positive(bow)
            && Ramp(gateEarly, gateLate, gateRampStart, gateRampEnd) && Ramp(kingEarly, kingLate, kingRampStart, kingRampEnd);
        private static bool Positive(float value) => float.IsFinite(value) && value > 0;
        private static bool Fraction(float value) => value > 0 && value <= 1;
        private static bool Ramp(float early, float late, float start, float end) =>
            Fraction(early) && Fraction(late) && early <= late && start >= 0 && end > start && float.IsFinite(end);

        internal float Duel(ImpactWeapon weapon, float power = 0)
        {
            if (weapon == ImpactWeapon.Magic) return magicPvP;
            if (power <= 0 || weapon == ImpactWeapon.Unarmed) return physicalPvP;
            float reference = weapon switch
            {
                ImpactWeapon.Greatsword => twoHanded,
                ImpactWeapon.Bow => bow,
                ImpactWeapon.Spear => spear,
                _ => swordAndStaff
            };
            // Use committed weapon power. Block, combo, critical and skill multipliers remain proportional.
            return Mathf.Min(1, reference * Mathf.Pow(power / 30, powerExponent) / power);
        }
        internal float Gate(float seconds) => Mathf.Lerp(gateEarly, gateLate, Mathf.InverseLerp(gateRampStart, gateRampEnd, seconds));
        internal float King(float seconds) => Mathf.Lerp(kingEarly, kingLate, Mathf.InverseLerp(kingRampStart, kingRampEnd, seconds));

        // Called once after source attribution, including projectiles and deployable owners.
        internal static float Scale(GameObject victim, GameObject source, DamageImpact? hit)
        {
            if (!source || source == victim || !source.TryGetComponent<NetworkTestPlayer>(out var player)
                || !player.Object || !player.Object.IsValid || !player.HasStateAuthority) return 1;
            var match = NetworkMatchPacing.MatchFor(player.Runner);
            if (!match || !match.CanPlay || !match.Balance) return 1;
            var combat = match.Balance.Combat;
            if (victim.TryGetComponent<NetworkTestPlayer>(out var other))
                return player.Team != other.Team ? combat.Duel(hit?.Weapon ?? ImpactWeapon.Unarmed, hit?.Power ?? 0) : 1;
            if (victim.TryGetComponent<NetworkFortressGate>(out _)) return combat.Gate(match.PlayingSeconds);
            if (victim.TryGetComponent<NetworkKingObjective>(out _)) return combat.King(match.PlayingSeconds);
            return 1;
        }
    }
}
