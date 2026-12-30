$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

foreach ($check in 'CheckMenuQueue.ps1', 'CheckPlayerControls.ps1') {
    powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot $check)
    if ($LASTEXITCODE -ne 0) { throw "$check failed" }
}

$assets = Join-Path $root 'Assets/Art/Animations/BorderScout60'
$source = Join-Path $root 'ArtSource/Animations/BorderScout60/FBX'
$controllers = @(Get-ChildItem (Join-Path $root 'Assets') -Recurse -File -Filter 'AC_BorderScout60.controller')
if ($controllers.Count -ne 1) { throw 'Expected one Border Scout 60 FPS controller' }
$controller = Get-Content -Raw -LiteralPath $controllers[0].FullName
$guids = @{}
foreach ($clip in 'Run', 'Jump', 'Fall', 'Land', 'HitReaction') {
    $name = "AN_BorderScout60_$clip.fbx"
    $asset = Join-Path $assets $name
    if ((Get-FileHash -LiteralPath $asset).Hash -ne (Get-FileHash -LiteralPath (Join-Path $source $name)).Hash) {
        throw "Different source and game files for $clip"
    }
    $meta = Get-Content -Raw -LiteralPath "$asset.meta"
    $guid = [regex]::Match($meta, '(?m)^guid: ([a-f0-9]{32})\b').Groups[1].Value
    if (!$guid -or $guids.ContainsKey($guid) -or !$controller.Contains("guid: $guid")) {
        throw "Missing or duplicate controller reference for $clip"
    }
    $guids[$guid] = $clip
}
Write-Output 'M130 PASS queue, combat controls and five Border Scout motion assets.'
