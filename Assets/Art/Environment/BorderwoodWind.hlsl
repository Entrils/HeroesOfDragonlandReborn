#ifndef BORDERWOOD_WIND_INCLUDED
#define BORDERWOOD_WIND_INCLUDED

// The same pressure front crosses grass, crowns, cloth and loose particles.
// Time is shared by every pass and every LOD. No per-instance time offsets.
float BorderwoodGust(float2 ground, float seconds)
{
    float front = dot(ground, float2(.39, .115)) - 1.45 * seconds;
    float eddy = dot(ground, float2(-.16, .31)) - .73 * seconds;
    return .26 + .74 * smoothstep(-.55, 1.12, sin(front + .57*sin(eddy)) + .28*cos(eddy));
}

float3 BorderwoodOffset(float3 local, float3 world, float blade, float seconds)
{
    float gust = BorderwoodGust(world.xz, seconds);
    float wave = dot(world.xz, float2(1.64, .51)) - 4.28*seconds;
    float ripple = sin(dot(world, float3(4.3, 2.6, -3.2)) - 7.6*seconds);
    float h = max(local.y, 0);
    float bend, drop, crosswind;

#if defined(BW_GRASS) || defined(BW_BUSH)
    #if defined(BW_GRASS)
        float flex = smoothstep(.012, .33, h);
        float reach = .107;
    #else
        float flex = smoothstep(.026, .75, h);
        float reach = .086;
    #endif
    bend = flex*reach*gust*(.69 + .33*sin(wave) + .16*ripple);
    crosswind = flex*gust*reach*.21*cos(wave*.8);
    drop = -bend*bend / max(2*h, .08);
#else
    float crown = smoothstep(2.35, 7.05, h);
    float branch = sin(.73*wave + .86*h);
    bend = crown*gust*(.131 + .068*branch);
    crosswind = crown*gust*.044*cos(.52*wave + .29*h);
    drop = -.027*crown*gust*(1 + .6*branch);
    #if defined(BW_LEAF)
        // The folded leaves start at UV.y=0. Leaf flutter vanishes at that seam.
        float tip = saturate(blade)*smoothstep(.015, .15, h);
        float understory = 1-smoothstep(.55, 1.2, h);
        bend += gust*(tip*(.019 + .013*ripple) + understory*smoothstep(.015,.36,h)*.048);
        crosswind += tip*gust*.015*cos(wave + 3.4*h);
        drop += tip*gust*.029*ripple;
    #endif
#endif
    return float3(bend - crosswind*.24, drop, bend*.24 + crosswind);
}

// Flag planes span local X/Y. Use the absolute distance from the pole for mirrored flags.
float3 BorderwoodCloth(float3 p, float2 pole, float seconds)
{
    float u = saturate(abs(p.x) / 1.18);
    float gust = BorderwoodGust(pole, seconds);
    float phase = dot(pole, float2(.57, .31)) + 8.4*u - seconds*5.6 + 1.65*(2.9-p.y);
    float fold = sin(phase) + .29*sin(phase*1.84 + seconds*.85 + 2.3*p.y);
    float strength = (.34 + .66*gust)*u;
    return strength*float3(-.082*p.x*(.76+.24*cos(phase)), .043*sin(.68*phase)-.082*(1-gust),
                           .146*fold + .048*gust);
}
#endif
