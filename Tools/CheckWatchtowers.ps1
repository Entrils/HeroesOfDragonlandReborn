param([switch]$ExportPreview)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
function Read-TowerFile([string]$relative) {
    Get-Content -Raw -Encoding UTF8 -LiteralPath (Join-Path $root $relative)
}
$teams = Read-TowerFile 'Assets/Game/Core/TeamId.cs'
$rules = Read-TowerFile 'Assets/Game/World/WatchtowerRules.cs'
$geometry = Read-TowerFile 'Assets/Game/Art/WatchtowerGeometry.cs'
$fixture = @'
namespace HeroesOfDragonland.Multiplayer
{
    public static class TowerChecks
    {
        private static void Check(bool valid, string message)
        {
            if (!valid) throw new Exception(message);
        }

        public static void CheckTeam(TeamId owner, TeamId opponent)
        {
            Check(!WatchtowerRules.Enemy(owner, owner) && WatchtowerRules.Enemy(owner, opponent)
                && !WatchtowerRules.Enemy(owner, TeamId.Unassigned), "target teams");
            int hp = WatchtowerRules.Durability;
            Check(WatchtowerRules.CanTravel(owner, owner, hp-1, true, false), "last point");
            Check(!WatchtowerRules.CanTravel(owner, opponent, 0, true, false), "enemy");
            Check(!WatchtowerRules.CanTravel(owner, owner, hp, true, false), "destroyed");
            Check(!WatchtowerRules.CanTravel(owner, owner, 0, false, false), "airborne");
            Check(!WatchtowerRules.CanTravel(owner, owner, 0, true, true), "busy");
        }

        public static void Run(string dir)
        {
            CheckTeam(TeamId.TeamA, TeamId.TeamB);
            CheckTeam(TeamId.TeamB, TeamId.TeamA);
            Check(WatchtowerRules.Index(TeamId.Unassigned) == -1, "unassigned");
            int hp = WatchtowerRules.Durability;
            Check(WatchtowerRules.Strike(hp-2,1.1f) == hp && WatchtowerRules.Strike(12, float.MaxValue) == hp,
                "damage cap");
            foreach (float invalid in new float[] { 0, -3, float.NaN, float.PositiveInfinity })
                Check(WatchtowerRules.Strike(4,invalid)==4, "invalid strike");
            float r = WatchtowerRules.Range;
            Check(WatchtowerRules.InRange(r,0) && !WatchtowerRules.InRange(0,-r-.01f)
                && !WatchtowerRules.InRange(r,r), "range");
            Check(WatchtowerRules.MuzzleRadius > WatchtowerRules.Radius, "shot starts beyond collider");
            var slots = new HashSet<float>();
            for (int i = 0; i < WatchtowerRules.LandingSlots; i++)
                Check(slots.Add((WatchtowerRules.LandingDegrees(i)+360) % 360), "duplicate landing slot");
            Check(slots.Count == 12 && 2*WatchtowerRules.LandingDistance*Math.Sin(Math.PI/slots.Count)>1.1,
                "simultaneous landing clearance");
            for (int i=0; i<4; i++)
            {
                var mesh = new WatchtowerGeometry();
                if (i==3) mesh.Arrow(); else mesh.Build(i==0, i==2);
                Check(mesh.Points.Count > 0 && mesh.Points.Count < 65535 && mesh.Points.Count==mesh.Tints.Count, "mesh channels");
                for (int j=0; j<mesh.Faces.Count; j+=3)
                {
                    Vector3 a=mesh.Points[mesh.Faces[j]], b=mesh.Points[mesh.Faces[j+1]], c=mesh.Points[mesh.Faces[j+2]];
                    Check(Vector3.Cross(b-a,c-a).LengthSquared()>1e-12f, "empty face");
                }
                if (string.IsNullOrEmpty(dir)) continue;
                using (var file = new System.IO.StreamWriter(System.IO.Path.Combine(dir, i + ".mesh")))
                    for (int j=0; j<mesh.Points.Count; j++)
                    {
                        Vector3 p = mesh.Points[j];
                        file.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                            "{0:R} {1:R} {2:R} {3}",p.X,p.Y,p.Z,mesh.Tints[j]));
                    }
            }
        }
        public static float Flank() { return WatchtowerRules.Flank; }
        public static float Landing() { return WatchtowerRules.LandingDistance; }
        public static float Range() { return WatchtowerRules.Range; }
    }
}
'@
$code = 'using HeroesOfDragonland.Teams;' + $geometry + $teams + $rules.Substring($rules.IndexOf('namespace ')) + $fixture
Add-Type -ReferencedAssemblies 'System.Numerics.dll','System.Numerics.Vectors.dll' -TypeDefinition $code
$check = [HeroesOfDragonland.Multiplayer.TowerChecks]
$dir = ''
if ($ExportPreview) { $dir = (New-Item -ItemType Directory -Force (Join-Path $root 'Builds/TowerReview')).FullName }
$check::Run($dir)

$scene = Read-TowerFile 'Assets/Scenes/DragonlandBattlefield.unity'
$spawner = [regex]::Match($scene,'(?ms)Multiplayer\.NetworkCampSpawner\r?\n(.*?)^---').Groups[1].Value
$camps = [regex]::Matches($spawner,'localPosition: \{x: ([-.\d]+), y: 0, z: ([-.\d]+)\}')
if ($camps.Count -ne 11) { throw 'Review battlefield camp placement' }
$nearest = 999.0
foreach ($camp in $camps) {
    $x = [double]$camp.Groups[1].Value
    $z = [math]::Abs([double]$camp.Groups[2].Value) - $check::Flank()
    $nearest = [math]::Min($nearest, [math]::Sqrt($x*$x + $z*$z))
}
if ($nearest -le $check::Range() + 3 -or $nearest -le $check::Landing() + 9.5) { throw 'Insufficient camp clearance' }
function Read-TowerNumber([string]$data,[string]$key) {
    $match = [regex]::Match($data, "(?m)^  $key" + ': ([-.\d]+)')
    if (!$match.Success) { throw "Missing field $key" }
    return [double]$match.Groups[1].Value
}
# Test both opposing orientations of the four closest camps against their authored patrols.
$medium = Read-TowerFile 'Assets/Game/Data/Battlefield/MediumCamp.asset'
$patrol = 0.0
foreach ($mob in 'MediumBear', 'MediumWolf') {
    $profile = Read-TowerFile "Assets/Game/Data/Battlefield/$mob.asset"
    $patrol = [Math]::Max($patrol, (Read-TowerNumber $profile 'detectionRadius') + (Read-TowerNumber $profile 'patrolRadius'))
}
$offsets = [regex]::Matches($medium,'offset: \{x: ([-.\d]+), y: 0, z: ([-.\d]+)\}')
if ($offsets.Count -ne 2) { throw 'Review medium camp offsets' }
$mobDistance = 999.0
foreach ($camp in $camps) {
    $x = [double]$camp.Groups[1].Value
    $z = [double]$camp.Groups[2].Value
    if ([math]::Abs($z) -lt 30) { continue }
    foreach ($offset in $offsets) {
        $dx = $x - [math]::Sign($x) * [double]$offset.Groups[1].Value
        $dz = $z - [math]::Sign($x) * [double]$offset.Groups[2].Value - [math]::Sign($z) * $check::Flank()
        $mobDistance = [Math]::Min($mobDistance, [Math]::Sqrt($dx*$dx + $dz*$dz))
    }
}
if ($mobDistance -eq 999 -or $mobDistance -le $patrol + $check::Range()) { throw 'Watchtower overlaps a patrol' }
Write-Output ("PASS 24 landings. Nearest authored enemy spawn {0:F2} m, detection plus patrol {1:F1} m, shot radius {2} m." -f $mobDistance,$patrol,$check::Range())
if ($check::Flank() + $check::Range() -gt 54) { throw 'Tower range exceeds field' }
$scroll = Read-TowerFile 'Assets/Game/Data/Items/TowerScroll.asset'
$effect = Read-TowerFile 'Assets/Game/Data/Items/TowerScrollEffect.asset'
$catalog = Read-TowerFile 'Assets/Game/Data/Items/TestItemCatalog.asset'
foreach ($name in 'TowerScroll','TowerScrollEffect') {
    $id = [regex]::Match((Read-TowerFile "Assets/Game/Data/Items/$name.asset.meta"),'guid: ([0-9a-f]{32})').Groups[1].Value
    if (!$id -or ($name -eq 'TowerScroll' -and (!$scroll.Contains("id: $id") -or !$catalog.Contains("guid: $id"))) -or
        ($name -eq 'TowerScrollEffect' -and !$scroll.Contains("guid: $id"))) { throw "Invalid reference for $name" }
}
if ($effect -notmatch 'effect: 11\b' -or $effect -notmatch 'cooldown: 12\b' -or $scroll -notmatch 'maximumStackSize: 3\b') {throw 'Scroll settings changed'}
$table = Read-TowerFile 'Assets/Art/UI/Resources/Dragonland/Localization.txt'
foreach ($field in 'displayName','description') {
    $key = [regex]::Match($scroll,"(?m)^  $field" + ': (.+)').Groups[1].Value.Trim()
    if (!$key -or !$table.Contains($key)) { throw "Missing $field translation" }
}
Write-Output ("PASS tower teams, damage, travel, range, geometry, scroll and 11 camp anchors. Closest camp {0:F2} m." -f $nearest)
