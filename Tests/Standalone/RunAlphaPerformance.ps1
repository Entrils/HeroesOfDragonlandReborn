param(
    [Parameter(Mandatory)][string]$Executable,
    [ValidateRange(3,30)][int]$Windows = 4,
    [int]$Width = 1920, [int]$Height = 1080,
    [switch]$GeometryAudit
)
$ErrorActionPreference = 'Stop'
$app = (Resolve-Path -LiteralPath $Executable).Path
$room = 'alpha-perf-' + [Guid]::NewGuid().ToString('N').Substring(0,10)
$folder = (New-Item -ItemType Directory -Path "Builds/$room").FullName
$peers = @{}
$report = Join-Path (Split-Path $app) 'build-result.txt'
if (!(Test-Path -LiteralPath $report)) { $report = Join-Path (Split-Path $app) 'BUILD.txt' }
$info = [ordered]@{width=$Width; height=$Height; build=(Get-Content -LiteralPath $report -Raw).Trim()}
if ($info.build -notmatch 'Development .*Succeeded') { throw 'Development player with playtest diagnostics required' }
Write-Output "Reports $folder"
function Start-PerformancePeer([string]$role) {
    $log = Join-Path $folder "$role.log"
    $options = @('-hodrMode',$role,'-hodrRoom',$room,'-hodrPlaytestReady','6','-hodrPlaytestLog',
                 '-hodrProfileTest',[Guid]::NewGuid().ToString(),'-logFile',('"' + $log + '"'))
    $style = 'Hidden'
    if ($role -eq 'host') {
        # The visible window is the measurement surface. A hidden player skips rendering on Windows.
        $options += @('-force-d3d11','-screen-fullscreen','0','-screen-width',"$Width",'-screen-height',"$Height",'-hodrBots','4')
        if ($GeometryAudit) { $options += '-hodrGeometryAudit' }
        $style = 'Normal'
    } else { $options += @('-batchmode','-nographics','-job-worker-count','2') }
    $peers[$role] = Start-Process -FilePath $app -WindowStyle $style -PassThru -ArgumentList $options
    $info[$role] = [ordered]@{peakPrivateMiB=0; startToLobbyMs=$null; startToPlayingMs=$null}
}
function Wait-PerformanceSample([string]$role,[string]$pattern,[int]$count=1) {
    $until = [DateTime]::UtcNow.AddSeconds(100 + $count * 10)
    while ([DateTime]::UtcNow -lt $until) {
        $ready = $false
        foreach ($key in $peers.Keys) {
            $peer = $peers[$key]
            $peer.Refresh()
            if ($peer.HasExited) { throw "$key exited in $folder" }
            $data = $info[$key]
            $data.peakPrivateMiB = [Math]::Max([double]$data.peakPrivateMiB,[Math]::Round($peer.PrivateMemorySize64/1MB,1))
            $log = Join-Path $folder "$key.log"
            if (!(Test-Path -LiteralPath $log)) { continue }
            $lines = Get-Content -LiteralPath $log
            if ($lines -match 'Exception:|Start failed:|Spawn failed:|Shader error') { throw "Player error in $log" }
            foreach ($state in 'Lobby','Playing') {
                $field = "startTo" + $state + "Ms"
                if (!$data[$field] -and ($lines -match "\[MatchLifecycle\].* state=$state|\[Playtest\] entered=$state")) {
                    $data[$field] = [int]([DateTime]::Now - $peer.StartTime).TotalMilliseconds
                }
            }
            if ($key -eq $role -and @($lines -match $pattern).Count -ge $count) { $ready = $true }
        }
        if ($ready) { return }
        Start-Sleep -Milliseconds 200
    }
    throw "Timeout waiting for $role $pattern. See $folder"
}
try {
    Start-PerformancePeer 'host'
    Wait-PerformanceSample 'host' '\[MatchLifecycle\] round=0 state=Lobby'
    Start-PerformancePeer 'client'
    if ($GeometryAudit) {
        Wait-PerformanceSample 'host' '\[Geometry\] DONE'
        $lines = (Select-String -LiteralPath (Join-Path $folder 'host.log') -Pattern '\[Geometry\]').Line
        $lines
        if (($lines -match 'median=0 ') -or !(Test-Path -LiteralPath (Join-Path $folder 'full.png'))) {
            throw "Geometry counters or rendered capture unavailable in $folder"
        }
        $info.audit = $lines
        return
    }
    Wait-PerformanceSample 'host' '\[Playtest\] phase=Playing' $Windows
    Wait-PerformanceSample 'client' '\[Playtest\] phase=Playing' ($Windows-1)
    foreach ($role in 'host','client') {
        Write-Output $role
        $log = Join-Path $folder "$role.log"
        $samples = @(Select-String -LiteralPath $log -Pattern '\[Playtest\] phase=Playing' | ForEach-Object {
            $sample = [ordered]@{}
            foreach ($value in [regex]::Matches($_.Line,'(\w+)=([\d.]+|n/a)(?=\s|$)')) {
                $name = $value.Groups[1].Value
                $raw = $value.Groups[2].Value
                $sample[$name] = if ($raw -eq 'n/a' -or ($name -eq 'draws' -and $raw -eq '0')) { $null }
                    else { [double]::Parse($raw, [Globalization.CultureInfo]::InvariantCulture) }
            }
            if (!$sample.fps -or !$sample.p95_ms -or !$sample.p99_ms -or $null -eq $sample.gc_B_frame) {
                throw "Missing frame diagnostics in $log"
            }
            [pscustomobject]$sample
        })
        $info[$role].windows = $samples
        $warm = $samples | Select-Object -Skip 1
        $info[$role].warmMeanBytes = [Math]::Round(($warm | Measure-Object gc_B_frame -Average).Average)
        $info[$role].warmMeanFps = [Math]::Round(($warm | Measure-Object fps -Average).Average, 1)
        $info[$role].warmWorstP99Ms = ($warm | Measure-Object p99_ms -Maximum).Maximum
        if ($role -eq 'host' -and @($warm | Where-Object { $_.triangles_p95 -gt 0 }).Count -eq @($warm).Count) {
            $info[$role].warmWorstTrianglesP95 = ($warm | Measure-Object triangles_p95 -Maximum).Maximum
            $info[$role].withinTriangleBudget = $info[$role].warmWorstTrianglesP95 -le 2000000
        }
        $info[$role].transitions = @(Select-String -LiteralPath $log -Pattern '\[Playtest\] (entered|display)=' | ForEach-Object { $_.Line })
    }
} finally {
    foreach ($peer in $peers.Values) {
        if (!$peer.HasExited) { $peer.Kill(); $peer.WaitForExit(5000) | Out-Null }
        $peer.Dispose()
    }
    $info | ConvertTo-Json -Depth 4 | Set-Content -Encoding UTF8 (Join-Path $folder 'metrics.json')
    $info | ConvertTo-Json -Depth 4
}
