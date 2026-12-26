$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$pattern = Get-Content -Raw -Encoding UTF8 (Join-Path $root 'Assets/Game/Presentation/Vfx/ImpactPattern.cs')
$check = @'
namespace HeroesOfDragonland.Presentation.Vfx
{
    public static class ImpactPatternCheck
    {
        public static void Validate()
        {
            uint state = 103, replay = state;
            for (int i = 0; i < 50000; ++i)
            {
                bool sparks = (i & 1) != 0;
                float force = new float[] { .76f, 1, 1.23f, 1.38f, 1.65f }[i % 5];
                var f = ImpactPattern.Launch(ref state, sparks, force, 1.13f, 0);
                var other = ImpactPattern.Launch(ref replay, sparks, force, 1.13f, 0);
                if (!f.Equals(other) || f.Lifetime <= 0 || f.Lifetime > .8f || f.Radius <= 0 ||
                    f.Drag <= 0 || sparks != f.Spark || (sparks ? f.Forward >= 0 : f.Forward <= 0))
                    throw new System.Exception("Invalid or nondeterministic launch");
                float x, y, z;
                f.Sample(0, out x, out y, out z);
                if (x != 0 || y != 0 || z != 0) throw new System.Exception("Invalid birth point");
                f.Sample(f.Lifetime, out x, out y, out z);
                if (!(x*x + y*y + z*z < 36) || !(y < f.Up*f.Lifetime/(1+f.Drag*f.Lifetime)))
                    throw new System.Exception("Invalid trajectory");
            }
        }
    }
}
'@
Add-Type -TypeDefinition ($pattern + [Environment]::NewLine + $check)
[HeroesOfDragonland.Presentation.Vfx.ImpactPatternCheck]::Validate()
Write-Output 'M104 passed 50,000 deterministic ballistic samples.'
