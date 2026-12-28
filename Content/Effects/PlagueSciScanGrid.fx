// Scientific Holographic Tactical Scan Grid Shader (Plaguevector Stinger — Tier 6).
// Translucent emerald-green scientific coordinate lattice, glowing (+) major nodes,
// rolling radar/laser scanline sweep, chamfered octagonal HUD aperture & telemetry brackets.
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;       // 0..1 overall opacity
float uProgress;      // 0..1 lifecycle (0 = quick holo materialize, 1 = digital fade)
float uSeed;

float3 uDarkObsidian; // Deep dark tint behind scan grid for contrast
float3 uPlagueGreen;  // Crisp toxic-emerald scientific grid lines
float3 uTechCyan;     // Subtle holographic mint-cyan micro-grid & scan tail
float3 uAcidCore;     // Bright incandescent scanner sweep & crosshair nodes

float Hash21(float2 p)
{
    p = frac(p * float2(127.1, 311.7));
    p += dot(p, p + 34.53);
    return frac(p.x * p.y);
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float prog = saturate(uProgress);
    float2 uv = coords * 2.0 - 1.0;
    float2 auv = abs(uv);

    // Chamfered octagonal holographic aperture (zero ugly square borders!)
    float octR = max(max(auv.x, auv.y), (auv.x + auv.y) * 0.70710678);
    if (octR > 0.96)
        return float4(0.0, 0.0, 0.0, 0.0);

    float aperture = 1.0 - smoothstep(0.74, 0.93, octR);

    // Fine scientific millimeter grid (12x12) + major coordinate grid (3x3)
    float2 fCell = abs(frac(coords * 12.0 + float2(uSeed * 0.13, 0.0)) * 2.0 - 1.0);
    float fineGrid = max(smoothstep(0.90, 0.985, fCell.x), smoothstep(0.90, 0.985, fCell.y));

    float2 mCell = abs(frac(coords * 3.0) * 2.0 - 1.0);
    float majorGrid = max(smoothstep(0.935, 0.992, mCell.x), smoothstep(0.935, 0.992, mCell.y));
    float nodeCross = smoothstep(0.84, 0.985, mCell.x) * smoothstep(0.84, 0.985, mCell.y);

    // Subtle holographic telemetry data ticks flickering inside random grid cells
    float2 cellId = floor(coords * 6.0);
    float cellRand = Hash21(cellId + floor(t * 7.0) * 0.17 + uSeed);
    float dataPulse = step(0.84, cellRand) * smoothstep(0.65, 0.25, octR) * 0.22;

    // Active laser scanner bar sweeping smoothly across the grid!
    float scanPos = lerp(-0.88, 0.88, frac(prog * 1.15 + uSeed * 0.27));
    float scanLine = exp(-pow((uv.y - scanPos) / 0.048, 2.0));
    float behindScan = max(0.0, scanPos - uv.y);
    float scanTail = exp(-behindScan / 0.28) * step(uv.y, scanPos) * 0.34;

    // Segmented octagonal tactical frame + 4 corner brackets
    float ang = atan2(uv.y, uv.x);
    float seg = smoothstep(0.22, 0.55, abs(sin(ang * 4.0 + 0.785398)));
    float frame = exp(-pow((octR - 0.84) / 0.022, 2.0)) * (0.28 + 0.72 * seg);

    // Subtle concentric radar range ring inside the grid
    float radRing = exp(-pow((length(uv) - lerp(0.28, 0.66, prog)) / 0.018, 2.0)) * 0.55;

    // Digital cell fade-out at end of life
    float dissolveMask = smoothstep(prog * 1.05 - 0.24, prog * 1.05 + 0.18, Hash21(floor(coords * 8.0) + uSeed) + 0.22);
    float env = smoothstep(0.0, 0.12, prog) * (1.0 - pow(prog, 1.75));

    float gridLit = (fineGrid * (0.26 + 0.55 * scanTail) + majorGrid * (0.58 + 0.50 * scanLine) + nodeCross * 0.95 + radRing + dataPulse) * aperture;
    float backing = aperture * (0.14 + 0.12 * scanTail);

    float3 col = uDarkObsidian * backing;
    col += uTechCyan * (fineGrid * 0.42 + scanTail * 0.48 + dataPulse * 0.85 + radRing * 0.55) * aperture;
    col += uPlagueGreen * (majorGrid * 0.82 * aperture + frame * 0.92);
    col += uAcidCore * (nodeCross * 0.95 * aperture + scanLine * 1.15 * aperture + frame * 0.32);

    float alpha = saturate(max(backing, max(gridLit * dissolveMask, max(scanLine * aperture * 0.92, frame * 0.90)))) * env * op;
    return float4(saturate(col) * alpha, alpha);
}

technique PlagueSciScanGrid
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
