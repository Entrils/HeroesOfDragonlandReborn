# Windows PowerShell, no Unity assemblies required.
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../Assets/Game'
$rules = Get-Content -Raw -Encoding UTF8 (Join-Path $root 'Items/TacticalRules.cs')
$map = Get-Content -Raw -Encoding UTF8 (Join-Path $root 'UI/Minimap/TacticalMapRules.cs')
$test = @'
namespace HeroesOfDragonland.Items
{
    using HeroesOfDragonland.UI.Minimap;
    public static class TacticsCheck
    {
        private static void Check(bool ok, string action)
        {
            if (!ok) throw new System.Exception(action);
        }
        public static void Run()
        {
            foreach (int hz in new int[] { 10, 30, 60, 120, 144, 240 })
            {
                var wrap = new TimedRestoration(40, 5);
                var tonic = new TimedRestoration(30, 6);
                double hp = 0, pool = 0;
                for (int i = 0; i < hz * 7; ++i)
                {
                    hp += wrap.Advance(1f / hz);
                    pool += tonic.Advance(1f / hz);
                }
                Check(System.Math.Abs(hp - 40) < .002 && System.Math.Abs(pool - 30) < .002, "restored at " + hz);
                Check(!wrap.Active && !tonic.Active && wrap.Advance(1) == 0, "expired");
            }
            var partial = new TimedRestoration(40, 5);
            Check(partial.Advance(0) == 0 && partial.Advance(2) == 16 && partial.Advance(9) == 24, "overshoot");
            Check(TacticalRules.Obscured(-5, 0, 5, 0, 4), "segment through cloud");
            Check(TacticalRules.Obscured(0, 0, 0, 5, 4), "viewer inside");
            Check(!TacticalRules.Obscured(-1, 0, 1, 0, 4), "close combat");
            Check(!TacticalRules.Obscured(5, 0, 10, 0, 4), "behind viewer");
            Check(!TacticalRules.Obscured(-5, 4.1f, 5, 4.1f, 4), "clear flank");
            foreach (TacticalKind kind in System.Enum.GetValues(typeof(TacticalKind)))
                Check(TacticalRules.Cooldown(kind) == ((int)kind == 0 ? 0 : (int)kind <= 4 ? 8 : 15), "cooldown " + kind);

            var cache = new EnemyRevealCache();
            cache.Bind("match:1:player", MapTeam.A);
            var shot = new EnemyRevealSnapshot { Scope = "match:1:player", Audience = MapTeam.B,
                Token = "scout:3", ObservedAt = 10, ExpiresAt = 11.25, Position = new MapPoint(3,0,9) };
            Check(!cache.Accept(shot, 10), "wrong team");
            shot.Audience = MapTeam.A;
            Check(cache.Accept(shot, 10) && !cache.Accept(shot, 10), "new snapshot only");
            var list = new System.Collections.Generic.List<MapMarker>();
            cache.Append(list, 11);
            Check(list.Count == 1 && list[0].Kind == MapMarkerKind.RevealedEnemy, "scout contact");
            list.Clear();
            cache.Append(list, 11.25);
            Check(list.Count == 0, "scout expiry");
            cache.Bind("match:2:player", MapTeam.A);
            Check(!cache.Accept(shot, 10), "old round");
        }
    }
}
'@
Add-Type -TypeDefinition (@($map, ($rules -replace '^using System;', ''), $test) -join [Environment]::NewLine)
[HeroesOfDragonland.Items.TacticsCheck]::Run()
Write-Output 'M112 PASS: restoration at 6 tick rates, smoke sight lines, cooldown groups and scoped scout contacts.'
