using Fusion;
using HeroesOfDragonland.Abilities;
using HeroesOfDragonland.Audio;
using HeroesOfDragonland.Combat;
using HeroesOfDragonland.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HeroesOfDragonland.Multiplayer
{
    public sealed partial class NetworkMatch
    {
        public const int CoverCapacity = 24;
        [Networked, Capacity(CoverCapacity)] private NetworkArray<byte> CoverDamage => default;
        private BreakableCover[] cover;
        private GameObject outworks;
        internal Material Masonry => outworks ? outworks.GetComponentInChildren<MeshRenderer>()?.sharedMaterial : null;

        private void SpawnOutworks()
        {
            var scene = bootstrap.gameObject.scene;
            if (scene.path != TutorialProgress.BattlefieldPath) return;
            var prefab = Resources.Load<GameObject>("BorderwoodOutworks");
            if (prefab == null) { Debug.LogError("Missing BorderwoodOutworks prefab.", this); return; }
            outworks = Instantiate(prefab);
            SceneManager.MoveGameObjectToScene(outworks, scene);
            var audio = bootstrap.GetComponent<GameAudioService>();
            cover = new BreakableCover[CoverCapacity];
            foreach (var piece in outworks.GetComponentsInChildren<BreakableCover>())
            {
                cover[piece.Slot] = piece;
                piece.Bind(this, audio);
                piece.Apply(CoverDamage[piece.Slot], false);
            }
        }

        internal int StrikeCover(BreakableCover piece, float amount, GameObject source)
        {
            if (!IsServerOwner || !CanPlay || !float.IsFinite(amount) || amount <= 0 ||
                cover == null || cover[piece.Slot] != piece || source == null ||
                !source.TryGetComponent<NetworkPlayerCombat>(out var combat) || !combat.IsAdmitted()) return 0;
            if (!combat.AllowsMeleeDamage(Runner) && !combat.AllowsArrowDamage(Runner) &&
                source.GetComponent<NetworkAbilities>()?.AllowsProjectileDamage(Runner) != true) return 0;
            int previous = CoverDamage[piece.Slot];
            if (source.TryGetComponent<NetworkTestPlayer>(out var player) && BlessingLeft(player.Team) > 0)
                amount *= 1 + BattlefieldRules.BlessingDamage;
            byte value = (byte)Mathf.Min(piece.Durability, previous + Mathf.CeilToInt(Mathf.Min(amount, piece.Durability)));
            CoverDamage.Set(piece.Slot, value);
            piece.Apply(value, Runner.IsForward);
            return value - previous;
        }

        private void SyncOutworks(bool resetRound)
        {
            if (cover == null) return;
            for (int i = 0; i < cover.Length; i++)
            {
                if (resetRound) CoverDamage.Set(i, 0);
                cover[i].Apply(CoverDamage[i], !resetRound);
            }
        }

        private void RemoveOutworks()
        {
            if (outworks != null) { outworks.SetActive(false); Destroy(outworks); }
            cover = null;
        }
    }
}
