#if UNITY_EDITOR
using System;
using HeroesOfDragonland.Combat;
using HeroesOfDragonland.Items;
using UnityEngine;

namespace HeroesOfDragonland.Presentation.Vfx
{
    // Tests the real mesh writer in isolation. No simulated hit or player state is required.
    public static class ElementalFxValidation
    {
        public static string Run()
        {
            if (!Application.isPlaying) throw new InvalidOperationException("Enter Play Mode first.");
            var test = new GameObject("M108 isolated camera");
            try
            {
                test.AddComponent<Camera>().enabled = false;
                var owner = test.AddComponent<ImpactBursts>();
                if (!owner.enabled) throw new InvalidOperationException("Impact shader unavailable");
                var p = Vector3.forward * 6;
                int count = 0;
                foreach (WeaponArt art in Enum.GetValues(typeof(WeaponArt)))
                {
                    if (art == WeaponArt.None) continue;
                    var fx = new ElementalFx(owner);
                    fx.Burst(Motif.Art, p, .32f, Vector3.forward, 2, art, 1);
                    fx.Draw(Time.time + .1f, true);
                    if (fx.Quads == 0) throw new InvalidOperationException("No pulse for " + art);
                    count++;
                }
                foreach (RelicPower relic in Enum.GetValues(typeof(RelicPower)))
                {
                    if (relic == RelicPower.None) continue;
                    var fx = new ElementalFx(owner);
                    fx.Relic(relic, p + Vector3.left, p);
                    fx.Draw(Time.time + .08f, true);
                    if (fx.Quads == 0) throw new InvalidOperationException("No effect for " + relic);
                    fx.Draw(Time.time + 1, true);
                    if (fx.Quads != 0) throw new InvalidOperationException("Stale effect for " + relic);
                    count++;
                }
                var busy = new ElementalFx(owner);
                busy.Status(CombatStatus.Bleeding, p);
                busy.Burst(Motif.Wound, p, .3f);
                busy.Draw(Time.time, false);
                if (busy.Quads != 0) throw new InvalidOperationException("Blood toggle ignored");
                for (int i = 0; i < 200; i++)
                {
                    busy.Frame(Motif.Ward, p);
                    busy.Burst(Motif.Explosion, p, .5f);
                }
                busy.Draw(Time.time, true);
                if (busy.Quads != ElementalFx.Limit) throw new InvalidOperationException("Unbounded or missing mesh");
                busy.Draw(Time.time + 1, true);
                if (busy.Quads != 0) throw new InvalidOperationException("Frame submissions leaked");
                return $"PASS {count} weapon and relic styles, hidden blood, expiry, 200 simultaneous wards and bursts capped at {ElementalFx.Limit} quads";
            }
            finally { UnityEngine.Object.Destroy(test); }
        }
    }
}
#endif
