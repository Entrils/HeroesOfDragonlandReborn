# Offline tests for team sight, Warden combat and presentation thresholds.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
function Read-BattlefieldFile([string]$path) {
    Get-Content -Raw -Encoding UTF8 -LiteralPath (Join-Path $root "Assets/Game/$path")
}
$fixture = @'
namespace HeroesOfDragonland.Multiplayer
{
    using HeroesOfDragonland.UI.Minimap;
    public static class FieldChecks
    {
        private static void Check(bool test, string field)
        {
            if (!test) throw new System.Exception(field);
        }
        public static void Run()
        {
            Check(BattlefieldRules.Inside(14, 0, BattlefieldRules.PlayerSight) &&
                !BattlefieldRules.Inside(14, .2f, BattlefieldRules.PlayerSight), "hero sight");
            Check(BattlefieldRules.Inside(0, 16, BattlefieldRules.TowerSight) &&
                !BattlefieldRules.Inside(.2f, 16, BattlefieldRules.TowerSight), "tower sight");
            Check(BattlefieldRules.Concealed(3, 0, false, false) &&
                !BattlefieldRules.Concealed(3, 0, true, false) &&
                !BattlefieldRules.Concealed(3, 0, false, true) &&
                !BattlefieldRules.Concealed(0, 2.5f, false, false), "ambush exceptions");
            var cache = new EnemyRevealCache();
            cache.Bind("r1", MapTeam.A);
            var shot = new EnemyRevealSnapshot { Audience = MapTeam.A, Scope = "r1", Token = "scout:1",
                Position = new MapPoint(3,1,2), ObservedAt = 5, ExpiresAt = 5 + BattlefieldRules.ContactSeconds };
            Check(cache.Accept(shot, 5), "contact");
            var marks = new System.Collections.Generic.List<MapMarker>();
            cache.Append(marks, 5 + BattlefieldRules.Pulse);
            Check(marks.Count == 1, "continuous sight");
            marks.Clear();
            cache.Append(marks, 5.5);
            Check(marks.Count == 0, "expired scout");
            cache.Bind("r1", MapTeam.B);
            Check(!cache.Accept(shot, 5), "cross team");
            Check(!BattlefieldRules.FinalPhase(451,1800,false) && BattlefieldRules.FinalPhase(450,1800,false)
                && !BattlefieldRules.FinalPhase(450,1800,true) && !BattlefieldRules.FinalPhase(0,1800,false), "committed windup");
            Check(!BattlefieldRules.InBand(4,2.8f,8) && BattlefieldRules.InBand(9,2.8f,8)
                && BattlefieldRules.InBand(64,2.8f,8) && !BattlefieldRules.InBand(65,2.8f,8)
                && BattlefieldRules.InBand(0,0,4), "ring and ordinary attacks");
            Check(BattlefieldRules.BlessingTime(true,true,90,10)==80 &&
                BattlefieldRules.BlessingTime(true,false,90,10)==0 &&
                BattlefieldRules.BlessingTime(true,true,90,90)==0 &&
                BattlefieldRules.BlessingTime(false,true,90,10)==0, "team boon");
            Check(BattlefieldRules.Wear(1)==0 && BattlefieldRules.Wear(.65f)==1 &&
                BattlefieldRules.Wear(.3f)==2 && BattlefieldRules.Wear(0)==3, "wear stages");
        }
    }
}
'@
$map = Read-BattlefieldFile 'UI/Minimap/TacticalMapRules.cs'
$rules = Read-BattlefieldFile 'Core/BattlefieldRules.cs'
Add-Type -TypeDefinition (@($map,$rules,$fixture) -join [Environment]::NewLine)
[HeroesOfDragonland.Multiplayer.FieldChecks]::Run()
function Confirm-BattlefieldLink([string]$parent, [string]$child) {
    $id = [regex]::Match((Read-BattlefieldFile "$child.meta"),'guid: ([0-9a-f]{32})').Groups[1].Value
    if (!$id -or !(Read-BattlefieldFile $parent).Contains("guid: $id")) { throw "Missing $parent -> $child" }
}
Confirm-BattlefieldLink 'Data/Battlefield/BossKnight.asset' 'Data/Battlefield/StoneWardenEncounter.asset'
Confirm-BattlefieldLink 'Data/Battlefield/StoneWardenEncounter.asset' 'Data/Battlefield/WardenFinalAttacks.asset'
Confirm-BattlefieldLink 'Data/Items/TestItemCatalog.asset' 'Data/Items/ScoutTotem.asset'
Confirm-BattlefieldLink 'Data/Items/ScoutTotem.asset' 'Data/Deployables/Resources/Tactics/ScoutTotem.asset'
$pattern = Read-BattlefieldFile 'Data/Battlefield/WardenFinalAttacks.asset'
if (($pattern -split 'displayName:').Length -ne 4 -or $pattern -notmatch 'radius: 8\s+innerRadius: 2\.8\s+angle: 360') { throw 'Final attack set' }
$ward = Read-BattlefieldFile 'Data/Deployables/Resources/Tactics/ScoutTotem.asset'
if ($ward -notmatch 'effectRadius: 12\b' -or $ward -notmatch 'lifetime: 20\.25' -or $ward -notmatch 'armingSeconds: 0\.25') { throw 'Ward timing' }
$audio = Read-BattlefieldFile 'Audio/AudioCue.cs'
foreach ($file in 'Watchtower','StructureDamageView','BreakableCover') {
    foreach ($cue in [regex]::Matches((Read-BattlefieldFile "World/$file.cs"), 'AudioCue\.(\w+)')) {
        if ($audio -notmatch ('\b' + $cue.Groups[1].Value + '\b')) { throw "Unknown cue $cue" }
    }
}
Write-Output 'PASS team sight, brush, scoped expiry, 3 Warden phases, ring boundaries, boon, damage stages, audio and asset links.'
