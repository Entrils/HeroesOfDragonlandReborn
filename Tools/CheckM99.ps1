# Read-only check for the original M99 checkout or its extracted ZIP.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$issues = [System.Collections.Generic.List[string]]::new()
$required = @(
    'ProjectSettings/ProjectVersion.txt', 'Packages/manifest.json', 'Packages/packages-lock.json',
    'Assets/Scenes/MainMenu.unity', 'Assets/Scenes/DragonlandBattlefield.unity', 'Assets/Scenes/TrainingGrounds.unity',
    'Assets/Art/Environment/Resources/BorderwoodDusk.exr',
    'Assets/Art/Environment/Resources/BorderwoodWindLit.shader',
    'Assets/Art/Environment/Resources/BorderwoodParticles.shader',
    'Assets/Art/Environment/BorderwoodWind.hlsl',
    'ArtSource/Environment/BorderwoodRoad/BorderwoodRoad.blend',
    'ArtSource/Environment/BorderwoodRoad/BorderwoodKeep.blend',
    'ArtSource/Characters/SK_BorderScout/SK_BorderScout_Ashwing.blend',
    'ArtSource/Characters/SK_BorderScout/SK_BorderScout_March.blend'
)
$stems = @()
foreach ($name in 'BrownBear','TimberWolf') {
    foreach ($suffix in 'Dusk','DuskLarge') {
        $stems += "Creatures/SK_$name/Dusk/SK_${name}_$suffix"
    }
}
foreach ($name in 'NeutralKnight','StoneWarden','NeutralArcher','NeutralMage','CastleGuard') {
    $stems += "Characters/SK_$name/Dusk/SK_${name}_Dusk"
}
foreach ($team in 'TeamA','TeamB') {
    $stems += "Characters/FortressKings/$team/Dusk/SK_FortressKing_${team}_Dusk"
}
foreach ($stem in $stems) {
    $required += "ArtSource/$stem.blend","ArtSource/$stem.fbx"
}
foreach ($file in $required) {
    if (!(Test-Path -LiteralPath (Join-Path $root $file) -PathType Leaf)) { $issues.Add($file) }
    if ($file.StartsWith('Assets/') -and !(Test-Path -LiteralPath (Join-Path $root "$file.meta"))) {
        $issues.Add("$file.meta")
    }
}
$counts = @{'.fbx'=0; '.blend'=0}
$folders = 'Assets','ArtSource','Documentation','ProjectSettings','Packages','Tools','Tests','reference'
foreach ($folder in $folders) {
    foreach ($item in (Get-ChildItem -LiteralPath (Join-Path $root $folder) -File -Recurse)) {
        if ($counts.ContainsKey($item.Extension)) {
            $counts[$item.Extension]++
            if ($item.Length -lt 1024) { $issues.Add("Truncated model: $($item.FullName)") }
        }
        if ($item.Length -ge 100 -and $item.Length -lt 1024) {
            $bytes = [IO.File]::ReadAllBytes($item.FullName)
            if ([Text.Encoding]::ASCII.GetString($bytes).StartsWith('version https://git-lfs.github.com/spec/v1')) {
                $issues.Add("LFS pointer: $($item.FullName)")
            }
        }
    }
}
Write-Output "FBX $($counts['.fbx']) / BLEND $($counts['.blend'])"
if ($counts['.fbx'] -lt 127 -or $counts['.blend'] -lt 90) { $issues.Add('Incomplete M99 model set') }
if ($issues.Count) { throw ($issues -join [Environment]::NewLine) }
Write-Output 'M99 OK - required files found, no unexpanded LFS pointers detected.'
