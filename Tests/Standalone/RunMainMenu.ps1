param([string]$Executable = 'Builds/M96/Dragonland.exe', [switch]$Capture)
$ErrorActionPreference = 'Stop'
$app = (Resolve-Path -LiteralPath $Executable).Path
$folder = New-Item -ItemType Directory -Path ("Builds/MenuAcceptance-" + [Guid]::NewGuid().ToString('N').Substring(0,8))

function Test-Flow([string]$Name, [string[]]$Options, [string]$Success) {
    $log = Join-Path $folder.FullName "$Name.log"
    $arguments = @('-screen-width','960','-screen-height','540','-screen-fullscreen','0',
        '-job-worker-count','2','-hodrProfileTest',[Guid]::NewGuid().ToString(),'-logFile',('"' + $log + '"')) + $Options
    # Windows skips camera rendering in a hidden player. The appearance check reads actual pixels.
    $windowStyle = if ($Options -contains '-hodrMenuCheck') { 'Normal' } else { 'Hidden' }
    $player = Start-Process -FilePath $app -ArgumentList $arguments -WindowStyle $windowStyle -PassThru
    try {
        if (!$player.WaitForExit(150000)) { throw "$Name timed out. See $log" }
        if ($player.ExitCode -ne 0 -or !(Select-String -Quiet -SimpleMatch -LiteralPath $log -Pattern $Success)) {
            throw "$Name failed. See $log"
        }
        if (Select-String -Quiet -LiteralPath $log -Pattern 'Invalid GUILayout state|GUILayout: Mismatched|InvalidOperationException: Stack empty') {
            throw "$Name reported a menu layout error. See $log"
        }
        Write-Output "PASS $Name ($log)"
    } finally {
        if (!$player.HasExited) { $player.Kill(); $player.WaitForExit(5000) | Out-Null }
        $player.Dispose()
    }
}

$menuOptions = @('-hodrMenuCheck')
if ($Capture) { $menuOptions += @('-hodrMenuScreenshots', ('"' + $folder.FullName + '"')) }
Test-Flow 'menu-match' $menuOptions '[MenuCheck] PASS settings, lobby request, match isolation and return home.'
Test-Flow 'training-exit' @('-hodrTutorialCheck','-hodrTutorialSkip') '[TutorialCheck] PASS pause, skip and return'
Test-Flow 'training-victory' @('-hodrTutorialCheck') '[TutorialCheck] PASS all 27 lessons'
