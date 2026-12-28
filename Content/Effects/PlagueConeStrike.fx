// ULTIMATE Plaguebringer Bio-Cybernetic Cone Strike Shader (Plaguevector Stinger — Tier 6).
// Sharp conical plasma shock-wave with true hexagonal cyber-grid, digital telemetry scanlines,
// obsidian-titanium shock rim, and boiling neon plague-green venom surge.
// Compile target: fx_2_0, pixel shader: ps_3_0 (CompileMeleeShaders.ps1).
// Premultiplied alpha output for Terraria AlphaBlend.
sampler uImage0 : register(s0);

float uTime;
float uOpacity;        // 0..1 overall opacity
float uProgress;       // 0..1 strike progress (0 = ignition flash, 1 = digital dissolve)
float uConeHalfAngle;  // Half-angle of the cone in radians (e.g. 0.56)
float uIntensity;      // 0..1 (0.75 = LMB cone, 1.0 = RMB backstab execute cone)
float uSeed;

float3 uDarkObsidian;  // Matte dark titanium-charcoal contrast rim
float3 uPlagueGreen;   // Blazing neon Plaguebringer toxic-lime
float3 uAcidCore;      // Incandescent acid-white core
float3 uTechCyan;      // Subtle holographic emerald-cyan edge accent

float Hash21(float2 p)
{
    p = frac(p * float2(127.1, 311.7));
    p += dot(p, p + 34.53);
    return frac(p.x * p.y);
}

float Noise2D(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = Hash21(i);
    float b = Hash21(i + float2(1.0, 0.0));
    float c = Hash21(i + float2(0.0, 1.0));
    float d = Hash21(i + float2(1.0, 1.0));
    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
}

float Fbm2(float2 p)
{
    float v = 0.62 * Noise2D(p);
    p = float2(0.80 * p.x - 0.60 * p.y, 0.60 * p.x + 0.80 * p.y) * 2.05 + float2(13.7, 29.1);
    v += 0.38 * Noise2D(p);
    return v;
}

// Fast hex-cell border distance (returns 0 at cell center, ~0.5 at hex wire edge)
float HexEdge(float2 p)
{
    float2 r = float2(1.0, 1.7320508);
    float2 h = r * 0.5;
    float2 a = fmod(abs(p), r) - h;
    float2 b = fmod(abs(p - h), r) - h;
    float2 gv = (dot(a, a) < dot(b, b)) ? a : b;
    float eDist = max(dot(abs(gv), normalize(r)), abs(gv.x));
    return eDist;
}

float4 MainPS(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float texA = tex2D(uImage0, coords).a;
    float op = saturate(uOpacity) * texA;
    if (op <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float t = fmod(uTime, 240.0);
    float prog = saturate(uProgress);
    float inten = saturate(uIntensity);

    // Quad origin at left-middle (x = 0.05..0.98, y = -1..+1), cone shoots +X!
    float2 p = float2((coords.x - 0.04) / 0.94, (coords.y * 2.0 - 1.0));
    if (p.x < -0.02 || p.x > 1.02)
        return float4(0.0, 0.0, 0.0, 0.0);

    float rad = length(p);
    if (rad <= 0.001 || rad > 1.0)
        return float4(0.0, 0.0, 0.0, 0.0);

    float ang = atan2(p.y, max(0.001, p.x));
    float absAng = abs(ang);
    float halfAng = max(0.18, uConeHalfAngle);

    // Slightly flared conical profile with crisp razor sides
    float normAng = absAng / halfAng;
    float sideMask = 1.0 - smoothstep(0.76, 1.04, normAng);
    if (sideMask <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    // Expanding shock front + trailing hollow cavity
    float frontPos = lerp(0.28, 0.98, pow(prog, 0.52));
    float tailPos = lerp(0.0, 0.58, pow(prog, 1.35));
    float frontEnv = 1.0 - smoothstep(frontPos - 0.04, frontPos + 0.05, rad);
    float tailEnv = smoothstep(max(0.01, tailPos - 0.16), tailPos + 0.14, rad);
    float originEnv = smoothstep(0.01, 0.10, rad);
    float bodyEnv = sideMask * frontEnv * tailEnv * originEnv;

    // Bio-plasma turbulence racing radially forward
    float2 flowUv = float2(rad * 6.5 - t * 9.5 + uSeed, ang * 4.8);
    float turb = Fbm2(flowUv);
    float turb2 = Fbm2(flowUv * 1.9 + float2(-t * 5.0, turb * 2.1));

    // Hexagonal cybernetic energy grid inside the cone!
    float2 hexUv = float2(rad * 11.5 - t * 6.2 + uSeed * 0.4, ang * 9.0);
    float hex = HexEdge(hexUv);
    float hexWire = smoothstep(0.42, 0.495, hex) * (0.65 + 0.35 * inten);

    // High-speed chevron shockwave & digital scanlines
    float shockBand = exp(-pow((rad - (frontPos - 0.05)) / (0.068 + 0.03 * inten), 2.0));
    float secondChevron = exp(-pow((rad - (frontPos - 0.24)) / 0.055, 2.0)) * 0.65;
    float edgeRail = exp(-pow((normAng - 0.90) / 0.095, 2.0)) * frontEnv * originEnv;
    float centerBeam = exp(-pow(normAng / 0.14, 2.0)) * frontEnv * originEnv * (0.55 + 0.45 * inten);
    float scanline = 0.84 + 0.16 * sin((rad * 85.0 - t * 28.0) + turb * 2.5);
    float glitchDissolve = smoothstep(prog * 0.85 - 0.18, prog * 0.85 + 0.28, turb * 0.65 + turb2 * 0.55 + shockBand * 0.6);

    // Color synthesis: deep obsidian contrast rim -> blazing plague green -> acid-white shock chevron
    float3 col = lerp(uDarkObsidian, uPlagueGreen, saturate(turb * 0.95 + hexWire * 0.55 + edgeRail * 0.8));
    col = lerp(col, uTechCyan, hexWire * 0.42 + secondChevron * 0.28);
    col += uPlagueGreen * (edgeRail * 0.95 + hexWire * 0.72 + shockBand * 0.65);
    col += uAcidCore * (shockBand * (1.15 + 0.45 * inten) + centerBeam * 0.75 + edgeRail * 0.45);
    col *= scanline;

    float rimContrast = saturate(bodyEnv * 1.25) * (1.0 - bodyEnv * 0.35);
    float alpha = saturate(max(bodyEnv * glitchDissolve * 0.94, max(edgeRail * 0.92, shockBand * sideMask * 0.98))) * op;
    col = lerp(uDarkObsidian, col, saturate(0.28 + shockBand * 0.8 + hexWire * 0.6 + edgeRail * 0.7 + turb * 0.5));
    alpha = saturate(alpha + rimContrast * 0.18 * op * (1.0 - prog));

    return float4(saturate(col) * alpha, alpha);
}

technique PlagueConeStrike
{
    pass P0
    {
        PixelShader = compile ps_3_0 MainPS();
    }
}
