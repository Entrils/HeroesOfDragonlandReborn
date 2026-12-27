# Compile the same decisions used by the server, without Fusion or Unity assemblies.
$ErrorActionPreference = 'Stop'
$game = Join-Path $PSScriptRoot '../Assets/Game'
function Read-BotEnum([string]$path, [string]$name) {
    $source = Get-Content -Raw -Encoding UTF8 (Join-Path $game $path)
    $definition = [regex]::Match($source, "enum $name\s*\{[^}]+\}")
    if (!$definition.Success) { throw "Missing $name in $path" }
    return $definition.Value
}

$rules = Get-Content -Raw -Encoding UTF8 (Join-Path $game 'AI/BotTeamRules.cs')
$kinds = Read-BotEnum 'Player/TeamPings.cs' 'TeamPingKind'
$goals = Read-BotEnum 'AI/DeveloperBotBrain.cs' 'DeveloperBotGoal'
$tests = @'
namespace HeroesOfDragonland.Multiplayer
{
    using System;
    public static class BotDecisionCheck
    {
        private static int checks;
        private static void Check(bool ok, string description)
        {
            if (!ok) throw new Exception(description);
            checks++;
        }
        public static int Run()
        {
            checks = 0;
            foreach (TeamPingKind kind in Enum.GetValues(typeof(TeamPingKind)))
            {
                Check(BotTeamRules.Priority(TeamPingKind.Location, true) > BotTeamRules.Priority(kind, false),
                    "AI displaced a player command");
                Check(!BotTeamRules.InReach(kind, true, 43, 1, 1), "Out of range " + kind);
                Check(!BotTeamRules.ShouldTravel(kind, true, 12, 3, false, false, 0), "Ignored immediate threat");
                Check(!BotTeamRules.ShouldTravel(kind, true, 12, 10, true, false, 0), "Abandoned visible priority target");
                Check(!BotTeamRules.ShouldTravel(kind, false, 12, 10, false, true, 0), "Abandoned home defense");
                if (kind != TeamPingKind.Retreat)
                    Check(!BotTeamRules.InReach(kind, false, 4, .2f, 1), "Wounded bot committed " + kind);
            }
            Check(BotTeamRules.InReach(TeamPingKind.Retreat, true, 18, .1f, 0), "Nearby wounded bot must withdraw");
            Check(!BotTeamRules.InReach(TeamPingKind.Retreat, true, 18.1f, 1, 1), "Retreat pulled distant ally");
            Check(!BotTeamRules.InReach(TeamPingKind.Boss, true, 8, .57f, 1) &&
                !BotTeamRules.InReach(TeamPingKind.Boss, false, 8, 1, .3f), "Boss readiness");
            Check(BotTeamRules.InReach(TeamPingKind.Boss, false, 15, .8f, .8f), "Ready support rejected");
            Check(!BotTeamRules.CanEngageBoss(0, 3, 6, .7f), "An invitation alone must not unlock an attack");
            Check(BotTeamRules.CanEngageBoss(1, 3, 6, .1f), "Visible support should enable a joint attack");
            Check(!BotTeamRules.CanEngageBoss(0, 6, 6, .24f) && BotTeamRules.CanEngageBoss(0, 6, 6, .25f),
                "Solo engagement still requires level and gear");
            Check(BotTeamRules.Priority(TeamPingKind.Danger, false) > BotTeamRules.Priority(TeamPingKind.Fortress, false),
                "Home alarm lost to siege");
            Check(BotTeamRules.Matches(TeamPingKind.Enemy, DeveloperBotGoal.EnemyPlayer, 2) &&
                !BotTeamRules.Matches(TeamPingKind.Enemy, DeveloperBotGoal.EnemyPlayer, 7) &&
                !BotTeamRules.Matches(TeamPingKind.Enemy, DeveloperBotGoal.Chest, 1), "Focus point or actor type");
            Check(BotTeamRules.Matches(TeamPingKind.Fortress, DeveloperBotGoal.FortressGate, 2) &&
                BotTeamRules.Matches(TeamPingKind.Fortress, DeveloperBotGoal.FortressGuard, 6), "Siege targets");
            Check(BotTeamRules.ShouldTravel(TeamPingKind.Fortress, false, 25, 10, false, false, 40) &&
                !BotTeamRules.ShouldTravel(TeamPingKind.Fortress, false, 25, 10, false, false, 70), "Siege vs local fight");
            Check(BotTeamRules.ShouldTravel(TeamPingKind.Enemy, false, 12, 10, false, false, 55),
                "Assist should interrupt farming");
            Check(BotTeamRules.ShouldTravel(TeamPingKind.Location, true, 1, 10, false, false, 45),
                "Stay at the rally point until expiry");

            // The same nearest healthy responder wins regardless of roster enumeration order.
            foreach (int[] lanes in new int[][] { new int[] {0,1,2}, new int[] {2,1,0}, new int[] {1,0,2} })
            {
                float best = float.PositiveInfinity;
                int chosen = int.MaxValue;
                foreach (int lane in lanes)
                {
                    float distance = lane == 0 ? 2 : 8;
                    if (!BotTeamRules.InReach(TeamPingKind.Enemy, false, distance, lane == 0 ? .2f : 1, 1)) continue;
                    if (BotTeamRules.PreferResponder(distance, lane, best, chosen)) { chosen = lane; best = distance; }
                }
                Check(chosen == 1, "Unstable responder");
            }
            for (int i = 0; i < 3; i++)
            {
                float z = BotTeamRules.GateOffset(i);
                Check(Math.Abs(z) + .5f < 2.9f, "Outside gate face");
                for (int j = 0; j < i; j++)
                    Check(Math.Abs(z - BotTeamRules.GateOffset(j)) > 1, "Overlapping gate slots");
            }
            return checks;
        }
    }
}
'@
Add-Type -TypeDefinition "#define DEBUG`n$rules`nnamespace HeroesOfDragonland.Multiplayer { $kinds $goals }`n$tests"
$count = [HeroesOfDragonland.Multiplayer.BotDecisionCheck]::Run()
Write-Output "M110 passed $count checks for team decisions, responder selection, focus and gate spacing."
