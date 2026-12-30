$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../Assets/Game'
$bindings = Get-Content -Raw -Encoding UTF8 (Join-Path $root 'Player/PlayerBindings.cs')
if ($bindings -notmatch 'new\(PlayerControl\.Jump,.*"Space", ""\)' -or
    $bindings -notmatch 'new\(PlayerControl\.Light,.*"Mouse1", ""\)' -or
    $bindings -match 'PlayerControl\.Audio|"F10"|CanShare') { throw 'Unexpected keyboard defaults' }
$kind = [regex]::Match((Get-Content -Raw (Join-Path $root 'Combat/WeaponComboDefinition.cs')), 'public enum AttackInputKind\s*\{[^}]+\}').Value
$press = Get-Content -Raw (Join-Path $root 'Combat/AttackPressSequence.cs')
$jump = Get-Content -Raw (Join-Path $root 'Player/ArenaJump.cs')
$window = Get-Content -Raw (Join-Path $root 'Combat/CombatInputWindow.cs')
# Compile server input handling with stand-ins for Unity/Fusion value types.
$inputSource = Get-Content -Raw (Join-Path $root 'Player/NetworkPlayerInput.cs')
$inputSource = $inputSource.Substring($inputSource.IndexOf('namespace ')).Replace(' : INetworkInput','').Replace('NetworkBool','bool').Replace('NetworkId','int')
$continuity = Get-Content -Raw (Join-Path $root 'Player/ServerInputContinuity.cs')
$continuity = $continuity.Substring($continuity.IndexOf('namespace ')).Replace('BowTarget = default;', 'BowTarget = 0;').Replace('last = default;', 'last = default(NetworkPlayerInput);')
$tests = @'
namespace HeroesOfDragonland.Multiplayer
{
    public struct Vector2 { public int x; public static readonly Vector2 zero = new Vector2(); }
    public struct Vector3 { public int x; public static readonly Vector3 zero = new Vector3(); }
    internal static class Mathf
    {
        internal static int FloorToInt(float x) { return (int)Math.Floor(x); }
        internal static int CeilToInt(float x) { return (int)Math.Ceiling(x); }
    }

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
                var server = new ServerInputContinuity();
                var sample = new NetworkPlayerInput { HasSample = true, Block = true, Dodge = true, Attack = true,
                    Move = new Vector2 { x = 1 }, BowAim = new Vector3 { x = 1 }, BowTarget = 27 };
                bool baseline;
                server.Resolve(sample, dt, out baseline);
                for (int n = 1; n <= rate / 5; n++)
                {
                    var held = server.Resolve(new NetworkPlayerInput(), dt, out baseline);
                    Check(!held.HasSample && !held.Dodge && !held.Attack && held.BowTarget == 0 && held.BowAim.x == 0,
                        "missing input replayed action or aim");
                    bool withinHold = n <= rate / 20;
                    Check(held.Block == withinHold && (held.Move.x != 0) == withinHold && held.SuppressAttacks != withinHold,
                        "50ms input hold");
                }
                var resumed = server.Resolve(sample, dt, out baseline);
                Check(baseline && !resumed.Dodge, "200ms gap must reset input baseline");
                server.Resolve(sample, dt, out baseline);
                Check(!baseline, "repeated input reset");
                server.Reset();
                Check(server.Resolve(new NetworkPlayerInput(), dt, out baseline).SuppressAttacks, "reconnect carried input");
                var tap = new HeroesOfDragonland.Combat.CombatInputWindow();
                Check(tap.Tick(true, 0, dt) && !tap.Pending, "immediate attack");
                Check(!tap.Tick(true, .15f, dt) && !tap.Pending, "too early");
                Check(!tap.Tick(true, .12f, dt) && tap.Pending, "last part of recovery");
                for (int n = 1; n * dt < .12f; n++)
                    Check(!tap.Tick(false, .12f - n * dt, dt), "recovery skipped");
                Check(tap.Tick(false, 0, dt) && !tap.Tick(false, 0, dt), "buffer must execute once");
                tap.Tick(true, .05f, dt);
                tap.Clear();
                Check(!tap.Tick(false, 0, dt), "suppression must clear buffer");
                tap.Tick(true, .05f, dt);
                Check(!tap.Tick(false, 0, .3f), "replayed after a stall");
                tap.Tick(true, .05f, dt);
                for (int n = 0; n < rate; n++) tap.Tick(false, .05f, dt);
                Check(!tap.Tick(false, 0, dt), "stale buffer");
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
Add-Type -TypeDefinition ($jump + "`nnamespace HeroesOfDragonland.Combat { $kind }`n" + $press + "`n" + $window + "`n" + $inputSource + "`n" + $continuity + "`n" + $tests)
[HeroesOfDragonland.Multiplayer.PlayerControlsCheck]::Run()
Write-Output 'PASS controls, combat input buffer and jump at 20/30/60/120 Hz, ceiling, landing, input loss, duplicate taps, suppression, reconnect and reset.'
