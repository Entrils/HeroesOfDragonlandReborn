$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../Assets/Game'
$bindings = Get-Content -Raw -Encoding UTF8 (Join-Path $root 'Player/PlayerBindings.cs')
if ($bindings -notmatch 'new\(PlayerControl\.Jump,.*"Space", ""\)' -or
    $bindings -notmatch 'new\(PlayerControl\.Light,.*"Mouse1", ""\)' -or
    $bindings -match 'PlayerControl\.Audio|"F10"|CanShare') { throw 'Unexpected keyboard defaults' }
$kind = [regex]::Match((Get-Content -Raw (Join-Path $root 'Combat/WeaponComboDefinition.cs')), 'public enum AttackInputKind\s*\{[^}]+\}').Value
$press = Get-Content -Raw (Join-Path $root 'Combat/AttackPressSequence.cs')
$jump = Get-Content -Raw (Join-Path $root 'Player/ArenaJump.cs')
$tests = @'
namespace HeroesOfDragonland.Multiplayer
{
    public static class PlayerControlsCheck
    {
        private static void Check(bool success, string why)
        {
            if (!success) throw new Exception(why);
        }
        public static void Run()
        {
            foreach (int rate in new int[] { 20, 30, 60, 120 })
            {
                ArenaJump jump = new ArenaJump();
                Check(!jump.ReadPress(44, true, false), "baseline");
                Check(!jump.ReadPress(45, false, false), "missing tick");
                Check(jump.ReadPress(45, true, false), "short tap");
                float ground = 1.25f, y = ground, peak = y, dt = 1f / rate;
                jump.Start(y);
                int ticks = 0;
                while (jump.Airborne && ticks < rate)
                {
                    ticks++;
                    y = jump.Advance(y, dt);
                    peak = Math.Max(peak, y);
                    if (ticks == 2)
                    {
                        Check(!jump.ReadPress(46, true, false), "air jump");
                        jump.Start(y);
                    }
                }
                Check(!jump.Airborne && y == ground && Math.Abs(peak - ground - 1.5f) < .01f, "jump height or landing");
                Check(Math.Abs(ticks * dt - .69282f) <= dt, "jump duration");
                Check(!jump.ReadPress(46, true, false), "held press replayed on landing");
                Check(!jump.ReadPress(47, true, true) && !jump.ReadPress(47, true, false), "suppressed press replayed");
                Check(!jump.ReadPress(45, true, false), "old sample");
                jump.ResetInput();
                Check(!jump.ReadPress(uint.MaxValue, true, false) && jump.ReadPress(0, true, false), "reconnect baseline / wrap");
                jump.Start(y);
                y = jump.Advance(y, dt);
                jump.HitCeiling();
                Check(jump.Advance(y, dt) < y, "ceiling");
                jump.Land();
                Check(!jump.Airborne && jump.Advance(3, dt) == 3, "death / respawn");
            }
        }
    }
}
'@
Add-Type -TypeDefinition ($jump + "`nnamespace HeroesOfDragonland.Combat { $kind }`n" + $press + "`n" + $tests)
[HeroesOfDragonland.Multiplayer.PlayerControlsCheck]::Run()
Write-Output 'PASS controls, jump at 20/30/60/120 Hz, ceiling, landing, input loss, duplicate taps, suppression, reconnect and reset.'
