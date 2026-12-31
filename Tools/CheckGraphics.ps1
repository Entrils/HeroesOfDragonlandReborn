# Offline checks for the profile rules and the PC renderer referenced by the project.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
function Read-VideoSource([string]$path) {
    Get-Content -LiteralPath (Join-Path $root $path) -Raw -Encoding UTF8
}
$source = Read-VideoSource 'Assets/Game/Core/VideoOptions.cs'
$tests = @'
namespace HeroesOfDragonland.Profiles
{
    public static class VideoChecks
    {
        private static void Check(bool test, string message)
        {
            if (!test) throw new Exception(message);
        }
        public static void Run()
        {
            var saved = VideoOptions.Default(true, true, true, true, 37);
            Check(saved.Version == 1 && saved.Mode == VideoOptions.Borderless && saved.Sync &&
                saved.Scale == 75 && saved.HideBlood && saved.Shake == 37, "legacy settings");
            Check(saved.Detail.Tier() == 2 && saved.FieldOfView == 60, "previous camera baseline");
            Check(VideoOptions.Default(false,false,false,false,100).Mode == VideoOptions.Window, "windowed migration");
            for (int i = 0; i < 4; i++)
            {
                var edit = saved;
                edit.Detail = VideoDetail.Preset(i);
                edit.Sanitize();
                Check(edit.Detail.Tier() == i && edit.SameDisplay(saved) && edit.Scale == 75 && edit.Shake == 37, "preset isolation");
                edit.Detail.ShadowRange++;
                Check(edit.Detail.Tier() == -1 && saved.Detail.ShadowRange == 50, "independent draft");
            }
            Check(VideoOptions.Recommend(0)==1 && VideoOptions.Recommend(2048)==0 &&
                VideoOptions.Recommend(8192)==2 && VideoOptions.Recommend(16384)==3, "memory tiers");
            foreach (int cap in VideoOptions.Caps)
            {
                var edit = saved;
                edit.FrameLimit = cap;
                edit.Sanitize();
                Check(edit.TargetRate == -1 && edit.FrameLimit == cap, "VSync overrides but retains cap");
                edit.Sync = false;
                Check(edit.TargetRate == (cap == 0 ? -1 : cap), "cap");
            }
            var value = saved;
            value.Fsr = true;
            Check(value.UseFsr, "FSR upscaling");
            value.Scale = 100;
            Check(!value.UseFsr && saved.SameDisplay(value), "no upscaling at native");
            value.Scale = 150;
            Check(!value.UseFsr, "supersampling");
            value.Width = 1920;
            value.Height = 1080;
            value.Mode = VideoOptions.Exclusive;
            value.MilliHz = 59940;
            value.Sanitize();
            Check(value.MilliHz == 59940 && !value.SameDisplay(saved), "fractional refresh");
            var refresh = value;
            refresh.MilliHz = 60000;
            Check(!refresh.SameDisplay(value), "rate-only change must be confirmed");
            var preview = new VideoConfirmation();
            preview.Begin(8.5);
            Check(preview.Remaining(8.5) == 15 && preview.Remaining(23.49) == 1, "wall clock timer");
            Check(!preview.Finish(23.5,true) && !preview.Active, "timeout beats late confirmation");
            preview.Begin(24);
            Check(!preview.Finish(25,false) && !preview.Active, "cancel preview");
            preview.Begin(26);
            Check(preview.Finish(27,true) && !preview.Finish(28,true), "confirm once");
            refresh.Mode = VideoOptions.Window;
            refresh.Sanitize();
            Check(refresh.MilliHz == 0, "window refresh controlled by desktop");
            value.FieldOfView = 900;
            value.Detail.Textures = 28;
            value.Detail.Shadows = -9;
            value.Scale = -1;
            value.FrameLimit = 2000000;
            value.Width = -32;
            value.Exposure = -90;
            value.Contrast = 55;
            value.Sanitize();
            Check(value.FieldOfView == 85 && value.Scale == 50 && value.Detail.Textures == 2 &&
                value.Detail.Shadows == 0 && value.FrameLimit == 60 && value.Width == 0 && value.Height == 0 &&
                value.Exposure == -10 && value.Contrast == 30, "damaged profile");
        }
    }
}
'@
Add-Type -TypeDefinition ($source + [Environment]::NewLine + $tests)
[HeroesOfDragonland.Profiles.VideoChecks]::Run()
$quality = Read-VideoSource 'ProjectSettings/QualitySettings.asset'
$guid = [regex]::Match((Read-VideoSource 'Assets/Settings/PC_RPAsset.asset.meta'),'guid: ([0-9a-f]{32})').Groups[1].Value
if (!$guid -or $quality -notmatch ('(?s)name: PC.*?customRenderPipeline: [^\n]*' + $guid)) { throw 'PC pipeline link' }
$urp = Read-VideoSource 'Assets/Settings/PC_RPAsset.asset'
if ($urp -notmatch 'm_MainLightShadowsSupported: 1' -or $urp -notmatch 'm_MSAA: 1') { throw 'Review shadow / AA compatibility' }
if ((Read-VideoSource 'Assets/Settings/UniversalRenderPipelineGlobalSettings.asset') -match 'm_StripUnusedPostProcessing\w*: 1') {
    throw 'Runtime post-processing effects may be stripped'
}
$controls = Read-VideoSource 'Assets/Game/UI/GraphicsPage.Controls.cs'
$rows = [regex]::Matches($controls,'(?m)^\s+(?:Choice|Range|Options|Flag)\([012], "([^"]+)"')
$names = @($rows | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
if ($rows.Count -ne 25 -or $names.Count -ne 25) { throw 'Expected 25 unique video controls' }
foreach ($scene in 'DragonlandBattlefield','TrainingGrounds') {
    if ((Read-VideoSource "Assets/Scenes/$scene.unity") -notmatch 'HeroesOfDragonland.Player.ThirdPersonCamera') { throw "Missing $scene camera" }
}
$renderer = Read-VideoSource 'Assets/Settings/PC_Renderer.asset'
$rendererId = [regex]::Match((Read-VideoSource 'Assets/Settings/PC_Renderer.asset.meta'), 'guid: ([0-9a-f]{32})').Groups[1].Value
if (!$rendererId -or !$urp.Contains($rendererId) -or
    $renderer -notmatch '(?s)m_Name: ScreenSpaceAmbientOcclusion.*?m_Active: 1.*?AfterOpaque: 1\s+Source: 0\s+NormalSamples: 2') {
    throw 'Expected PC ambient occlusion using opaque depth'
}
$models = 'SK_BrownBear_Dusk','SK_BrownBear_DuskLarge','SK_TimberWolf_Dusk','SK_TimberWolf_DuskLarge',
    'SK_CastleGuard_Dusk','SK_FortressKing_TeamA_Dusk','SK_FortressKing_TeamB_Dusk',
    'SK_NeutralArcher_Dusk','SK_NeutralKnight_Dusk','SK_NeutralMage_Dusk','SK_StoneWarden_Dusk',
    'SK_Scout_Ashwing','SK_Scout_March','SM_Watchtower'
foreach ($name in $models) {
    $meta = Read-VideoSource "Assets/Art/Borderwood/$name.fbx.meta"
    if ($meta -notmatch 'generateMeshLods: 1\b' -or $meta -notmatch 'maximumMeshLod: 5\b') {
        throw "Missing distance mesh settings on $name"
    }
}
Write-Output 'PASS PC opaque depth and 14 Borderwood mesh import settings.'
Write-Output 'PASS graphics migration, 4 presets, custom edits, frame caps, FSR, display changes, profile ranges, 25 controls and PC render assets.'
