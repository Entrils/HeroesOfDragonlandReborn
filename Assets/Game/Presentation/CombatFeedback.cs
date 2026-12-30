using Fusion;
using HeroesOfDragonland.AI;
using HeroesOfDragonland.Audio;
using HeroesOfDragonland.Combat;
using HeroesOfDragonland.Player;
using HeroesOfDragonland.Presentation.Vfx;
using HeroesOfDragonland.Teams;
using UnityEngine;

namespace HeroesOfDragonland.Presentation
{
    public static class CombatFeedback
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Install()
        {
            DamageReceiver.LocalImpactResolved -= LocalImpact;
            DamageReceiver.LocalImpactResolved += LocalImpact;
        }

        private static void LocalImpact(DamageReceiver target, DamageImpactCue cue, GameObject source, DamageImpact impact)
        {
            var camera = Camera.main;
            var view = camera != null ? camera.GetComponent<ThirdPersonCamera>() : null;
            Present(null, target.gameObject, source, cue, impact, VfxAudience.Team(source), false, view);
        }

        internal static void Present(NetworkRunner runner, GameObject target, GameObject source, DamageImpactCue cue,
            DamageImpact impact, TeamId team, bool friendlyFire, ThirdPersonCamera localView = null)
        {
            var audio = runner != null ? AudioAudience.Service(runner) : Object.FindAnyObjectByType<GameAudioService>();
            if (cue == DamageImpactCue.OtherDamage)
            {
                audio?.Play(target.GetComponent<HeroesOfDragonland.Multiplayer.NetworkEnemy>() != null
                    ? AudioCue.EnemyDamage : AudioCue.Hit, impact.Point, target);
                return;
            }
            var profile = CombatFeedbackProfiles.Current?.Resolve(cue, impact.Weapon, impact.Flags);
            bool ranged = impact.Weapon is ImpactWeapon.Bow or ImpactWeapon.Magic;
            var effect = profile?.effect ?? VfxKind.MeleeHit;
            var pool = runner != null ? VfxAudience.Pool(runner) : Object.FindAnyObjectByType<VfxPool>();
            bool presented = ImpactBursts.Play(target, cue, impact);
            float scale = profile?.effectScale ?? 1;
            if (presented && effect == VfxKind.MeleeHit) scale *= .58f;
            pool?.Play(effect, impact.Point, VfxAudience.Relation(runner, team, true, friendlyFire),
                direction: impact.Direction, scale: scale);
            if (profile == null || Application.isBatchMode) return;

            float pitch = impact.Execution ? .73f : profile.pitch * (impact.Heavy ? .90f : 1);
            if (cue == DamageImpactCue.Blocked) pitch *= .88f;
            if (cue == DamageImpactCue.Parried) pitch = profile.pitch * 1.12f;
            audio?.PlayImpact(profile.sound, impact.Point, target, pitch);
            if (cue == DamageImpactCue.GuardBreak) audio?.PlayImpact(AudioCue.Hit, impact.Point, target, .72f);
            GameObject local = null;
            if (runner != null && runner.LocalPlayer != PlayerRef.None && runner.TryGetPlayerObject(runner.LocalPlayer, out var player) && player != null)
                local = player.gameObject;
            else if (localView != null && localView.Target != null)
                local = localView.Target.GetComponentInParent<PlayerController>()?.gameObject;

            float weight = impact.Execution ? 1.8f : impact.Heavy ? 1.18f : 1;
            if (impact.Execution && source) source.GetComponentInChildren<CharacterVisual>()?.PresentFinisher();
            if ((impact.Flags & ContactFlags.Fatal) != 0 && target.TryGetComponent<EnemyModelAnimation>(out var defeated))
                defeated.PresentFall(impact.Direction, impact.Execution);
            float pause = local != null && (local == source || local == target) ? profile.hitStop * weight : 0;
            float recoil = profile.recoil * weight;
            if (target.GetComponentInChildren<CharacterVisual>() is { } defender)
                defender.Respond(cue, impact.Direction, recoil, pause, false);
            else if (cue != DamageImpactCue.Parried && target.GetComponent<EnemyModelAnimation>() is { } enemy)
                enemy.PresentContact(impact.Direction, recoil, pause, cue == DamageImpactCue.Blocked);
            if (!ranged && source && source != target)
            {
                if (source.GetComponentInChildren<CharacterVisual>() is { } striker)
                    striker.PresentStrike(cue, impact, recoil, impact.Execution && local == source ? .085f : pause);
                else if (cue == DamageImpactCue.Parried && source.GetComponent<EnemyModelAnimation>() is { } repelled)
                    repelled.PresentContact(-impact.Direction, recoil, pause, false);
            }
            if (local == null || (local != source && local != target)) return;

            if (localView == null && Camera.main != null) localView = Camera.main.GetComponent<ThirdPersonCamera>();
            if (localView == null || !localView.isActiveAndEnabled || localView.Target == null
                || (localView.Target != local.transform && !localView.Target.IsChildOf(local.transform))) return;
            CombatViewFeedback.Pulse(localView, cue == DamageImpactCue.Parried && local == source ? -impact.Direction : impact.Direction,
                profile.shake * weight, profile.rumble * weight, local == target || (cue == DamageImpactCue.Parried && local == source), cue);
        }
    }
}
