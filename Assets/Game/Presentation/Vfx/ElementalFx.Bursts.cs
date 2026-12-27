using HeroesOfDragonland.Combat;
using UnityEngine;

namespace HeroesOfDragonland.Presentation.Vfx
{
    internal sealed partial class ElementalFx
    {
        private void DrawBurst(Cue cue, float t, bool blood)
        {
            float fade = 1 - t, spread = 1 - fade * fade;
            Vector3 p = cue.Point;
            switch (cue.Kind)
            {
                case Motif.Heal:
                case Motif.Shatter:
                    bool heal = cue.Kind == Motif.Heal;
                    var tint = heal ? Life : Ice;
                    var center = p + Y * (heal ? t * 1.15f - .72f : 0);
                    Arc(center, Vector3.right, Vector3.forward, heal ? .54f : .65f + spread * .38f,
                        t * 3, Tau, tint, .046f, fade, 24);
                    for (int i = 0; i < 10; i++)
                    {
                        var dir = Orbit(i * 2.4f + t * 2);
                        var q = center + dir * (heal ? .54f : .55f + spread * .45f) + Y * ((i % 4 - 1) * .19f);
                        Stroke(q, q + Y * .23f + dir * (heal ? 0 : .18f), tint, .065f, fade, 5);
                        if (heal && i % 3 == 0) Light(q, Life, .23f, fade);
                    }
                    break;
                case Motif.Ignite:
                case Motif.Explosion:
                case Motif.Freeze:
                case Motif.Collapse:
                    bool ice = cue.Kind == Motif.Freeze;
                    bool boss = cue.Kind == Motif.Collapse;
                    float radius = boss ? 2.5f : cue.Kind == Motif.Ignite ? .44f : 1;
                    var color = ice ? Ice : boss ? Color.Lerp(Ice, Gold, t) : Fire;
                    Light(p, color, radius * (1.1f + .56f * spread), fade * fade);
                    for (int i = 0; i < (boss ? 25 : 13); i++)
                    {
                        Vector3 dir = Orbit(i * 2.4f) * (.44f + .12f * (i % 5)) + Y * ((i % 7 - 2) * .22f);
                        var tip = p + (dir * spread - Y * (.39f * t * t)) * radius;
                        Stroke(tip, tip + dir * (.29f * fade), color, ice || boss ? .09f : .052f, fade, ice || boss ? 5 : 4);
                    }
                    break;
                case Motif.Wound:
                    if (blood)
                        for (int i = 0; i < 6; i++)
                        {
                            var q = p + Orbit(i * 2.4f) * (.23f + spread * .29f) - Y * (t * t * .6f);
                            Quad(q, -up * .09f, right * .03f, Red * .4f, fade, 0);
                        }
                    break;
                case Motif.Storm:
                case Motif.Mirror:
                case Motif.Drain:
                    Link(cue, t);
                    break;
                case Motif.Art:
                    WeaponPulse(cue, spread, fade);
                    break;
            }
        }

        private void Link(Cue cue, float t)
        {
            bool lightning = cue.Kind == Motif.Storm;
            var color = lightning ? new Color(.38f, .52f, 1) : cue.Kind == Motif.Mirror ? Gold : Life;
            var start = cue.Point + cue.Direction;
            var last = start;
            int flicker = Mathf.FloorToInt(t * 5);
            for (int i = 1; i <= 16; i++)
            {
                float u = i / 16f;
                var point = Vector3.Lerp(start, cue.Point, u);
                var bend = lightning ? (up * Mathf.Sin(i * 19.7f + flicker) + right * Mathf.Cos(i * 47 + flicker)) * .2f :
                    Y * .42f + right * Mathf.Cos(u * 8 + t * 6) * .17f;
                point += bend * Mathf.Sin(u * Mathf.PI);
                float alpha = lightning ? 1 - t : Mathf.Clamp01(1 - Mathf.Abs(u - t) * 3);
                Stroke(last, point, color, .073f, alpha);
                if (lightning && i % 5 == 0)
                    Stroke(point, point + up * .28f - right * .17f, color, .037f, alpha);
                last = point;
            }
            Light(cue.Point, color, .61f, lightning ? 1 - t : t * (1 - t) * 4);
        }

        private void WeaponPulse(Cue cue, float s, float fade)
        {
            var p = cue.Point;
            var f = cue.Direction;
            var side = Vector3.Cross(Y, f);
            float radius = cue.Radius;
            switch (cue.Art)
            {
                case WeaponArt.BladeDance:
                    var cut = (side + Y * (cue.Index == 2 ? -.74f : .74f)) * (.5f + s * .55f);
                    Stroke(p - cut, p + cut, Gold, .083f * fade, fade);
                    Light(p, Gold, .64f, fade);
                    break;
                case WeaponArt.Bastion:
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * Tau / 6;
                        var q = p + (side * Mathf.Cos(a) + Y * Mathf.Sin(a)) * (.32f + s * .6f);
                        Arc(q, side, Y, .24f, Mathf.PI / 2, Tau, Ice, .034f, fade, 6);
                    }
                    break;
                case WeaponArt.Impale:
                    var tip = p + f * (s * .8f);
                    Stroke(tip - f * 1.5f, tip, Life, .088f, fade);
                    for (int i = -1; i <= 1; i += 2)
                        Stroke(tip - f * .6f + side * (.25f * i), tip, Ice, .09f, fade, 5);
                    break;
                case WeaponArt.Earthsplitter:
                    for (int i = -1; i <= 1; i++)
                    {
                        var q = p + side * (i * .53f);
                        Stroke(q, q + Y * ((i == 0 ? .98f : .53f) * s) + f * .25f, Fire, .18f, fade, 5);
                    }
                    break;
                case WeaponArt.Whirlwind:
                    for (int i = 0; i < 7; i++)
                    {
                        var dir = Orbit(i * Tau / 7 + s * 1.4f);
                        var q = p + dir * (radius * (.6f + .36f * s));
                        Stroke(q, q + Vector3.Cross(Y, dir) * .53f + Y * .28f, Red, .1f, fade, 5);
                    }
                    break;
                case WeaponArt.ArrowRain:
                    for (int i = 0; i < 9; i++)
                    {
                        var q = p + Orbit(i * 2.4f + cue.Index) * (radius * Mathf.Sqrt((i + .5f) / 9));
                        Light(q, Gold, .39f, fade);
                        Stroke(q, q + Y * .48f * s, Gold, .035f, fade);
                    }
                    break;
                case WeaponArt.Abyss:
                    p += Y * .93f;
                    Quad(p, right * (.59f + .19f * s), up * (.59f + .19f * s), Void, fade, 6);
                    for (int i = 0; i < 3; i++)
                        Arc(p, right, up, .45f + fade * .41f, i * Tau / 3 - s * 3, 1.4f, Void, .051f, fade, 9);
                    break;
            }
        }
    }
}
