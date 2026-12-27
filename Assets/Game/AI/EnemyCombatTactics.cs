using HeroesOfDragonland.Combat;
using HeroesOfDragonland.Stats;
using UnityEngine;

namespace HeroesOfDragonland.AI
{
    internal enum KnightStrike { Single, Cleave, Thrust, Counter }

    // Only the authoritative brain runs this clock. Movement never applies damage.
    internal sealed class EnemyCombatTactics
    {
        internal const float RushWarning = .6f;
        private readonly EnemyBrain brain;
        private readonly EnemyNavigation navigation;
        private readonly EnemyMeleeAttack attack;
        private readonly CharacterStats stats;
        private readonly CombatDefense defense;
        private readonly EnemyPerception perception;
        private EnemyDefinition Definition => brain.Definition;
        private Vector3 Position => brain.transform.position;
        private float clock, repath, nextGuard, guardUntil, counterAt, followUntil;
        private float flankUntil, rushAt, rushEnd, nextRush, retreatUntil, nextRetreat;
        private int side = 1;
        private bool recoveringMana, retreating, flanked;
        private Vector3 rushDestination;
        public Vector3 RushOffset => rushAt > clock ? rushDestination - Position : Vector3.zero;

        public EnemyCombatTactics(EnemyBrain brain, EnemyNavigation navigation, EnemyMeleeAttack attack, CharacterStats stats)
        {
            this.brain = brain;
            this.navigation = navigation;
            this.attack = attack;
            this.stats = stats;
            defense = brain.GetComponent<CombatDefense>();
            perception = brain.GetComponent<EnemyPerception>();
        }

        public void Tick(float dt) => clock += dt;

        public void Reset()
        {
            recoveringMana = retreating = flanked = false;
            repath = guardUntil = counterAt = followUntil = flankUntil = rushAt = rushEnd = 0;
            defense?.SetBlockIntent(false, false);
        }

        public void Acquire(EnemyThreatTarget target)
        {
            Reset();
            if (Definition.Archetype == EnemyArchetype.Wolf) side = target.NextWolfSide();
        }

        public void OnBlocked()
        {
            if (Definition.Archetype == EnemyArchetype.Knight && defense.IsBlocking && counterAt == 0)
                counterAt = clock + .18f;
        }

        public void TryStrike(EnemyThreatTarget target)
        {
            if (Definition.Archetype != EnemyArchetype.Knight || attack.UsesAttackSet)
            {
                attack.TryStart(target);
                return;
            }
            var strike = counterAt > 0 ? KnightStrike.Counter :
                clock < followUntil ? KnightStrike.Thrust : KnightStrike.Cleave;
            if (!attack.TryStart(target, strike)) return;
            counterAt = 0;
            followUntil = strike == KnightStrike.Cleave ? clock + attack.CooldownRemaining + .45f : 0;
        }

        public bool TryAct(EnemyThreatTarget target, bool visible, float dt)
        {
            var d = Definition;
            if (d.AttackSet != null || d.Boss != null) return false;
            Vector3 offset = Position - target.NavigationPosition;
            offset.y = 0;
            float distance = offset.magnitude;
            Vector3 away = distance > .01f ? offset / distance : -brain.transform.forward;
            return d.Archetype switch
            {
                EnemyArchetype.Knight => Guard(target, visible, distance, dt),
                EnemyArchetype.Wolf => Wolf(target, visible, distance, away),
                EnemyArchetype.Bear => Bear(target, visible, distance, away, dt),
                EnemyArchetype.Archer or EnemyArchetype.Mage => Ranged(target, visible, distance, away, dt),
                _ => false
            };
        }

        private bool Guard(EnemyThreatTarget target, bool visible, float distance, float dt)
        {
            if (defense == null) return false;
            bool close = visible && distance < Definition.AttackRange * 1.5f;
            if (!close || clock > counterAt + 1.1f) counterAt = 0;
            if (!close) followUntil = 0;
            if (close && clock >= nextGuard && clock >= followUntil && counterAt == 0 && attack.CooldownRemaining <= .3f)
            {
                guardUntil = clock + .8f;
                nextGuard = clock + 3.2f;
            }
            if (!close || counterAt > 0 && clock >= counterAt) guardUntil = 0;
            defense.SetBlockIntent(clock < guardUntil, false);
            if (!defense.IsBlocking) return false;
            navigation.Stop();
            navigation.Face(target.NavigationPosition, dt);
            return true;
        }

        private bool Move(Vector3 point, float speed, float stop = .2f)
        {
            return (point - brain.SpawnPosition).sqrMagnitude <= Definition.LeashDistance * Definition.LeashDistance
                && navigation.MoveTo(point, speed, stop, brain.SpawnPosition, Definition.LeashDistance);
        }

        private bool Wolf(EnemyThreatTarget target, bool visible, float distance, Vector3 away)
        {
            var d = Definition;
            if (!visible) { flankUntil = 0; return false; }
            if (attack.CooldownRemaining > .15f && distance < d.AttackRange * 2)
            {
                if (clock < repath) return true;
                repath = clock + .32f;
                var point = target.NavigationPosition + away * d.AttackRange * .85f;
                var tangent = Vector3.Cross(Vector3.up, away) * (side * 1.35f);
                return Move(point + tangent, d.ChaseSpeed) || Move(point - tangent, d.ChaseSpeed);
            }
            if (distance <= d.AttackRange) { flanked = true; return false; }
            if (attack.CooldownRemaining > 0 || distance > d.ChaseSpeed * 1.3f) return false;
            if (!flanked && distance > d.AttackRange * 1.6f)
            {
                flanked = true;
                var flank = Quaternion.AngleAxis(side * 52, Vector3.up) * away;
                if (Move(target.NavigationPosition + flank * (d.AttackRange * 1.45f), d.ChaseSpeed))
                    flankUntil = clock + .62f;
            }
            if (clock < flankUntil && !navigation.HasArrived) return true;
            flankUntil = 0;
            if (clock < repath) return true;
            repath = clock + .14f;
            return Move(target.NavigationPosition, d.ChaseSpeed * 1.35f, d.AttackRange * .72f);
        }

        private bool Bear(EnemyThreatTarget target, bool visible, float distance, Vector3 away, float dt)
        {
            var d = Definition;
            if (rushAt > 0)
            {
                navigation.Face(rushDestination, dt);
                if (clock < rushAt) return true;
                rushAt = 0;
                if (distance <= d.AttackRange || !navigation.StraightPath(rushDestination) ||
                    !Move(rushDestination, d.ChaseSpeed * 2.8f, .15f)) return false;
                rushEnd = clock + 1.05f;
                return true;
            }
            if (clock < rushEnd && distance > d.AttackRange && !navigation.HasArrived) return true;
            rushEnd = 0;
            if (!visible || clock < nextRush || attack.CooldownRemaining > 0 ||
                distance < d.AttackRange + 1.5f || distance > d.AttackRange + 4) return false;
            // Commit the endpoint before warning. A sidestep cannot steer the charge.
            var point = Position - away * (distance - d.AttackRange * .55f);
            if (Vector3.Distance(point, brain.SpawnPosition) > d.LeashDistance || !navigation.StraightPath(point)) return false;
            navigation.Stop();
            rushDestination = point;
            rushAt = clock + RushWarning;
            nextRush = clock + 6;
            return true;
        }

        private bool Ranged(EnemyThreatTarget target, bool visible, float distance, Vector3 away, float dt)
        {
            var d = Definition;
            if (d.Archetype == EnemyArchetype.Mage)
            {
                if (stats.CurrentMana < d.SpellManaCost) recoveringMana = true;
                if (stats.CurrentMana >= Mathf.Min(stats.MaxMana, d.SpellManaCost * 2)) recoveringMana = false;
            }
            if (retreating && (distance >= d.PreferredDistance * .95f || clock >= retreatUntil))
            {
                retreating = false;
                nextRetreat = clock + 1.1f;
            }
            if (!retreating && distance < d.PreferredDistance * .7f && clock >= nextRetreat)
            {
                retreating = true;
                retreatUntil = clock + 1.6f;
                repath = 0;
            }
            bool seekAngle = d.Archetype == EnemyArchetype.Mage && (!visible || attack.CooldownRemaining > .35f);
            if (!retreating && !recoveringMana && !seekAngle) return false;
            navigation.Face(target.NavigationPosition, dt);
            if (clock < repath) return recoveringMana || !navigation.HasArrived;
            repath = clock + .4f;
            float radius = d.PreferredDistance;
            for (int i = 0; i < 2; i++)
            {
                var direction = Quaternion.AngleAxis(side * (seekAngle ? 32 : 16), Vector3.up) * away;
                var point = target.NavigationPosition + direction * radius;
                if ((!seekAngle || perception.HasSightFrom(point, target)) && Move(point, d.ChaseSpeed)) return true;
                side = -side;
            }
            // Cornered shooters can fire. An exhausted mage must still wait for mana.
            if (recoveringMana) navigation.Stop();
            return recoveringMana;
        }
    }
}
