# Compile the production flight loops against simulated hits and the real VFX ticket budget.
$ErrorActionPreference = 'Stop'
$game = Join-Path $PSScriptRoot '../Assets/Game'
function Read-FlightMethod([string]$path, [string]$name) {
    $source = Get-Content -Raw -Encoding UTF8 (Join-Path $game $path)
    $match = [regex]::Match($source, "(?ms)^        private (?:void|uint) $name\(.*?^        \}")
    if (!$match.Success) { throw "Cannot find $name in $path" }
    return $match.Value
}

$advance = Read-FlightMethod 'Abilities/AbilityCaster.cs' 'AdvanceProjectiles'
$next = Read-FlightMethod 'Abilities/AbilityCaster.cs' 'NextProjectileId'
$stop = Read-FlightMethod 'Presentation/Vfx/ActorVfxPresentation.cs' 'StopFlight'
$budget = Get-Content -Raw -Encoding UTF8 (Join-Path $game 'Presentation/Vfx/VfxBudget.cs')
$fixture = @"
namespace HeroesOfDragonland.Presentation.Vfx
{
    using System.Collections.Generic;
    public sealed class FlightCheck
    {
        private sealed class Projectile { public uint Id; }
        private readonly List<Projectile> projectiles = new List<Projectile>();
        private readonly List<uint> visited = new List<uint>();
        private uint lastProjectileId;
        private bool lethal;
        private bool Step(Projectile shot, float dt)
        {
            visited.Add(shot.Id);
            if (lethal) projectiles.Clear();
            return lethal || shot.Id != 2;
        }
        private sealed class Flight
        {
            public uint Id;
            public VfxTicket Ticket;
            public VfxBudget Budget;
            public Flight Lease { get { return this; } }
            public void Stop() { Budget.Release(Ticket); }
        }
        private readonly List<Flight> flights = new List<Flight>();
        private readonly VfxBudget pool = new VfxBudget(2);
        private VfxTicket Show(uint id, int priority)
        {
            VfxTicket ticket, evicted;
            if (!pool.TryAcquire((int)id, priority, 2, out ticket, out evicted))
                throw new Exception("Unexpected admission failure");
            flights.Add(new Flight { Id = id, Ticket = ticket, Budget = pool });
            return ticket;
        }
$advance
$next
$stop
        private static void Check(bool ok, string issue)
        {
            if (!ok) throw new Exception(issue);
        }
        public void Run()
        {
            for (int i = 0; i < 3; i++)
                projectiles.Add(new Projectile { Id = NextProjectileId() });
            AdvanceProjectiles(.1f);
            Check(string.Join(",", visited) == "3,2,1" && projectiles.Count == 1 && projectiles[0].Id == 2,
                "Two same-tick impacts must preserve the remaining projectile");
            projectiles.Add(new Projectile { Id = NextProjectileId() });
            lethal = true;
            AdvanceProjectiles(.1f);
            Check(projectiles.Count == 0 && visited.Count == 4 && visited[3] == 4,
                "A synchronous death must end iteration");
            lastProjectileId = uint.MaxValue - 1;
            Check(NextProjectileId() == uint.MaxValue && NextProjectileId() == 1, "Zero is reserved");

            var old = Show(1, 0);
            var other = Show(2, 1);
            var replacement = Show(3, 2);
            Check(!pool.IsLive(old) && replacement.Index == old.Index, "Expected recycled slot");
            StopFlight(1);
            StopFlight(99);
            Check(pool.ActiveCount == 2 && flights.Count == 2, "Unmatched or evicted shot removed a live visual");
            StopFlight(3);
            StopFlight(3);
            Check(!pool.IsLive(replacement) && pool.IsLive(other) && flights.Count == 1, "Wrong flight stopped");
            StopFlight(2);
            Check(pool.ActiveCount == 0 && flights.Count == 0, "Leaked ticket");
        }
    }
}
"@
Add-Type -TypeDefinition ($budget + [Environment]::NewLine + $fixture)
[HeroesOfDragonland.Presentation.Vfx.FlightCheck]::new().Run()
Write-Output 'M109 passed single-tick impacts, lethal cleanup, ID wrap, out-of-order hits and VFX ticket reuse.'
