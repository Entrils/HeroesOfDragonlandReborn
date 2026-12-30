using Fusion;
using HeroesOfDragonland.Combat;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Teams;
using HeroesOfDragonland.UI.Minimap;
using UnityEngine;

namespace HeroesOfDragonland.Multiplayer
{
    public sealed partial class NetworkInventory
    {
        [Networked] private TickTimer TacticalCooldown { get; set; }
        [Networked] private TickTimer BlindUntil { get; set; }
        private TickTimer haste, fury, stone, banner;
        private TimedRestoration bandage, regeneration;
        private float speed, attackSpeed, resistance, previousHealth;

        internal float RunMultiplier => PotionActive(haste) ? 1 + speed : 1;
        internal float FuryBonus => PotionActive(fury) ? attackSpeed : 0;
        internal float PoiseMultiplier => PotionActive(stone) ? 1 - resistance : 1;
        internal float BlindSeconds => Object && Object.IsValid && (HasStateAuthority || HasInputAuthority)
            ? BlindUntil.RemainingTime(Runner) ?? 0 : 0;

        internal float RemainingFor(ItemDefinition item)
        {
            if (!CanRequest || !item) return 0;
            if (item.Consumable is { Effect: ConsumableEffect.TowerScroll })
                return PotionCooldowns[(int)ConsumableEffect.TowerScroll].RemainingTime(Runner) ?? 0;
            if (item.Consumable is { } potion)
                return Mathf.Max(GlobalPotionCooldown.RemainingTime(Runner) ?? 0,
                    PotionCooldowns[(int)potion.Effect].RemainingTime(Runner) ?? 0);
            return item.Deployable && item.Deployable.Kind != TacticalKind.Trap
                ? TacticalCooldown.RemainingTime(Runner) ?? 0 : 0;
        }

        internal void RefreshBanner()
        {
            if (CanMutateInventory) banner = PotionTimer(1.1f);
        }

        internal void Flash(float seconds)
        {
            if (CanMutateInventory) BlindUntil = PotionTimer(Mathf.Max(seconds, BlindSeconds));
        }

        internal void Reveal(NetworkObject enemy)
        {
            var match = NetworkMatchPacing.MatchFor(Runner);
            if (!CanMutateInventory || !match || !match.CanPlay || !HasStateAuthority
                || !TeamIdentity.AreEnemies(TeamIdentity.Find(gameObject), TeamIdentity.Find(enemy.gameObject))) return;
            RPC_ScoutContact(match.RoundNumber, GetComponent<NetworkTestPlayer>().Team, enemy.Id,
                enemy.transform.position, Runner.Tick.Raw + Mathf.CeilToInt(
                    (match.TowerFor(GetComponent<NetworkTestPlayer>().Team) ? BattlefieldRules.ContactSeconds : 1.25f) / Runner.DeltaTime));
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.InputAuthority, Channel = RpcChannel.Unreliable)]
        private void RPC_ScoutContact(int round, TeamId team, NetworkId enemy, Vector3 point, int expires)
        {
            var match = NetworkMatchPacing.MatchFor(Runner);
            var player = GetComponent<NetworkTestPlayer>();
            if (!HasInputAuthority || !match || !match.CanPlay || match.RoundNumber != round || stats.IsDead
                || player.IsSuspended || player.Team != team || expires <= Runner.Tick.Raw) return;
            var reveals = Runner.GetComponentInParent<TemporaryEnemyReveals>();
            string scope = Runner.GetEntityId() + ":" + match.Object.Id + ":" + round + ":" + Object.Id;
            double now = Time.unscaledTimeAsDouble;
            if (reveals) reveals.ReceiveAuthorizedSnapshot(new EnemyRevealSnapshot {
                Scope = scope, Audience = TacticalMapSource.Team(team), Token = "scout:" + enemy,
                Position = new MapPoint(point.x, point.y, point.z), ObservedAt = now,
                ExpiresAt = now + (expires - Runner.Tick.Raw) * Runner.DeltaTime
            });
        }

        private void ClearTacticalEffects()
        {
            bandage = regeneration = default;
            haste = fury = stone = banner = BlindUntil = TickTimer.None;
        }

        private bool CanUseTonic(ConsumableEffect effect) => effect switch
        {
            ConsumableEffect.Bandage => !bandage.Active && stats.CurrentHealth < stats.MaxHealth,
            ConsumableEffect.Cleanse => (GetComponent<DamageReceiver>().ActiveStatus &
                (CombatStatus.Burning | CombatStatus.Bleeding)) != 0 || GetComponent<NetworkPlayerCombat>().Slowed,
            ConsumableEffect.Haste => !PotionActive(haste),
            ConsumableEffect.Fury => !PotionActive(fury),
            ConsumableEffect.StoneSkin => !PotionActive(stone),
            ConsumableEffect.Regeneration => !regeneration.Active && (stats.CurrentHealth < stats.MaxHealth
                || stats.CurrentMana < stats.MaxMana || stats.CurrentStamina < stats.MaxStamina),
            _ => false
        };

        private void ApplyTonic(ConsumableDefinition potion, float amount)
        {
            switch (potion.Effect)
            {
                case ConsumableEffect.Bandage:
                    previousHealth = stats.CurrentHealth;
                    bandage = new TimedRestoration(amount, potion.Duration);
                    break;
                case ConsumableEffect.Cleanse:
                    GetComponent<DamageReceiver>().CleanseWounds();
                    GetComponent<NetworkPlayerCombat>().ClearSlow();
                    break;
                case ConsumableEffect.Haste: speed = potion.Amount; haste = PotionTimer(potion.Duration); break;
                case ConsumableEffect.Fury: attackSpeed = potion.Amount; fury = PotionTimer(potion.Duration); break;
                case ConsumableEffect.StoneSkin: resistance = potion.Amount; stone = PotionTimer(potion.Duration); break;
                case ConsumableEffect.Regeneration: regeneration = new TimedRestoration(amount, potion.Duration); break;
            }
        }

        private void CheckBandage(float health, float maximum)
        {
            if (health < previousHealth) bandage = default;
            previousHealth = health;
        }

        public override void FixedUpdateNetwork()
        {
            if ((!bandage.Active && !regeneration.Active) || !HasStateAuthority || !Runner.IsServer
                || !CanMutateInventory || !stats.CanMutate) return;
            float all = regeneration.Advance(Runner.DeltaTime);
            if (all > 0) { stats.RestoreStamina(all); stats.RestoreMana(all); }
            float healed = stats.Heal(all + bandage.Advance(Runner.DeltaTime));
            if (healed > 0) MatchSessionData.Credit(Object, new MatchStatistics { Healing = healed });
        }
    }
}
