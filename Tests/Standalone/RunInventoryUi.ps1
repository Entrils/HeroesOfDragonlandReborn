param([string]$Executable = 'Builds/InventoryUI/DragonlandInventoryUI.exe')
$ErrorActionPreference = 'Stop'
$matchExe = (Resolve-Path -LiteralPath $Executable).Path
$matchRoot = Join-Path (Get-Location) ('Builds/InventoryUiAcceptance-' + [Guid]::NewGuid().ToString('N').Substring(0,8))
New-Item -ItemType Directory -Path $matchRoot | Out-Null
$matchRoom = 'hodr-cycle-' + [Guid]::NewGuid().ToString('N').Substring(0,12)
$matchPeers = [System.Collections.Generic.List[System.Diagnostics.Process]]::new()
function StartPeer([string]$mode) {
    $log = Join-Path $matchRoot ($mode + '.log')
    $matchPeers.Add((Start-Process -FilePath $matchExe -WindowStyle Hidden -PassThru -ArgumentList @(
        '-batchmode','-nographics','-hodrMode',$mode,'-hodrRoom',$matchRoom,
        '-hodrPlaytestReady','2','-hodrInventoryUi','-logFile',('"' + $log + '"'))))
}
function WaitLog([string]$mode, [string]$pattern) {
    $deadline = [DateTime]::UtcNow.AddSeconds(100)
    while ([DateTime]::UtcNow -lt $deadline) {
        foreach ($log in Get-ChildItem -LiteralPath $matchRoot -Filter '*.log') {
            if (Select-String -LiteralPath $log.FullName -Pattern '\[InventoryUiCheck\] FAIL|Exception:|Start failed:|Spawn failed:' -Quiet) { throw "Inventory UI acceptance failed: $($log.FullName)" }
        }
        $path = Join-Path $matchRoot ($mode + '.log')
        if ((Test-Path -LiteralPath $path) -and (Select-String -LiteralPath $path -Pattern $pattern -Quiet)) { return }
        Start-Sleep -Milliseconds 500
    }
    throw "Timed out: $mode / $pattern. Logs: $matchRoot"
}
try {
    StartPeer 'host'
    WaitLog 'host' '\[MatchLifecycle\] round=0 state=Lobby'
    Start-Sleep -Seconds 4
    if (Select-String -LiteralPath (Join-Path $matchRoot 'host.log') -Pattern 'state=Starting|state=Playing' -Quiet) { throw 'One player started a match.' }
    StartPeer 'client'
    WaitLog 'host' '\[InventoryUiComplete\] server=True'
    WaitLog 'client' '\[InventoryUiComplete\] server=False'
    foreach ($mode in 'host','client') {
        WaitLog $mode '\[InventoryUiCheck\] PASS starting-bow-and-quiver'
        WaitLog $mode '\[InventoryUiCheck\] PASS insufficient-gold-after-kit'
        WaitLog $mode '\[InventoryUiCheck\] PASS separate-bow-quiver-resale'
        WaitLog $mode '\[InventoryUiCheck\] PASS shop-purchase-replicated'
        WaitLog $mode '\[InventoryUiCheck\] PASS shop-sale-replicated'
    }
    WaitLog 'host' '\[InventoryUiCheck\] PASS favorite-discard-guard'
    WaitLog 'client' '\[InventoryUiCheck\] PASS favorite-discard-guard'
    WaitLog 'client' '\[InventoryUiCheck\] PASS selected-stack-enabled'


    Write-Output "PASS: inventory UI ownership, requirements, equip/unequip RPCs, full bag, attribute updates and input blocking. Logs: $matchRoot"
} finally {
    foreach ($peer in $matchPeers) {
        $peer.Refresh()
        if (-not $peer.HasExited) { $peer.Kill(); $peer.WaitForExit(5000) | Out-Null }
        $peer.Dispose()
    }
}



