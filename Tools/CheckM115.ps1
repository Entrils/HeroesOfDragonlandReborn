# Windows PowerShell, without Unity. Exercise scoreboard formatting and level progress.
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../Assets/Game'
$rules = Get-Content -Raw -Encoding UTF8 (Join-Path $root 'Core/ScoreboardRules.cs')
$checks = @'
namespace HeroesOfDragonland.Multiplayer
{
    public static class ScoreboardChecks
    {
        private static void Check(bool success, string title)
        {
            if (!success) throw new Exception(title);
        }
        public static void Run()
        {
            Check(ScoreboardRules.LevelFraction(0, 100, false) == 0f, "empty after level up");
            Check(ScoreboardRules.LevelFraction(100, 400, false) == .25f, "quarter circle");
            Check(ScoreboardRules.LevelFraction(300, 600, false) == .5f, "half circle");
            Check(ScoreboardRules.LevelFraction(250, 600, false) < .5f, "death loss reduces progress");
            Check(ScoreboardRules.LevelFraction(0, 0, true) == 1f, "maximum level");
            Check(ScoreboardRules.LevelFraction(0, 0, false) == 0f, "waiting for session");
            Check(ScoreboardRules.LevelFraction(long.MaxValue, 100, false) == 1f, "clamp surplus");
            Check(ScoreboardRules.Nickname(null) == "Player", "no name");
            Check(ScoreboardRules.Nickname("\r\n\t\u202e") == "Player", "control-only name");
            Check(ScoreboardRules.Nickname(" \u041c\u0430\u0433\n\u202e ") == "\u041c\u0430\u0433", "localized single-line name");
            Check(ScoreboardRules.Nickname("A\u2028B") == "A B", "unicode line separator");
            Check(ScoreboardRules.Nickname(new string('x', 30)).Length == 28, "profile limit");
            Check(ScoreboardRules.Nickname(new string('a', 27) + "\ud83d\udc09").Length == 27, "no split pair");
            Check(ScoreboardRules.Nickname("\ud83d\udc09").Length == 2, "valid pair");
            Check(ScoreboardRules.Nickname("\udc09X\ud83d") == "X", "invalid pair");
            Check(ScoreboardRules.Ping(0.0426) == 43 && ScoreboardRules.Ping(.0001) == 1, "seconds to milliseconds");
            Check(ScoreboardRules.Ping(12) == 9999, "bound large RTT");
            foreach (double value in new[] { -1d, 0d, double.NaN, double.PositiveInfinity })
                Check(ScoreboardRules.Ping(value) == -1, "missing sample");
        }
    }
}
'@
Add-Type -TypeDefinition ($rules + [Environment]::NewLine + $checks)
[HeroesOfDragonland.Multiplayer.ScoreboardChecks]::Run()

$bindings = Get-Content -Raw -Encoding UTF8 (Join-Path $root 'Player/PlayerBindings.cs')
$actions = [regex]::Match($bindings, 'enum PlayerControl\s*\{([^}]+)').Groups[1].Value
$names = [regex]::Matches($actions, '(?m)^\s*(\w+),?\s*$') | ForEach-Object { $_.Groups[1].Value }
$definitions = [regex]::Matches($bindings, 'new\(PlayerControl\.(\w+),') | ForEach-Object { $_.Groups[1].Value }
if (($names -join ',') -ne ($definitions -join ',')) { throw 'PlayerControl and binding indices must match.' }
if ($bindings -notmatch 'new\(PlayerControl\.Scoreboard,.*"Tab", ""\)' -or [regex]::Matches($bindings, 'new\(PlayerControl\..*"Tab"').Count -ne 1) {
    throw 'Tab needs one scoreboard binding.'
}
Write-Output 'M115 PASS: XP ring, keyboard binding order, Tab, safe nicknames, Unicode and RTT conversion.'
