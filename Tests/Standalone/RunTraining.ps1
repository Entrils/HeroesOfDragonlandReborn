param([Parameter(Mandatory)][string]$Executable, [switch]$Capture, [switch]$Skip)
$ErrorActionPreference = 'Stop'
$app = (Resolve-Path -LiteralPath $Executable).Path
$folder = New-Item -ItemType Directory -Path ('Builds/Training-' + [Guid]::NewGuid().ToString('N').Substring(0,8))
$log = Join-Path $folder.FullName 'training.log'
$options = @('-screen-width','1280','-screen-height','720','-screen-fullscreen','0',
    '-job-worker-count','2','-hodrProfileTest',[Guid]::NewGuid().ToString(),'-logFile',('"' + $log + '"'),'-hodrTutorialCheck')
if ($Skip) { $options += '-hodrTutorialSkip' }
if ($Capture) { $options += @('-hodrTutorialFrames', ('"' + $folder.FullName + '"')) }
$style = if ($Capture) { 'Normal' } else { 'Hidden' }
Write-Output "Training log $log"
$player = Start-Process -FilePath $app -ArgumentList $options -WindowStyle $style -PassThru
try {
    if (!$player.WaitForExit(160000)) { throw "Timeout. See $log" }
    $success = if ($Skip) { 'PASS pause, skip and return' } else { 'PASS all 27 lessons' }
    $errors = Select-String -LiteralPath $log -Pattern 'Exception:|\[TutorialCheck\] FAIL|Invalid GUILayout state'
    if ($errors -or $player.ExitCode -ne 0 -or !(Select-String -LiteralPath $log -SimpleMatch $success -Quiet)) {
        Select-String -LiteralPath $log -Pattern '\[TutorialCheck\]' | Select-Object -Last 4 -ExpandProperty Line
        $errors | Select-Object -First 1 -ExpandProperty Line
        throw "Training failed. See $log"
    }
    Write-Output $success
} finally {
    if (!$player.HasExited) { $player.Kill(); $player.WaitForExit(5000) | Out-Null }
    $player.Dispose()
}
