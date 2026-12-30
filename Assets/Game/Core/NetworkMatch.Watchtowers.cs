using Fusion;
using HeroesOfDragonland.Abilities;
using HeroesOfDragonland.Audio;
using HeroesOfDragonland.Presentation.Vfx;
using HeroesOfDragonland.Stats;
using HeroesOfDragonland.Teams;
using HeroesOfDragonland.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HeroesOfDragonland.Multiplayer
{
    public sealed partial class NetworkMatch
    {
        // Only permanent round damage is replicated. Arrow collision stays on the server.
        [Networked, Capacity(2)] private NetworkArray<int> TowerDamage => default;
        private Watchtower[] watchtowers;
        private BattlefieldSight sight;

        internal Watchtower TowerFor(TeamId team)
        {
            int index = WatchtowerRules.Index(team);
            return index < 0 || watchtowers == null ? null : watchtowers[index];
        }

        private void SpawnWatchtowers()
        {
            var scene = bootstrap.gameObject.scene;
            if (scene.path != TutorialProgress.BattlefieldPath) return;
            var surface = Masonry;
            watchtowers = new Watchtower[2];
            for (int i = 0; i < watchtowers.Length; i++)
            {
                TeamId team = i == 0 ? TeamId.TeamA : TeamId.TeamB;
                var root = new GameObject("Borderwood Watchtower " + team);
                SceneManager.MoveGameObjectToScene(root, scene);
                root.transform.position = Vector3.forward * (i == 0 ? WatchtowerRules.Flank : -WatchtowerRules.Flank);
                var tower = watchtowers[i] = root.AddComponent<Watchtower>();
                tower.Bind(this, team, surface, bootstrap.GetComponent<GameAudioService>());
                tower.Apply(TowerDamage[i], false);
            }
        }

        internal int StrikeTower(Watchtower tower, GameObject source, float amount)
        {
            if (!IsServerOwner || !CanPlay || !tower || !tower.IsAlive || TowerFor(tower.Team) != tower ||
                !source || !source.TryGetComponent<NetworkTestPlayer>(out var player) ||
                player.Runner != Runner || !WatchtowerRules.Enemy(tower.Team, player.Team) ||
                !source.TryGetComponent<NetworkPlayerCombat>(out var combat) || !combat.IsAdmitted() ||
                source.GetComponent<CharacterStats>() is not { IsDead: false }) return 0;
            if (!combat.AllowsMeleeDamage(Runner) && !combat.AllowsArrowDamage(Runner) &&
                !combat.AllowsArtDamage(Runner) && source.GetComponent<NetworkAbilities>()?.AllowsProjectileDamage(Runner) != true) return 0;
            int slot = WatchtowerRules.Index(tower.Team);
            int before = TowerDamage[slot];
            if (BlessingLeft(player.Team) > 0) amount *= 1 + BattlefieldRules.BlessingDamage;
            int after = WatchtowerRules.Strike(before, amount);
            if (after == before) return 0;
            TowerDamage.Set(slot, after);
            tower.Apply(after, Runner.IsForward);
            return after - before;
        }

        private void TickWatchtowers()
        {
            if (watchtowers == null || !CanPlay) return;
            foreach (var tower in watchtowers)
                if (tower.IsAlive) tower.Tick(bootstrap, Runner.DeltaTime);
        }

        private void ResetWatchtowers()
        {
            if (watchtowers == null) return;
            for (int i = 0; i < watchtowers.Length; i++)
            {
                TowerDamage.Set(i, 0);
                watchtowers[i].ResetRound();
            }
        }

        private void SyncWatchtowers()
        {
            if (watchtowers == null) return;
            for (int i = 0; i < watchtowers.Length; i++) watchtowers[i].Apply(TowerDamage[i], true);
        }

        private void RemoveWatchtowers()
        {
            if (watchtowers == null) return;
            foreach (var tower in watchtowers)
                if (tower) { tower.gameObject.SetActive(false); Destroy(tower.gameObject); }
            watchtowers = null;
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All, Channel = RpcChannel.Unreliable)]
        internal void RPC_WatchtowerArrow(int round, TeamId team, Vector3 start, Vector3 end)
        {
            if (round == RoundNumber && CanPlay && !Application.isBatchMode)
                TowerFor(team)?.ShowArrow(start, end);
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All, Channel = RpcChannel.Unreliable)]
        internal void RPC_TowerArrival(int round, TeamId team, Vector3 destination)
        {
            if (round != RoundNumber || !CanPlay || Application.isBatchMode) return;
            VfxAudience.Pool(Runner)?.Play(VfxKind.ManaCast, destination, VfxAudience.Relation(Runner, team));
        }
    }
}
