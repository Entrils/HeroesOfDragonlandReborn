using Fusion;
using HeroesOfDragonland.Combat;
using HeroesOfDragonland.Stats;
using HeroesOfDragonland.Teams;
using UnityEngine;

namespace HeroesOfDragonland.Multiplayer
{
    [DisallowMultipleComponent, RequireComponent(typeof(NetworkCharacterStats), typeof(DamageReceiver), typeof(TeamIdentity))]
    public sealed class NetworkKingObjective : NetworkBehaviour, IDamagePolicy
    {
        [SerializeField] private TeamId team;
        [Networked] public NetworkId MatchId { get; private set; }
        public TeamId Team => team;
        public CharacterStats Stats { get; private set; }
        private void Awake() => Stats = GetComponent<CharacterStats>();
        internal void Initialize(NetworkId matchId) { if (Runner.IsServer) MatchId = matchId; }
        public override void Spawned()
        {
            GetComponent<TeamIdentity>().TryConfigure(team, CombatantKind.NPC, false);
            if (Runner.IsServer && HasStateAuthority)
            {
                Stats.Died += OnDeath;
                GetComponent<DamageReceiver>().DamageTaken += OnDamage;
            }
        }
        private NetworkMatch Match => Runner != null && Runner.TryFindObject(MatchId, out var obj) ? obj.GetComponent<NetworkMatch>() : null;
        internal bool ExposedToAttack => Runner != null && Runner.IsServer &&
            (Runner.GetComponentInParent<FortressAssaultSpawner>() is not { } defenses || defenses.IsBreached(team, MatchId));
        public bool AllowsDamage(GameObject source)
        {
            if (!isActiveAndEnabled || Object == null || !Object.IsValid || !Runner.IsServer || !HasStateAuthority
                || Object.InputAuthority != PlayerRef.None || Stats.IsDead || source == null) return false;
            var match = Match;
            var attacker = source.GetComponent<NetworkPlayerCombat>();
            var player = source.GetComponent<NetworkTestPlayer>();
            return match != null && match.Owns(this) && match.CanPlay && ExposedToAttack
                && attacker != null && attacker.Runner == Runner && attacker.IsAdmitted()
                && (attacker.AllowsMeleeDamage(Runner) || attacker.AllowsArrowDamage(Runner) || source.GetComponent<HeroesOfDragonland.Abilities.NetworkAbilities>()?.AllowsProjectileDamage(Runner) == true)
                && !source.GetComponent<CharacterStats>().IsDead && player != null
                && (player.Team == TeamId.TeamA || player.Team == TeamId.TeamB) && player.Team != team;
        }
        private void OnDeath() => Match?.TryFinish(this);
        private void OnDamage(float amount, GameObject source)
        {
            if (source != null && Match is { } match && match.Owns(this))
                MatchSessionData.Credit(source.GetComponent<NetworkObject>(), new MatchStatistics
                { KingDamage = amount, KingsKilled = Stats.IsDead ? 1 : 0 });
        }
        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            Stats.Died -= OnDeath;
            GetComponent<DamageReceiver>().DamageTaken -= OnDamage;
        }
    }
}
