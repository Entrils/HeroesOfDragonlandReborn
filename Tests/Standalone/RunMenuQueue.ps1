param(
    [Parameter(Mandatory)][string]$Executable,
    [ValidateSet('quick','ranked')][string]$Mode = 'quick',
    [switch]$Timeout,
    [ValidateSet('Accept','Decline','Expire')][string]$Ready = 'Accept'
)
$ErrorActionPreference = 'Stop'
if ($Timeout -and $Ready -ne 'Accept') { throw 'Loading timeout requires six confirmations' }
$exe = (Resolve-Path -LiteralPath $Executable).Path
$id = [Guid]::NewGuid().ToString('N')
$logs = New-Item -ItemType Directory -Path "Builds/MenuQueue-$($id.Substring(0,8))"
$peers = [System.Collections.Generic.List[System.Diagnostics.Process]]::new()

function Wait-QueueStage([int]$index, [string]$pattern, [datetime]$deadline) {
    $file = Join-Path $logs.FullName "$index.log"
    while ([DateTime]::UtcNow -lt $deadline) {
        if (Test-Path -LiteralPath $file) {
            $problem = Select-String -LiteralPath $file -Pattern '\[MenuQueue\] FAIL|Exception:|Spawn failed:' | Select-Object -First 1
            if ($problem) { throw "$file $($problem.Line)" }
            if (Select-String -LiteralPath $file -Pattern $pattern -Quiet) { return }
        }
        if ($peers[$index].HasExited) { throw "Peer $index exited. See $file" }
        Start-Sleep -Milliseconds 250
    }
    throw "Timeout waiting for $pattern in $file"
}

try {
    foreach ($index in 0..5) {
        $log = Join-Path $logs.FullName "$index.log"
        $arguments = @('-batchmode','-nographics','-job-worker-count','1','-hodrMenuQueue',$Mode,
            '-hodrProfileTest',[Guid]::NewGuid().ToString(),'-hodrQuickQueue',$id,'-logFile',('"' + $log + '"'))
        if ($Timeout) { $arguments += '-hodrQueueTimeout' }
        if ($Timeout -and $index -eq 5) { $arguments += '-hodrQueueStall' }
        if ($Ready -ne 'Accept') {
            $arguments += '-hodrReadyTest'
            if ($index -eq 5) {
                $arguments += '-hodrSkipReady'
                if ($Ready -eq 'Decline') { $arguments += '-hodrDecline' }
            }
        }
        $peers.Add((Start-Process -FilePath $exe -ArgumentList $arguments -WindowStyle Hidden -PassThru))
        Wait-QueueStage $index '\[MenuQueue\] Searching' ([DateTime]::UtcNow.AddSeconds(50))
    }
    $deadline = [DateTime]::UtcNow.AddSeconds(60)
    if ($Ready -ne 'Accept') {
        Wait-QueueStage 5 '\[MenuQueue\] PASS left' $deadline
        foreach ($index in 0..4) { Wait-QueueStage $index '\[MenuQueue\] PASS searching' $deadline }
        Write-Output "PASS $Mode / $Ready / 5 searching. Logs $($logs.FullName)"
        return
    }
    foreach ($index in 0..5) { Wait-QueueStage $index '\[MenuQueue\] Six accepted' $deadline }
    $expected = if ($Timeout) { 'requeued' } else { 'playing' }
    $deadline = [DateTime]::UtcNow.AddSeconds(200)
    foreach ($index in 0..5) { Wait-QueueStage $index "\[MenuQueue\] PASS $expected" $deadline }
    Write-Output "PASS $Mode / $expected / 6 peers. Logs $($logs.FullName)"
}
finally {
    foreach ($peer in $peers) {
        if (!$peer.HasExited) { $peer.Kill(); $peer.WaitForExit(5000) | Out-Null }
        $peer.Dispose()
    }
}
