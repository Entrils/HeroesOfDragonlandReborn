$ErrorActionPreference = 'Stop'
$core = Join-Path $PSScriptRoot '../Assets/Game/Core'
$source = foreach ($name in 'TeamId', 'NetworkTeamRoster', 'ScoreboardRules', 'QueueRoster') {
    $file = Get-Content -Raw -Encoding UTF8 (Join-Path $core "$name.cs")
    # Windows PowerShell ships a C# 5 compiler. Preserve the actual team assignment logic.
    if ($name -eq 'NetworkTeamRoster') {
        $file = $file.Replace('Count => teams.Count;', 'Count { get { return teams.Count; } }')
        $file = $file.Substring(0, $file.IndexOf('internal bool Transfer')) + '}}'
    }
    $file.Substring($file.IndexOf('namespace '))
}
$tests = @'
namespace HeroesOfDragonland.Multiplayer
{
    public static class QueueCheck
    {
        private static void Check(bool success, string reason)
        {
            if (!success) throw new Exception(reason);
        }

        public static void Run()
        {
            var queue = new QueueRoster();
            for (int id = 1; id <= 5; id++) Check(queue.Change(id, true), "join");
            Check(!queue.Accept(1, queue.Generation, "early", 0), "five cannot accept");
            Check(queue.Change(6, true) && !queue.Change(7, true), "capacity");
            int old = queue.Generation;
            Check(queue.Accept(1, old, "A", 0) && !queue.Accept(1, old, "B", 0), "duplicate ready");
            Check(!queue.Accept(7, old, "other", 0), "nonmember ready");
            Check(queue.Change(3, false) && queue.Accepted == 0 && queue.Change(17, true), "replacement");
            Check(!queue.Accept(1, old, "stale", 0), "stale confirmation");
            int gen = queue.Generation;
            var order = queue.Snapshot(1, 0).members;
            for (int i = 0; i < order.Length; i++)
            {
                Check(!queue.Loading && !queue.Expired(99999), "no loading deadline during acceptance");
                Check(!queue.MarkLoaded(order[i], gen, 1), "premature load");
                Check(queue.Accept(order[i], gen, "Test\n" + i, 80), "accept");
            }
            Check(queue.Loading && queue.Deadline == 200 && !queue.Change(2, false), "lock and deadline");
            var snapshot = queue.Snapshot(2, 100);
            Check(snapshot.Loading && !snapshot.Complete && snapshot.remaining == 100, "load snapshot");
            Check(snapshot.ValidFor(17) && !snapshot.ValidFor(3), "member validation");
            var teams = new NetworkTeamRoster();
            for (int i = 0; i < order.Length; i++)
            {
                TeamId team;
                Check(teams.TryAssign(snapshot.members[i], out team) &&
                    team == (i % 2 == 0 ? TeamId.TeamA : TeamId.TeamB), "table and team mismatch");
                Check(snapshot.names[i] == "Test" + i, "nickname order and sanitization");
            }
            Check(!queue.MarkLoaded(3, gen, 90) && !queue.MarkLoaded(1, old, 90), "wrong sender or stale ack");
            for (int i = 0; i < 5; i++)
            {
                Check(queue.MarkLoaded(order[i], gen, 100), "valid load");
                Check(!queue.MarkLoaded(order[i], gen, 101), "duplicate load");
            }
            Check(!queue.Complete && !queue.Expired(199.999) && queue.Expired(200), "exact timeout");
            Check(!queue.MarkLoaded(17, gen, 200), "too late");
            Check(queue.MarkLoaded(17, gen, 199.999) && queue.Complete && !queue.Expired(220), "six in time");
            Check(!snapshot.Complete && queue.Snapshot(3, 210).Complete, "immutable snapshot");
            Check(Convert.ToInt32(QueueRoster.FreezeSeconds) == 30, "freeze duration");
        }
    }
}
'@
$imports = 'using System; using System.Text; using System.Globalization; using System.Collections.Generic; using HeroesOfDragonland.Teams;'
Add-Type -TypeDefinition ($imports + "`n" + ($source -join "`n") + "`n" + $tests)
[HeroesOfDragonland.Multiplayer.QueueCheck]::Run()
Write-Output 'PASS menu queue, six distinct members, replacement, stale messages, team order, 120s deadline and 30s freeze.'
